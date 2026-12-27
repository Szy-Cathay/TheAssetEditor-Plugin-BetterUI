using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationMetadataStyles(ThemeStyles theme, LayoutEdits edits, bool superView = false)
{
    private const double LabelWidth = 108, LabelGap = 8, VectorWrapWidth = 480;
    private static readonly VectorLabelDock LabelDock = new();

    public void Entries(DockPanel panel)
    {
        if (panel.Children.OfType<ListView>().SingleOrDefault() is not { ItemContainerStyle: { } native } list)
            return;
        var entries = new Style(typeof(ListViewItem), native);
        entries.Setters.Add(new Setter(Control.TemplateProperty, theme.AnimationTemplate("MetadataEntryItem")));
        entries.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 26d));
        entries.Setters.Add(new Setter(Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
        entries.Triggers.Add(Foreground("IsDecodedCorrectly", true, "Appearance.Text"));
        entries.Triggers.Add(Foreground("IsDecodedCorrectly", false, "Appearance.Danger"));
        edits.Set(list, ItemsControl.ItemContainerStyleProperty, entries);
        StyleList(list);
        edits.Set(list, FrameworkElement.NameProperty, "AppearanceMetadataEntries");
    }

    public void Attributes(Border card)
    {
        if (card.Child is not Grid { Children: [StackPanel description, ListView list] })
            return;
        edits.Set(description, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 7));
        if (description.Children is [TextBlock heading, TextBlock detail])
        {
            DescribeTag(heading, detail);
            var selected = new Style(typeof(Border), card.Style);
            var empty = new DataTrigger { Binding = new Binding("SelectedTag"), Value = null };
            empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            selected.Triggers.Add(empty);
            edits.Set(card, FrameworkElement.StyleProperty, selected);
        }
        edits.Set(list, FrameworkElement.NameProperty, "AppearanceMetadataAttributes");
        // Each tag contains a small, heterogeneous set of editors. Keep each editor with its typed field.
        edits.Set(list, VirtualizingPanel.IsVirtualizingProperty, false);
        StyleList(list);
        var rows = new Dictionary<ContentControl, LayoutEdits>();
        list.LayoutUpdated += Realize;
        edits.OnRestore(() =>
        {
            list.LayoutUpdated -= Realize;
            foreach (var row in rows.Keys.ToArray())
                RestoreRow(row);
        });

        void Realize(object? sender, EventArgs args)
        {
            if (!list.IsVisible)
                return;
            // Keep the native implicit DataTemplates, including their live validation and tooltips.
            foreach (var row in EditorSurfaceStyles.Descendants(list).OfType<ContentControl>().ToArray())
            {
                if (rows.ContainsKey(row) || row.Content is not DockPanel
                    {
                        Children: [ContentControl warning, Border divider, Label label, Label colon, FrameworkElement input]
                    } panel || !IsFieldLabel(label))
                    continue;

                var layout = new LayoutEdits();
                rows.Add(row, layout);
                row.Unloaded += Unloaded;
                StyleRow(layout, panel, warning, divider, label, colon, input, !superView && StartsGroup(list, row));
            }
        }

        void Unloaded(object sender, RoutedEventArgs args) => RestoreRow((ContentControl)sender);

        void RestoreRow(ContentControl row)
        {
            row.Unloaded -= Unloaded;
            if (rows.Remove(row, out var layout))
                layout.Restore();
        }
    }

    private void StyleList(ListView list) =>
        edits.Set(list, Control.TemplateProperty, theme.AnimationTemplate("MetadataItems"));

    // v0.81 moved FieldName from Label.Content to a nested TextBlock.
    private static bool IsFieldLabel(Label label) => label.Content is TextBlock text
        ? BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path == "FieldName"
        : BindingOperations.GetBinding(label, ContentControl.ContentProperty)?.Path.Path == "FieldName";

    private void StyleRow(LayoutEdits layout, DockPanel row, ContentControl warning, Border divider,
        Label label, Label colon, FrameworkElement input, bool startsGroup)
    {
        layout.Set(row, FrameworkElement.NameProperty, "AppearanceMetadataField");
        layout.Set(row, FrameworkElement.MarginProperty, new Thickness(0, startsGroup ? 7 : 0, 0, 6));
        layout.Remove(row, divider);
        layout.Remove(row, colon);
        layout.Set(label, FrameworkElement.WidthProperty, LabelWidth);
        layout.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, LabelGap, 0));
        layout.Set(label, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        layout.Set(label, Control.PaddingProperty, new Thickness(0));
        layout.Set(label, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
        layout.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        layout.Set(label, Control.FontWeightProperty, FontWeights.Normal);
        layout.Resource(label, Control.ForegroundProperty, "Appearance.Muted");
        FieldCaption(layout, label);
        if (label.Content is TextBlock caption)
        {
            layout.Set(caption, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            layout.Resource(caption, TextBlock.ForegroundProperty, "Appearance.Muted");
        }
        else
            layout.Set(label, ContentControl.ContentTemplateProperty, theme.KitbashFieldLabel);

        layout.Set(warning, ContentControl.ContentProperty, KitbashStyles.Icon(Material.Icons.MaterialIconKind.AlertCircleOutline, 13));
        layout.Set(warning, DockPanel.DockProperty, Dock.Right);
        layout.Set(warning, FrameworkElement.MarginProperty, new Thickness(3, 0, 0, 0));
        layout.Set(warning, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        layout.Resource(warning, Control.ForegroundProperty, "Appearance.Danger");

        if (input is TextBox text)
        {
            var field = new Style(typeof(TextBox), text.Style);
            if (Property(text.DataContext)?.PropertyType == typeof(bool))
                input = BooleanField(layout, row, text, field);
            field.Triggers.Add(Foreground(nameof(TextBox.IsReadOnly), true, "Appearance.Muted", self: true));
            if (superView)
                layout.Set(text, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
            else
            {
                field.Setters.Add(new Setter(Control.TemplateProperty, theme.KitbashTemplate("FieldInput")));
                var readOnly = new Trigger { Property = TextBox.IsReadOnlyProperty, Value = true };
                readOnly.Setters.Add(new Setter(Control.TemplateProperty, theme.AnimationTemplate("MetadataReadOnly")));
                field.Triggers.Add(readOnly);
                layout.Set(text, Control.FontWeightProperty, FontWeights.Normal);
            }
            layout.Set(text, FrameworkElement.StyleProperty, field);
            layout.Set(text, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            layout.Set(text, FrameworkElement.MinHeightProperty, 24d);
            layout.UseTemplateValidation(text);
        }
        else if (input is UserControl vector)
        {
            layout.Bind(label, DockPanel.DockProperty,
                new Binding(nameof(FrameworkElement.ActualWidth)) { Source = row, Converter = LabelDock });
            layout.Set(vector, FrameworkElement.MinWidthProperty, 0d);
            layout.Set(vector, FrameworkElement.MaxWidthProperty, double.PositiveInfinity);
            layout.Set(vector, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            new AnimationEditorForms(theme, layout).Vector(vector);
            if (vector.Content is Grid axes)
                foreach (var axis in axes.Children.OfType<TextBox>())
                {
                    // AE sizes Y from a narrower spacer. Leave the numeric bindings on all axes intact.
                    layout.SubstituteBinding(axis, FrameworkElement.WidthProperty, double.NaN);
                    layout.Set(axis, FrameworkElement.MarginProperty, new Thickness(1.5, 0, 1.5, 0));
                    layout.Bind(axis, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBox.Text)) { Source = axis });
                    if (!superView)
                        layout.Set(axis, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
                    layout.Set(axis, Control.FontSizeProperty, 11d);
                    layout.Set(axis, Control.FontWeightProperty, FontWeights.Normal);
                }
        }

        var frame = layout.Gate(superView ? row : FieldSlot(layout, row, input), input);
        frame.Name = "AppearanceMetadataInputFrame";
        frame.CornerRadius = new CornerRadius(5);
        frame.BorderThickness = new Thickness(1);
        var validation = new Style(typeof(Border));
        if (!superView && input is TextBox)
        {
            validation.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Appearance.Border")));
            var readOnly = new DataTrigger { Binding = new Binding("IsReadOnly"), Value = true };
            readOnly.Setters.Add(new Setter(Border.BorderBrushProperty, null));
            validation.Triggers.Add(readOnly);
        }
        var invalid = new DataTrigger { Binding = new Binding("IsValid"), Value = false };
        invalid.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Appearance.Danger")));
        validation.Triggers.Add(invalid);
        frame.Style = validation;
    }

    private static bool StartsGroup(ListView list, ContentControl row)
    {
        // Only add space at known section boundaries. Never reorder native fields or group unknown data.
        if (ItemsControl.ContainerFromElement(list, row) is not ListViewItem item)
            return false;
        var index = list.ItemContainerGenerator.IndexFromContainer(item);
        return index > 0 && Section(row.DataContext) is { } section && section != Section(list.Items[index - 1]);

        static string? Section(object? field) => Property(field)?.Name switch
        {
            "StartTime" or "EndTime" or "BlendInTime" or "BlendOutTime" or "EffectStartTime" or "EffectEndTime" => "Time",
            "Filter" or "Id" or "Version" => "General",
            "VfxName" or "VfxString" or "EffectType" or "Tracking" or "TerrainMutable" or "DistanceCulled" or "ScalesWithParent" => "Effect",
            "Position" or "Orientation" or "Scale" or "NodeIndex" or "Rotation" or "Direction" or "BonePosition" or "StartPosition" or "EndPosition" => "Transform",
            "TorsoWeight" or "NeckWeight" or "LeftArmWeight" or "RightArmWeight" or "LegsWeight" or "GenericWeight" => "Weights",
            _ => null,
        };
    }

    private static Panel FieldSlot(LayoutEdits layout, DockPanel row, FrameworkElement input)
    {
        // A capped star column follows the space remaining after the label, warning and scrollbar.
        // A width bound to the row itself can keep the row wider than the viewport after a resize.
        var type = Property(row.DataContext)?.PropertyType;
        if (input is not UserControl && type != typeof(int) && type != typeof(float) && type != typeof(byte))
            return row;
        var slot = new Grid { Name = "AppearanceMetadataSlot" };
        slot.ColumnDefinitions.Add(new ColumnDefinition { MaxWidth = input is UserControl ? 426 : 180 });
        layout.Add(row, slot, row.Children.Count);
        layout.Move(row, slot, input, 0);
        return slot;
    }

    private sealed class VectorLabelDock : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is double width && width >= VectorWrapWidth ? Dock.Left : Dock.Top;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            Binding.DoNothing;
    }

    private static DataTrigger Foreground(string path, bool value, string resource, bool self = false)
    {
        var binding = new Binding(path);
        if (self)
            binding.RelativeSource = RelativeSource.Self;
        var trigger = new DataTrigger { Binding = binding, Value = value };
        trigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(resource)));
        return trigger;
    }
}
