using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles
{
    private sealed partial class EditorLayout
    {
        private void Selection(ItemsControl list, LayoutEdits edits)
        {
            var type = list is TreeView ? typeof(TreeViewItem) : typeof(ListBoxItem);
            var themed = (Style?)list.TryFindResource(type);
            var rows = new Style(type, themed);
            if (list.ItemContainerStyle is { } native)
                foreach (var setter in native.Setters)
                    rows.Setters.Add(setter);
            rows.Setters.Add(new Setter(Control.TemplateProperty, theme.VisualTemplate(list is TreeView ? "VisualTreeItem" : "VisualListItem")));
            rows.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Appearance.Text")));
            rows.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            rows.Setters.Add(new Setter(Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            rows.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            if (list is TreeView)
            {
                rows.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 0, 5, 0)));
                edits.Set(list, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch);
            }
            edits.OverrideResourceValue(list, ItemsControl.ItemContainerStyleProperty, rows);
            edits.OverrideResourceValue(list, Control.TemplateProperty, theme.VisualTemplate(list is TreeView ? "VisualTree" : "VisualList"));
            edits.OverrideResourceValue(list, Control.BackgroundProperty, Brushes.Transparent);
            edits.Set(list, Control.BorderThicknessProperty, new Thickness(0));
        }

        private void Refresh(object? sender, EventArgs args)
        {
            if (_refreshing)
                return;
            _refreshing = true;
            try
            {
                foreach (var pair in _realized.Where(entry => !entry.Key.IsDescendantOf(view)).Reverse().ToArray())
                {
                    pair.Value.Restore();
                    _realized.Remove(pair.Key);
                }

                if (_details != null)
                    RefreshDetails();
                foreach (var element in EditorSurfaceStyles.Descendants(view).ToArray())
                {
                    switch (element)
                    {
                        case TreeViewItem row when view.GetType().FullName == Bmd &&
                            !ReferenceEquals(row.Template, theme.VisualTemplate("VisualTreeItem")):
                            Once(row, edits =>
                            {
                                edits.OverrideResourceValue(row, Control.TemplateProperty, theme.VisualTemplate("VisualTreeItem"));
                                edits.Set(row, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                            });
                            break;
                        case ListBox list when Path(list, ItemsControl.ItemsSourceProperty) is "Keys" or "PreviewLines":
                            Once(list, edits => Selection(list, edits));
                            break;
                        case TextBlock text when text.Foreground is SolidColorBrush { Color: var color } &&
                            !BindingOperations.IsDataBound(text, TextBlock.ForegroundProperty) && CscOrWarning(color) is { } token:
                            Once(text, edits => edits.Resource(text, TextBlock.ForegroundProperty, token));
                            break;
                        case StackPanel row when view.GetType().FullName == Csc && row.ToolTip is not null &&
                            Path(row, FrameworkElement.ToolTipProperty) == "ReadOnlyReason":
                            Once(row, edits => edits.Set(row, UIElement.OpacityProperty, 1d));
                            break;
                        case CheckBox check when FollowsCheck(check):
                            Once(check, edits =>
                            {
                                var margin = check.Margin;
                                edits.Set(check, FrameworkElement.MarginProperty, new Thickness(margin.Left, margin.Top, 6, margin.Bottom));
                            });
                            break;
                    }
                }
            }
            finally
            {
                _refreshing = false;
            }
        }

        private static string? CscOrWarning(Color color) => color switch
        {
            { R: 0xcc, G: 0xcc, B: 0xcc } or { R: 0x88, G: 0xaa, B: 0xcc } => "Appearance.Text",
            { R: 0x88, G: 0x88, B: 0x88 } or { R: 0x99, G: 0x99, B: 0x99 } => "Appearance.Muted",
            _ when color == Colors.Orange || color == Colors.OrangeRed => "Appearance.Warning",
            _ => null,
        };

        private static bool FollowsCheck(CheckBox check)
        {
            if (check.Content != null || check.Parent is not Panel panel)
                return false;
            var index = panel.Children.IndexOf(check);
            return index >= 0 && index + 1 < panel.Children.Count &&
                (panel.Children[index + 1] is TextBlock or Label ||
                 index + 2 < panel.Children.Count && panel.Children[index + 1] is System.Windows.Shapes.Rectangle &&
                 panel.Children[index + 2] is TextBlock);
        }

        private void Once(FrameworkElement element, Action<LayoutEdits> change)
        {
            if (_realized.ContainsKey(element))
                return;
            var edits = new LayoutEdits();
            _realized.Add(element, edits);
            change(edits);
        }

        private void RefreshDetails()
        {
            var nodes = EditorSurfaceStyles.Descendants(_details!).ToArray();
            switch (view.GetType().FullName)
            {
                case Bmd:
                    if (nodes.OfType<StackPanel>().FirstOrDefault(panel =>
                        panel.TemplatedParent is ContentPresenter && panel.Orientation == Orientation.Vertical &&
                        panel.DataContext?.GetType().Namespace == "Editors.BmdEditor.ViewModels") is { } prefab)
                        Once(prefab, edits => Form(prefab, edits));
                    break;
                case Csc:
                    if (_details?.Content is Grid details)
                        foreach (var panel in details.Children.OfType<StackPanel>().Where(panel => panel.IsVisible))
                            Once(panel, edits => Form(panel, edits));
                    break;
                case Vfx:
                    foreach (var panel in nodes.OfType<StackPanel>().Where(panel =>
                        panel.DataContext?.GetType().Name == "CurveEditor" && panel.Children.OfType<ListBox>().Any()))
                        Once(panel, edits => Curve(panel, edits));
                    foreach (var panel in nodes.OfType<StackPanel>().Where(panel =>
                        panel.DataContext?.GetType().Name == "CurveKeyRow" && panel.Children.OfType<Control>().Count() == 9))
                        Once(panel, edits => CurveKey(panel, edits));
                    foreach (var grid in nodes.OfType<Grid>().Where(grid => grid.DataContext?.GetType().Name == "PropertyRow" &&
                        grid.ColumnDefinitions.Count == 4 && grid.RowDefinitions.Count == 2))
                        Once(grid, edits =>
                        {
                            edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(108));
                            edits.Set(grid.ColumnDefinitions[1], ColumnDefinition.MinWidthProperty, 72d);
                            foreach (var input in grid.Children.OfType<TextBox>())
                            {
                                edits.Set(input, FrameworkElement.MinHeightProperty, 24d);
                                edits.Set(input, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                            }
                        });
                    break;
                case Twui:
                    foreach (var pair in nodes.OfType<StackPanel>().Where(panel => panel.Orientation == Orientation.Horizontal &&
                        panel.Children.Count == 2 && panel.DataContext?.GetType().Name == "Vector2ViewModel"))
                        Once(pair, edits => ReplaceAxisRow(pair, pair.Children.OfType<TextBox>().ToArray(), ["X", "Y"], edits));
                    foreach (var input in nodes.OfType<TextBox>().Where(input => Path(input, TextBox.TextProperty) is "." or "InnerContent"))
                        Once(input, edits => Input(input, edits));
                    break;
            }
        }

        private void Curve(StackPanel curve, LayoutEdits edits)
        {
            edits.Set(curve, FrameworkElement.MarginProperty, new Thickness(2, 5, 0, 8));
            var toolRow = (StackPanel)curve.Children[0];
            var wrapped = new WrapPanel();
            edits.Set(toolRow, StackPanel.OrientationProperty, Orientation.Vertical);
            edits.Add(toolRow, wrapped, 0);
            foreach (var control in toolRow.Children.OfType<FrameworkElement>().Where(item => item != wrapped).ToArray())
            {
                edits.Move(toolRow, wrapped, control, wrapped.Children.Count);
                if (control is Button action)
                {
                    edits.Set(action, FrameworkElement.MinHeightProperty, 28d);
                    edits.Set(action, Control.PaddingProperty, new Thickness(4, 2, 4, 2));
                    edits.Set(action, FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 2));
                }
                else if (control is ComboBox picker)
                    edits.Set(picker, FrameworkElement.MinWidthProperty, 90d);
            }

            var headings = (StackPanel)curve.Children[1];
            var labels = headings.Children.OfType<TextBlock>().ToArray();
            var header = AxisColumns(4);
            edits.Add(headings, header, 0);
            for (var index = 0; index < 4; index++)
            {
                edits.Move(headings, header, labels[index], index);
                edits.Set(labels[index], FrameworkElement.WidthProperty, double.NaN);
                edits.Set(labels[index], Grid.ColumnProperty, index);
            }
            foreach (var label in labels.Skip(4))
                edits.Collapse(label);
            edits.Set(headings, StackPanel.OrientationProperty, Orientation.Vertical);
            edits.Set(headings, FrameworkElement.MarginProperty, new Thickness(16, 2, 12, 2));

            var plot = curve.Children.OfType<Border>().Single();
            edits.Resource(plot, Border.BorderBrushProperty, "Appearance.Divider");
            edits.Resource(plot, Border.BackgroundProperty, "Appearance.Surface.Control");
            edits.Set(plot, Border.CornerRadiusProperty, new CornerRadius(6));
        }

        private void CurveKey(StackPanel row, LayoutEdits edits)
        {
            var controls = row.Children.OfType<Control>().ToArray();
            edits.Set(row, StackPanel.OrientationProperty, Orientation.Vertical);
            var value = AxisColumns(4);
            value.Margin = new Thickness(0, 1, 0, 2);
            var tangents = AxisColumns(5);
            tangents.Margin = new Thickness(0, 0, 0, 3);
            edits.Add(row, value, 0);
            edits.Add(row, tangents, 1);
            var captions = new[] { "TangentInX", "TangentInY", "TangentOutX", "TangentOutY", "KeyFlag" };
            for (var index = 0; index < controls.Length; index++)
            {
                var input = controls[index];
                var column = index < 4 ? index : index - 4;
                var line = index < 4 ? value : tangents;
                edits.Move(row, line, input, column);
                if (index >= 4 && input is TextBox number)
                {
                    Axis(number, Loc(captions[column]), column, edits);
                    continue;
                }
                edits.Set(input, Grid.ColumnProperty, column);
                edits.Set(input, FrameworkElement.WidthProperty, double.NaN);
                edits.Set(input, FrameworkElement.MarginProperty, new Thickness(column == 0 ? 0 : 2, 0, 0, 0));
                edits.Set(input, FrameworkElement.MinHeightProperty, 24d);
            }
        }

        private void Form(StackPanel native, LayoutEdits edits)
        {
            edits.Set(native, FrameworkElement.MarginProperty, new Thickness(0));
            var fields = Nodes(native).ToArray();
            foreach (var pairGrid in fields.OfType<UniformGrid>())
            {
                var children = pairGrid.Children.OfType<FrameworkElement>().ToArray();
                if (children.Length >= 2 && children.Length % 2 == 0 &&
                    children.Where((_, index) => index % 2 == 0).All(item => item is TextBlock) &&
                    children.Where((_, index) => index % 2 != 0).All(item => item is TextBox or ComboBox or ContentControl))
                    ConvertPairs(pairGrid, children, edits);
                else if (children.All(item => item is CheckBox))
                    edits.Set(pairGrid, UniformGrid.ColumnsProperty, 1);
            }
            foreach (var row in fields.OfType<StackPanel>().Where(row =>
                row.Orientation == Orientation.Horizontal && row.Children.Count == 3 &&
                row.Children.OfType<TextBox>().All(input => input.Width == 50) &&
                row.Children.OfType<TextBox>().Count() == 3))
                ReplaceAxisRow(row, row.Children.OfType<TextBox>().ToArray(), ["R", "G", "B"], edits);
            foreach (var row in fields.OfType<Grid>().Where(row => row.ColumnDefinitions.Count == 2 &&
                row.Children.OfType<TextBlock>().Any(label => Grid.GetColumn(label) == 0) &&
                row.Children.OfType<FrameworkElement>().Any(input => Grid.GetColumn(input) == 1)))
            {
                edits.Set(row.ColumnDefinitions[0], ColumnDefinition.WidthProperty,
                    new GridLength(row.Children[0] is CheckBox ? 22 : 107));
                foreach (var label in row.Children.OfType<TextBlock>())
                    FieldLabel(label, edits);
            }
            foreach (var input in fields.OfType<TextBox>())
                Input(input, edits);
            foreach (var check in fields.OfType<CheckBox>())
                edits.Set(check, FrameworkElement.MinHeightProperty, 23d);
            GroupFields(native, edits, separateConditional: true);
        }

        private void GroupFields(StackPanel fields, LayoutEdits edits, bool separateConditional)
        {
            StackPanel? section = null;
            foreach (var child in fields.Children.OfType<FrameworkElement>().ToArray())
            {
                if (separateConditional && child is StackPanel { Orientation: Orientation.Vertical } nested &&
                    nested.Children.OfType<TextBlock>().FirstOrDefault() is { FontWeight: var headerWeight } && headerWeight >= FontWeights.SemiBold)
                {
                    GroupFields(nested, edits, separateConditional: false);
                    section = null;
                    continue;
                }
                var title = child is TextBlock { FontWeight: var weight } && weight >= FontWeights.SemiBold;
                if (title || section == null)
                    section = NewSection(fields, null, fields.Children.IndexOf(child), edits);
                if (title)
                    edits.Set(child, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
                edits.Move(fields, section, child, section.Children.Count);
            }
        }

        private void ConvertPairs(UniformGrid source, FrameworkElement[] fields, LayoutEdits edits)
        {
            edits.Set(source, UniformGrid.ColumnsProperty, 1);
            var rows = new StackPanel();
            edits.Add(source, rows, source.Children.Count);
            for (var start = 0; start < fields.Length;)
            {
                var label = (TextBlock)fields[start];
                var second = start + 2 < fields.Length ? ((TextBlock)fields[start + 2]).Text : "";
                var third = start + 4 < fields.Length ? ((TextBlock)fields[start + 4]).Text : "";
                var vector = (second.TrimEnd('°'), third.TrimEnd('°')) is ("Y", "Z") or ("G", "B") &&
                    fields[start + 1] is TextBox && fields[start + 3] is TextBox && fields[start + 5] is TextBox;
                if (vector)
                {
                    var axes = second == "G" ? new[] { "R", "G", "B" } : ["X", "Y", "Z"];
                    var row = new StackPanel { Margin = new Thickness(0, 0, 0, 3) };
                    var caption = VectorCaption((TextBox)fields[start + 1]);
                    if (caption != null)
                    {
                        var heading = new TextBlock { Text = Loc(caption), Margin = new Thickness(0, 0, 0, 2) };
                        heading.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
                        row.Children.Add(heading);
                    }
                    var numbers = AxisColumns(3);
                    row.Children.Add(numbers);
                    rows.Children.Add(row);
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var input = (TextBox)fields[start + axis * 2 + 1];
                        edits.Remove(source, fields[start + axis * 2]);
                        edits.Move(source, numbers, input, axis);
                        Axis(input, axes[axis], axis, edits);
                    }
                    start += 6;
                    continue;
                }

                var field = fields[start + 1];
                var pair = new Grid { Margin = new Thickness(0, 0, 0, 3) };
                pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(107) });
                pair.ColumnDefinitions.Add(new ColumnDefinition());
                rows.Children.Add(pair);
                edits.Move(source, pair, label, 0);
                edits.Move(source, pair, field, 1);
                edits.Set(field, Grid.ColumnProperty, 1);
                if (BindingOperations.IsDataBound(field, UIElement.VisibilityProperty))
                    pair.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = field });
                FieldLabel(label, edits);
                start += 2;
            }
        }

        private static string? VectorCaption(TextBox input) => Path(input, TextBox.TextProperty) switch
        {
            "PositionX" or "BasePositionX" => "Position",
            "RotationXDegrees" or "BaseRotationXDegrees" => "Rotation",
            "ScaleX" => "Scale",
            _ => null,
        };

        private static Grid AxisColumns(int count)
        {
            var grid = new Grid();
            for (var column = 0; column < count; column++)
                grid.ColumnDefinitions.Add(new ColumnDefinition());
            return grid;
        }

        private void ReplaceAxisRow(StackPanel row, TextBox[] inputs, string[] axes, LayoutEdits edits)
        {
            var columns = AxisColumns(inputs.Length);
            edits.Set(row, StackPanel.OrientationProperty, Orientation.Vertical);
            edits.Add(row, columns, 0);
            for (var index = 0; index < inputs.Length; index++)
            {
                edits.Move(row, columns, inputs[index], index);
                Axis(inputs[index], axes[index], index, edits);
            }
        }

        private void Axis(TextBox input, string axis, int index, LayoutEdits edits)
        {
            edits.Set(input, Grid.ColumnProperty, index);
            edits.Set(input, FrameworkElement.TagProperty, axis);
            edits.Set(input, FrameworkElement.WidthProperty, double.NaN);
            edits.Set(input, FrameworkElement.MinWidthProperty, 0d);
            edits.Set(input, FrameworkElement.MarginProperty, new Thickness(index == 0 ? 0 : 3, 0, 0, 0));
            edits.Set(input, Control.PaddingProperty, new Thickness(1, 1, 3, 1));
            Input(input, edits, theme.AnimationTemplate("AxisInput"));
        }

        private void Input(TextBox input, LayoutEdits edits, ControlTemplate? template = null)
        {
            edits.OverrideResourceValue(input, Control.TemplateProperty, template ?? theme.KitbashTemplate("FieldInput"));
            edits.Set(input, FrameworkElement.MinHeightProperty, 24d);
            edits.Set(input, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            edits.Set(input, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            edits.UseTemplateValidation(input);
        }

        private static void FieldLabel(TextBlock label, LayoutEdits edits)
        {
            edits.Set(label, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 2, 6, 2));
            edits.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            if (label.Text.EndsWith(':') || label.Text.EndsWith('：'))
                edits.Set(label, TextBlock.TextProperty, label.Text.TrimEnd(':', '：').TrimEnd());
        }
    }
}
