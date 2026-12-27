using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles
{
    private sealed partial class EditorLayout
    {
        private static Binding VfxBinding(string path, string mode) =>
            new(path) { Mode = BindingMode.OneWay, Converter = VfxDisplay.Instance, ConverterParameter = mode };

        private static MultiBinding VfxNode(string mode, string second) => new()
        {
            Converter = VfxDisplay.Instance, ConverterParameter = mode, Mode = BindingMode.OneWay,
            Bindings = { new Binding("SelectedNode.Kind"), new Binding(second) },
        };

        // AE 0.81 has no French VFX resource file. Limit fallback translations to static
        // captions in this editor, never change host resources or substitute a bound value.
        private readonly Dictionary<string, string> _vfxCaptions = new(StringComparer.Ordinal);

        private void VfxCaptions(DockPanel root)
        {
            string[] keys = [
                "Quality", "ThisTierOnly", "NoModifiersAtThisTierSo", "AddProperty", "AddModifier",
                "RemoveModifier", "DuplicateEmitter", "Rename", "RemoveEmitter", "Type",
                "NewEmitter", "AddReference", "AddOverride", "AllOn", "AllOff",
                "RemoveReference", "RemoveOverride", "Browse", "Open", "Remove",
                "LoopAt", "Speed", "Grid", "Projectile", "Velocity",
                "Axis", "Static", "Channel", "CopyChannel", "RemoveChannel",
                "AddKey", "DeleteKey", "Mapping",
            ];
            foreach (var key in keys)
            {
                var native = LocExtension.GetText("VfxEditor." + key);
                var translated = VfxDisplay.Text("Caption." + key);
                if (native != translated)
                    _vfxCaptions[native] = translated;
            }
            TranslateVfxLabels(root, _layout);
        }

        private void TranslateVfxLabels(FrameworkElement container, LayoutEdits edits)
        {
            if (_vfxCaptions.Count == 0)
                return;
            foreach (var element in Nodes(container))
            {
                if (element is TextBlock text && !BindingOperations.IsDataBound(text, TextBlock.TextProperty) &&
                    _vfxCaptions.TryGetValue(text.Text, out var label))
                    edits.Set(text, TextBlock.TextProperty, label);
                if (element is ButtonBase { Content: string caption } button && _vfxCaptions.TryGetValue(caption, out var action))
                    edits.Set(button, ContentControl.ContentProperty, action);
            }
        }

        private void VfxProperty(Grid grid, LayoutEdits edits)
        {
            TranslateVfxLabels(grid, edits);
            var label = grid.Children.OfType<TextBlock>().Single();
            var entry = grid.Children.OfType<TextBox>().Single();
            var tools = grid.Children.OfType<StackPanel>().Single();
            var remove = grid.Children.OfType<Button>().Single();
            edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(128));
            edits.Set(grid.ColumnDefinitions[1], ColumnDefinition.MinWidthProperty, 56d);
            edits.Set(grid.RowDefinitions[0], RowDefinition.MinHeightProperty, 26d);
            edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
            edits.Set(label, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            edits.Set(entry, FrameworkElement.MinHeightProperty, 26d);
            edits.Set(entry, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            foreach (var button in tools.Children.OfType<Button>().Append(remove))
            {
                edits.Set(button, FrameworkElement.MinHeightProperty, 26d);
                edits.Set(button, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
                edits.Set(button, Control.PaddingProperty, new Thickness(6, 1, 6, 1));
            }

            // File controls and inheritance notes must never take the value's last few pixels.
            // Reserve a row for them only when they have something to show.
            var extra = new RowDefinition { Height = GridLength.Auto };
            grid.RowDefinitions.Insert(1, extra);
            edits.OnRestore(() => grid.RowDefinitions.Remove(extra));
            foreach (var child in grid.Children.OfType<FrameworkElement>().Where(e => Grid.GetRow(e) == 1))
                edits.Set(child, Grid.RowProperty, 2);
            var path = grid.DataContext?.GetType().GetProperty("IsPath")?.GetValue(grid.DataContext) is true;
            edits.Set(tools, Grid.RowProperty, path ? 2 : 1);
            edits.Set(tools, Grid.ColumnProperty, path ? 1 : 0);
            edits.Set(tools, Grid.ColumnSpanProperty, path ? 3 : 4);
            edits.Set(tools, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            var flow = new WrapPanel();
            edits.Add(tools, flow, 0);
            edits.Set(tools, StackPanel.OrientationProperty, Orientation.Vertical);
            foreach (var child in tools.Children.OfType<FrameworkElement>().Skip(1).ToArray())
            {
                if (child is TextBlock note)
                {
                    edits.Bind(note, UIElement.VisibilityProperty, VfxBinding("Note", "HasNote"));
                    edits.Rebind(note, TextBlock.TextProperty, VfxBinding("Note", "Message"));
                    edits.Set(note, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
                    edits.Set(note, FrameworkElement.MarginProperty, new Thickness(0));
                    edits.Resource(note, TextBlock.ForegroundProperty, "Appearance.Muted");
                }
                edits.Move(tools, flow, child, flow.Children.Count);
            }
            if (path)
            {
                edits.Set(label, Grid.ColumnSpanProperty, 3);
                edits.Set(entry, Grid.RowProperty, 1);
                edits.Set(entry, Grid.ColumnProperty, 0);
                edits.Set(entry, Grid.ColumnSpanProperty, 4);
                var thumbnail = grid.Children.OfType<Image>().Single();
                edits.Set(thumbnail, Grid.ColumnProperty, 0);
                edits.Set(thumbnail, FrameworkElement.MaxWidthProperty, 100d);
                edits.Set(tools, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 0));
                edits.Set(entry, TextBox.TextWrappingProperty, TextWrapping.Wrap);
                edits.Set(entry, FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 0));
            }
        }

        private static void CurvePlot(StackPanel curve, LayoutEdits edits)
        {
            var plot = curve.Children.OfType<Border>().Single();
            edits.Resource(plot, Border.BorderBrushProperty, "Appearance.Divider");
            edits.Resource(plot, Border.BackgroundProperty, "Appearance.Surface.Control");
            edits.Set(plot, Border.CornerRadiusProperty, new CornerRadius(6));
            edits.Set(plot, FrameworkElement.WidthProperty, double.NaN);
            edits.Set(plot, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            edits.Set(plot, FrameworkElement.HeightProperty, 100d);
            edits.Set(plot, Border.PaddingProperty, new Thickness(6, 5, 6, 5));
            // AE samples all channels in a shared 300 by 80 space. Scale them together to preserve
            // their common range, line weights, tooltips and the selected-channel highlight.
            var graph = (ItemsControl)plot.Child;
            var scale = new Viewbox { Stretch = Stretch.Fill, Name = "AppearanceVfxGraph" };
            plot.Child = scale;
            scale.Child = graph;
            edits.OnRestore(() => { scale.Child = null; plot.Child = graph; });
            edits.Set(graph, FrameworkElement.WidthProperty, 300d);
            edits.Set(graph, FrameworkElement.HeightProperty, 80d);
            var range = curve.Children.OfType<TextBlock>().Single(t => Path(t, TextBlock.TextProperty) == "Range");
            edits.Rebind(range, TextBlock.TextProperty, VfxBinding("Range", "Range"));
            edits.Set(range, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            edits.Set(range, UIElement.OpacityProperty, 1d);
            edits.Resource(range, TextBlock.ForegroundProperty, "Appearance.Muted");
        }

        private void CurveKey(StackPanel row, LayoutEdits edits)
        {
            var controls = row.Children.OfType<Control>().ToArray();
            edits.Set(row, StackPanel.OrientationProperty, Orientation.Vertical);
            var values = new UniformGrid { Columns = 2 };
            var tangents = new UniformGrid { Columns = 3, Margin = new Thickness(0, 1, 0, 1) };
            edits.Add(row, values, 0);
            edits.Add(row, tangents, 1);
            var captions = new[] { "TangentInX", "TangentInY", "TangentOutX", "TangentOutY", "KeyFlag" };
            for (var i = 0; i < controls.Length; i++)
            {
                var input = controls[i];
                if (i < 4)
                {
                    var pair = new DockPanel { Margin = new Thickness(1, 2, 1, 1) };
                    var key = i switch { 0 => "Time", 1 => "Value", 2 => "In", _ => "Out" };
                    var caption = new TextBlock { Text = VfxDisplay.Text("Caption." + key),
                        MinWidth = 23, Margin = new Thickness(1, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
                    caption.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
                    pair.Children.Add(caption);
                    values.Children.Add(pair);
                    edits.Move(row, pair, input, 1);
                    edits.Set(input, FrameworkElement.WidthProperty, double.NaN);
                    edits.Set(input, FrameworkElement.MinHeightProperty, 25d);
                    edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0));
                }
                else
                {
                    var slot = new Border { Margin = new Thickness(1) };
                    tangents.Children.Add(slot);
                    edits.MoveToChild(row, slot, input);
                    Axis((TextBox)input, Loc(captions[i - 4]), 0, edits);
                }
                edits.Bind(input, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = input });
            }

            // Measure the translated prefix with the AxisInput template's font. Leave room
            // for a sign and decimal digits even for the longer French captions.
            var prefix = new TextBlock { FontSize = 10 };
            var cellWidth = 0d;
            foreach (var key in captions)
            {
                prefix.Text = Loc(key);
                prefix.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                cellWidth = Math.Max(cellWidth, prefix.DesiredSize.Width + 54);
            }
            void Fit(object? sender, SizeChangedEventArgs? args)
            {
                var width = row.ActualWidth;
                values.Columns = width >= 448 ? 4 : 2;
                tangents.Columns = width >= 5 * cellWidth ? 5 : width >= 3 * cellWidth ? 3 : 2;
            }
            Fit(null, null);
            row.SizeChanged += Fit;
            edits.OnRestore(() => row.SizeChanged -= Fit);
        }

        private void VfxStart(Grid stage, ToolBar toolbar, TextBlock error)
        {
            var quality = toolbar.Items.OfType<ComboBox>().Single();
            _layout.Set(quality, ItemsControl.ItemTemplateProperty, theme.VisualDataTemplate("VfxTier"));
            _layout.Set(quality, FrameworkElement.HeightProperty, 26d);
            _layout.Set(quality, FrameworkElement.WidthProperty, 106d);
            var check = toolbar.Items.OfType<CheckBox>().Single();
            _layout.Set(check, FrameworkElement.MarginProperty, new Thickness(9, 0, 4, 0));
            _layout.Set(check, FrameworkElement.ToolTipProperty, VfxDisplay.Text("TierHint"));
            _layout.Set(toolbar.Items.OfType<TextBlock>().Single(), FrameworkElement.MarginProperty, new Thickness(9, 0, 6, 0));

            // The native LoadError also holds the initial no-file hint. Keep actual failures visible.
            _layout.Rebind(error, TextBlock.TextProperty, VfxBinding("LoadError", "Error"));
            var box = SceneOverlay.PanelCard("AppearanceVfxStart");
            box.HorizontalAlignment = HorizontalAlignment.Center;
            box.VerticalAlignment = VerticalAlignment.Center;
            box.Padding = new Thickness(20, 14, 20, 16);
            box.SetBinding(UIElement.VisibilityProperty, VfxBinding("LoadError", "Empty"));
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = VfxDisplay.Text("Empty"), FontWeight = FontWeights.Normal,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 12) });
            var buttons = new UniformGrid { Columns = 2 };
            foreach (var (key, command) in new[] { ("New", "NewFileCommand"), ("Open", "OpenFileCommand") })
            {
                var button = new Button { Content = VfxDisplay.Text(key), MinWidth = 100, Padding = new Thickness(10, 3, 10, 3),
                    Margin = new Thickness(4, 0, 4, 0), FontWeight = FontWeights.Normal };
                button.SetBinding(ButtonBase.CommandProperty, new Binding(command));
                if (key == "Open")
                    new AnimationEditorForms(theme, _layout).Primary(button, 30, FontWeights.Normal);
                buttons.Children.Add(button);
            }
            body.Children.Add(buttons);
            box.Child = body;
            _layout.Add(stage, box, stage.Children.Count);
        }

        private void VfxInspector(DockPanel inspector, ScrollViewer scroll, TreeView tree)
        {
            var header = inspector.Children.OfType<StackPanel>().Single();
            var title = new TextBlock { Name = "AppearanceVfxHeading", Height = 24,
                FontWeight = FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(6, 2, KitbashPanelHandles.EndInset, 0) };
            title.SetBinding(TextBlock.TextProperty, VfxNode("Title", "SelectedNode.Label"));
            title.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text") { Source = title });
            DockPanel.SetDock(title, Dock.Top);
            _layout.Add(inspector, title, 0);

            // Only the title is pinned. Long action rows and the fields share one vertical scroll area.
            var body = new StackPanel();
            _layout.WrapContent(scroll, body);
            _layout.Move(inspector, body, header, 0);
            _layout.Set(header, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
            foreach (var button in Nodes(header).OfType<Button>().ToArray())
            {
                if (Command(button) is "AddPropertyCommand" or "AddModifierCommand" or "NewEmitterCommand")
                    new AnimationEditorForms(theme, _layout).Primary(button, 26, FontWeights.Normal);
                else
                    _layout.Set(button, Control.FontWeightProperty, FontWeights.Normal);
                if (Command(button) == "CopyUltraBlockCommand")
                    _layout.Set(button, ContentControl.ContentProperty, VfxDisplay.Text("CopyUltra"));
                _layout.Set(button, FrameworkElement.MinHeightProperty, 26d);
                _layout.Set(button, Control.PaddingProperty, new Thickness(7, 2, 7, 2));
                _layout.Set(button, FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 4));
            }
            foreach (var row in header.Children.OfType<StackPanel>().ToArray())
            {
                var items = row.Children.OfType<FrameworkElement>().ToArray();
                _layout.Set(row, StackPanel.OrientationProperty, Orientation.Vertical);
                _layout.Set(row, FrameworkElement.MarginProperty, new Thickness(0));
                var actions = new WrapPanel();
                _layout.Add(row, actions, row.Children.Count);
                foreach (var input in items.OfType<Control>().Where(c => c is TextBox or ComboBox))
                {
                    _layout.Set(input, FrameworkElement.WidthProperty, double.NaN);
                    _layout.Set(input, FrameworkElement.HeightProperty, 26d);
                    _layout.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 4));
                    _layout.Set(input, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                    if (input is TextBox)
                        _layout.Bind(input, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = input });
                }
                // Pair the picker with its primary action, then let secondary actions flow below.
                var picker = items.OfType<ComboBox>().FirstOrDefault();
                var primary = items.OfType<Button>().FirstOrDefault();
                if (picker != null)
                {
                    var pair = new DockPanel();
                    _layout.Add(row, pair, row.Children.IndexOf(picker));
                    if (primary != null)
                    {
                        _layout.Set(primary, DockPanel.DockProperty, Dock.Right);
                        _layout.Move(row, pair, primary, 0);
                    }
                    else if (items[0] is TextBlock type)
                    {
                        _layout.Move(row, pair, type, 0);
                        _layout.Set(type, FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 4));
                    }
                    _layout.Move(row, pair, picker, pair.Children.Count);
                }
                foreach (var button in row.Children.OfType<Button>().ToArray())
                    _layout.Move(row, actions, button, actions.Children.Count);
                foreach (var warning in row.Children.OfType<TextBlock>())
                {
                    _layout.Set(warning, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
                    _layout.Set(warning, FrameworkElement.MarginProperty, new Thickness(0, 2, 4, 6));
                }
            }

            void ResetScroll(object sender, RoutedPropertyChangedEventArgs<object> args) => scroll.ScrollToTop();
            tree.SelectedItemChanged += ResetScroll;
            _layout.OnRestore(() => tree.SelectedItemChanged -= ResetScroll);
        }

        private static void VfxDetailsVisibility(Border card, GridSplitter splitter, bool hidden)
        {
            // Auto-hiding an empty selection must never change the user's collapse preference.
            foreach (FrameworkElement node in new FrameworkElement[] { card, splitter })
                if (hidden)
                    node.Visibility = Visibility.Hidden;
                else
                    node.SetBinding(UIElement.VisibilityProperty, VfxNode("HasContent", "Rows.Count"));
        }
    }
}
