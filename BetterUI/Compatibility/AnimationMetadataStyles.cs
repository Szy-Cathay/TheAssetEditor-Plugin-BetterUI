using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;

namespace Editors.Appearance.Compatibility;

internal sealed class AnimationMetadataStyles(ThemeStyles theme, LayoutEdits edits)
{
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
        if (description.Children is [TextBlock title, TextBlock text])
        {
            edits.Set(title, TextBlock.FontWeightProperty, FontWeights.Normal);
            edits.Resource(title, TextBlock.ForegroundProperty, "Appearance.Muted");
            edits.Set(title, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 2));
            edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Text");
            var descriptionStyle = new Style(typeof(TextBlock), text.Style);
            descriptionStyle.Triggers.Add(MissingDescription(text, Visibility.Collapsed));
            edits.Set(text, FrameworkElement.StyleProperty, descriptionStyle);
            var placeholder = new TextBlock
            {
                Text = AnimationEditorStyles.Loc("MetadataDescriptionUnavailable"),
                FontWeight = FontWeights.Normal
            };
            var placeholderStyle = new Style(typeof(TextBlock));
            placeholderStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            placeholderStyle.Triggers.Add(MissingDescription(text, Visibility.Visible));
            placeholder.Style = placeholderStyle;
            placeholder.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            edits.Add(description, placeholder, description.Children.Count);
        }
        edits.Set(list, FrameworkElement.NameProperty, "AppearanceMetadataAttributes");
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
                StyleRow(layout, panel, warning, divider, label, colon, input);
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

    private static DataTrigger MissingDescription(TextBlock text, Visibility visibility)
    {
        var trigger = new DataTrigger { Binding = new Binding(nameof(TextBlock.Text)) { Source = text }, Value = "Missing" };
        trigger.Setters.Add(new Setter(UIElement.VisibilityProperty, visibility));
        return trigger;
    }

    // v0.81 moved FieldName from Label.Content to a nested TextBlock.
    private static bool IsFieldLabel(Label label) => label.Content is TextBlock text
        ? BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path == "FieldName"
        : BindingOperations.GetBinding(label, ContentControl.ContentProperty)?.Path.Path == "FieldName";

    private void StyleRow(LayoutEdits layout, DockPanel row, ContentControl warning, Border divider,
        Label label, Label colon, FrameworkElement input)
    {
        layout.Set(row, FrameworkElement.NameProperty, "AppearanceMetadataField");
        layout.Set(row, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        layout.Remove(row, divider);
        layout.Remove(row, colon);
        layout.Set(label, FrameworkElement.WidthProperty, 108d);
        layout.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        layout.Set(label, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        layout.Set(label, Control.PaddingProperty, new Thickness(0));
        layout.Set(label, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
        layout.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        layout.Set(label, Control.FontWeightProperty, FontWeights.Normal);
        layout.Resource(label, Control.ForegroundProperty, "Appearance.Muted");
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
            field.Triggers.Add(Foreground(nameof(TextBox.IsReadOnly), true, "Appearance.Muted", self: true));
            layout.Set(text, FrameworkElement.StyleProperty, field);
            layout.Set(text, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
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
                    layout.Set(axis, Control.FontSizeProperty, 11d);
                    layout.Set(axis, Control.FontWeightProperty, FontWeights.Normal);
                }
        }

        var frame = layout.Gate(row, input);
        frame.Name = "AppearanceMetadataInputFrame";
        frame.CornerRadius = new CornerRadius(5);
        frame.BorderThickness = new Thickness(1);
        var validation = new Style(typeof(Border));
        var invalid = new DataTrigger { Binding = new Binding("IsValid"), Value = false };
        invalid.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Appearance.Danger")));
        validation.Triggers.Add(invalid);
        frame.Style = validation;
    }

    private sealed class VectorLabelDock : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is double width && width >= 345 ? Dock.Left : Dock.Top;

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
