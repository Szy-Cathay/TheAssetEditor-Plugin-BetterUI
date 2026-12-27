using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using Editors.Appearance.Theme;
using Material.Icons;

namespace Editors.Appearance.Compatibility;

internal sealed class AnimationEditorPlayer(ThemeStyles theme, LayoutEdits edits)
{
    private static readonly (MaterialIconKind Icon, string Tooltip)[] Transport =
    [
        (MaterialIconKind.SkipPrevious, "FirstFrame"), (MaterialIconKind.StepBackward, "PreviousFrame"),
        (MaterialIconKind.PlayPause, "PlayPause"), (MaterialIconKind.StepForward, "NextFrame"),
        (MaterialIconKind.SkipNext, "LastFrame"),
    ];

    public void Apply(UserControl player)
    {
        if (player.Content is not Grid { Children: [ToggleButton toggle, Grid body] } root ||
            body.Children is not [FrameworkElement timeline, Grid controls, ListView slots] ||
            controls.Children is not [DockPanel main, StackPanel telemetry, StackPanel transport, CheckBox loop] ||
            main.Children is not [Label title, ComboBox picker])
            throw new InvalidOperationException("The shared animation player layout has changed.");

        edits.Set(root.RowDefinitions[0], RowDefinition.HeightProperty, GridLength.Auto);
        edits.Set(root.RowDefinitions[1], RowDefinition.HeightProperty, GridLength.Auto);
        edits.Set(toggle, Control.TemplateProperty, theme.KitbashTemplate("KitbashAnimationBar"));
        edits.Set(toggle, ContentControl.ContentProperty, KitbashStyles.Loc("Animation"));
        edits.Set(toggle, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(toggle, FrameworkElement.NameProperty, "AppearanceEditorHostAnimationBar");
        edits.Set(toggle, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);

        edits.Set(body, FrameworkElement.NameProperty, "AppearanceEditorHostPlayer");
        edits.Set(body, FrameworkElement.MarginProperty, new Thickness(7, 5, 7, 7));
        edits.Set(body.RowDefinitions[1], RowDefinition.HeightProperty, GridLength.Auto);
        var slotRow = new RowDefinition { Height = GridLength.Auto };
        body.RowDefinitions.Add(slotRow);
        edits.OnRestore(() => body.RowDefinitions.Remove(slotRow));
        edits.Set(body.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        edits.Set(body.ColumnDefinitions[1], ColumnDefinition.WidthProperty, new GridLength(0));
        edits.Set(body.ColumnDefinitions[2], ColumnDefinition.WidthProperty, new GridLength(0));
        edits.Set(slots, Grid.RowProperty, 2);
        edits.Set(slots, Grid.ColumnProperty, 0);
        edits.Set(controls, Grid.ColumnSpanProperty, 3);
        edits.Set(controls, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
        edits.Set(timeline, FrameworkElement.MarginProperty, new Thickness(0));
        var well = edits.Gate(body, timeline);
        well.Name = "AppearanceAnimationTimeline";
        well.CornerRadius = new CornerRadius(6);
        well.Padding = new Thickness(6, 3, 6, 3);
        well.BorderThickness = new Thickness(1);
        well.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Card");
        well.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");

        // Keep the four native groups and their children, including all click delegates and bindings.
        var band = new DockPanel { Name = "AppearanceAnimationTransport", Margin = new Thickness(0, 5, 0, 5) };
        var actions = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var readings = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Left);
        band.Children.Add(actions);
        band.Children.Add(readings);
        edits.Add(controls, band, 0);
        foreach (var group in new FrameworkElement[] { transport, loop })
            edits.Move(controls, actions, group, actions.Children.Count);
        foreach (var group in new FrameworkElement[] { telemetry, main })
            edits.Move(controls, readings, group, readings.Children.Count);
        foreach (var row in controls.RowDefinitions)
            edits.Set(row, RowDefinition.HeightProperty, GridLength.Auto);

        edits.Set(transport, FrameworkElement.MarginProperty, new Thickness(0, 0, 5, 0));
        var buttons = transport.Children.OfType<ButtonBase>().ToArray();
        for (var index = 0; index < buttons.Length; index++)
        {
            var button = buttons[index];
            var (icon, tooltip) = Transport[index];
            edits.Set(button, ContentControl.ContentProperty, KitbashStyles.Icon(icon, 16));
            edits.Set(button, FrameworkElement.HeightProperty, 26d);
            edits.Set(button, FrameworkElement.WidthProperty, button is ToggleButton ? 34d : 27d);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(1, 0, 1, 0));
            edits.Set(button, Control.FontSizeProperty, 12d);
            edits.Set(button, Control.PaddingProperty, new Thickness(0));
            if (button is ToggleButton)
            {
                edits.Set(button, Control.TemplateProperty, theme.AnimationTemplate("PlayPause"));
                edits.Resource(button, Control.ForegroundProperty, "Appearance.FocusInk");
            }
            else
                edits.Set(button, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
            edits.Set(button, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            edits.Set(button, FrameworkElement.ToolTipProperty, KitbashStyles.Loc("Player." + tooltip));
        }
        edits.Set(loop, FrameworkElement.MarginProperty, new Thickness(2, 0, 14, 0));
        edits.Set(loop, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        edits.Set(loop, Control.TemplateProperty, theme.Template("CheckChrome"));
        edits.Set(telemetry, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        edits.Set(telemetry, StackPanel.OrientationProperty, Orientation.Horizontal);
        edits.Set(telemetry, Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
        edits.Set(telemetry, FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        foreach (var group in telemetry.Children.OfType<StackPanel>())
        {
            edits.Set(group, FrameworkElement.MarginProperty, new Thickness(0, 0, 12, 0));
            if (group.Children[0] is TextBlock caption)
                edits.Resource(caption, TextBlock.ForegroundProperty, "Appearance.Muted");
        }
        if (telemetry.Children[1] is StackPanel { Children: [TextBlock time, _, TextBlock suffix, _, _, TextBlock max] } timeReadout)
        {
            edits.Collapse(time);
            edits.Set(suffix, TextBlock.TextProperty, " fps · ");
            edits.Collapse(max);
            var duration = new TextBlock();
            duration.SetBinding(TextBlock.TextProperty, new Binding("SelectedAnimationMaxTime.Value") { StringFormat = "{0:0.00} s" });
            edits.Add(timeReadout, duration, timeReadout.Children.Count);
        }
        edits.Set(main, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        if (title.Content is string captionText)
            edits.Set(title, ContentControl.ContentProperty, captionText.TrimEnd().TrimEnd(':', '：'));
        edits.Set(title, Control.PaddingProperty, new Thickness(0, 0, 6, 0));
        edits.Set(title, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        edits.Resource(title, Control.ForegroundProperty, "Appearance.Muted");
        edits.Set(picker, FrameworkElement.MinWidthProperty, 105d);
        edits.Set(picker, FrameworkElement.MaxWidthProperty, 170d);
        edits.Set(picker, FrameworkElement.MinHeightProperty, 24d);
        edits.Set(picker, Control.TemplateProperty, theme.Template("EditableComboChrome"));

        edits.Set(slots, Control.BorderThicknessProperty, new Thickness(0));
        edits.Set(slots, FrameworkElement.MaxHeightProperty, 140d);
        edits.Set(slots, Control.PaddingProperty, new Thickness(4, 0, 4, 1));
        edits.Resource(slots, Control.BackgroundProperty, "Appearance.Surface.Card");
        var slotsWell = edits.Gate(body, slots);
        slotsWell.Name = "AppearanceAnimationSlots";
        slotsWell.CornerRadius = new CornerRadius(6);
        slotsWell.Padding = new Thickness(3, 1, 3, 1);
        slotsWell.BorderThickness = new Thickness(1);
        slotsWell.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Card");
        slotsWell.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
        if (slots.View is GridView table)
        {
            edits.Set(table.Columns[0], GridViewColumn.WidthProperty, 112d);
            edits.Set(table.Columns[1], GridViewColumn.WidthProperty, 72d);
            edits.Bind(table.Columns[2], GridViewColumn.WidthProperty, new Binding(nameof(FrameworkElement.ActualWidth))
            {
                Source = slots, Converter = new AnimationColumnWidth(),
            });
            var headers = new Style(typeof(GridViewColumnHeader), table.ColumnHeaderContainerStyle);
            headers.Setters.Add(new Setter(Control.TemplateProperty, theme.AnimationTemplate("SlotHeader")));
            edits.Set(table, GridView.ColumnHeaderContainerStyleProperty, headers);
            var rows = new Style(typeof(ListViewItem), slots.ItemContainerStyle);
            rows.Setters.Add(new Setter(Control.TemplateProperty, theme.AnimationTemplate("SlotRow")));
            rows.Setters.Add(new Setter(Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            rows.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 24d));
            edits.Set(slots, ItemsControl.ItemContainerStyleProperty, rows);
        }
    }

    private sealed class AnimationColumnWidth : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is double width ? Math.Max(130, width - 204) : 130d;

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            Binding.DoNothing;
    }
}
