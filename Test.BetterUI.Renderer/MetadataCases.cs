using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Material.Icons.WPF;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckMetadataEditor(string theme, UserControl root, string language)
    {
        var issues = new List<string>();
        string Text(string key) => _language.Get("Appearance.AnimationEditors." + key);
        var entries = Named<ListView>(root, "AppearanceMetadataEntries");
        var fields = Named<ListView>(root, "AppearanceMetadataAttributes");
        var files = Tools("AppearanceMetadataFileTools", "OpenActionCommand", "SaveActionCommand", "UndoCommand", "RedoCommand");
        Tools("AppearanceMetadataEntryTools", "NewActionCommand", "DeleteActionCommand", "MoveUpActionCommand",
            "MoveDownActionCommand", "CopyActionCommand", "PasteActionCommand");
        var item = (ListViewItem)entries.ItemContainerGenerator.ContainerFromIndex(0);
        if (!item.IsSelected || item.Template.FindName("AppearanceMetadataSelectionPill", item) != null ||
            item.Template.FindName("AppearanceMetadataSelection", item) is not Border { Margin.Top: >= 1 } ||
            CaptureSurface.Elements(root).OfType<TextBlock>().Any(t => t.IsVisible &&
                (t.FontWeight != FontWeights.Normal || t.Text == "Missing")) ||
            !CaptureSurface.Elements(root).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == Text("MetadataEntries")) ||
            Named<TextBlock>(root, "AppearanceMetadataFileVersion").Text != string.Format(Text("MetadataFileVersion"), 2))
            issues.Add("Metadata title, version, entry selection, description or font mismatch.");

        DockPanel Row(string field) => CaptureSurface.Elements(fields).OfType<Label>().Single(l =>
            l.IsVisible && Equals(l.ToolTip, field)).Parent as DockPanel ?? throw new InvalidOperationException(field);
        CheckBox Tracking() => CaptureSurface.Elements(Row("Tracking")).OfType<CheckBox>().Single();
        TextBox Scalar(string field) => CaptureSurface.Elements(Row(field)).OfType<TextBox>().Single();
        void Select(int index)
        {
            entries.SetCurrentValue(Selector.SelectedIndexProperty, index);
            CaptureSurface.Pump();
            if (!CaptureSurface.Elements(root).OfType<TextBlock>().Any(t => t.IsVisible &&
                t.GetBindingExpression(TextBlock.TextProperty)?.ParentBinding.Path.Path == "SelectedTag.DisplayName" &&
                t.Text == (index == 0 ? "EFFECT_12" : "EFFECT_11")))
                issues.Add("Selected entry heading did not follow selection.");
        }
        // The host changed from a bound string in 0.80 to a nested TextBlock in 0.81.
        string? Caption(string field) => Row(field).Children.OfType<Label>().Single().Content switch
        {
            string text => text,
            TextBlock block => block.Text,
            _ => null,
        };
        if (Caption("Version") != Text("MetadataVersion") || Caption("Start Time") != Text("SuperStartTime") ||
            !Scalar("Version").IsReadOnly || Scalar("Start Time").ActualWidth > 181 || Scalar("Vfx Name").ActualWidth < 300 ||
            Row("Start Time").Margin.Top == 0 || Row("Position").Margin.Top == 0 || root.InputBindings.Count < 3)
            issues.Add("Expected localized metadata labels, grouping, read-only version, field sizes or native shortcuts.");

        Select(1);
        Select(0);
        var before = Tracking().IsChecked == true;
        Tracking().SetCurrentValue(ToggleButton.IsCheckedProperty, !before);
        CaptureSurface.Pump();
        if (!files[2].IsEnabled || Tracking().DataContext.GetType().GetProperty("ValueAsString")!
            .GetValue(Tracking().DataContext)?.ToString() != (!before).ToString())
            issues.Add("Checkbox did not reach native edit history.");
        files[2].Command.Execute(null);
        CaptureSurface.Pump();
        if (Tracking().IsChecked != before || !files[3].IsEnabled) issues.Add("Metadata undo failed.");
        files[3].Command.Execute(null);
        CaptureSurface.Pump();
        if (Tracking().IsChecked == before) issues.Add("Metadata redo failed.");
        files[2].Command.Execute(null);
        CaptureSurface.Pump();

        var input = Scalar("Start Time");
        var original = input.Text;
        input.SetCurrentValue(TextBox.TextProperty, "invalid");
        CaptureSurface.Pump();
        if (input.Parent is not Border frame || !Equals(frame.BorderBrush, root.FindResource("Appearance.Danger")) ||
            !Row("Start Time").Children[0].IsVisible) issues.Add("Native validation warning or border missing.");
        input.SetCurrentValue(TextBox.TextProperty, original);
        CaptureSurface.Pump();
        if (Row("Start Time").Children[0].IsVisible) issues.Add("Native validation warning did not clear.");

        var grid = (Grid)Named<GridSplitter>(root, "AppearanceDocumentGutter").Parent;
        var left = grid.ColumnDefinitions[0];
        var initial = left.Width;
        try
        {
            left.Width = new GridLength(grid.ActualWidth - 320);
            CaptureSurface.Pump();
            var axes = CaptureSurface.Elements(fields).OfType<TextBox>().Where(t => t.Tag is "X" or "Y" or "Z").ToArray();
            if (axes.Length != 6 || axes.Max(t => t.ActualWidth) - axes.Min(t => t.ActualWidth) > 1.1 ||
                axes.Any(t => t.ExtentWidth > t.ViewportWidth + 1) ||
                DockPanel.GetDock(Row("Position").Children.OfType<Label>().Single()) != Dock.Top)
                issues.Add("Narrow metadata axes are clipped or uneven.");
            var right = BoundsInMain(Scalar("Vfx Name")).Right;
            foreach (var field in CaptureSurface.Elements(fields).OfType<TextBox>().Where(t => t.IsVisible))
                if (BoundsInMain(field).Right > right + 1)
                    issues.Add($"Field extends past the available width: {field.Text}");
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                BoundsInMain(Named<Border>(root, "AppearanceMetadataAttributeCard")),
                Path.Combine(output, theme, $"Metadata-{language}-narrow.png"), magnification: 1);
            Console.WriteLine($"METADATA {theme}/{language} tools=10 axes={axes.Length} width={fields.ActualWidth:0} " + string.Join(" ", issues));
        }
        finally
        {
            left.Width = initial;
            CaptureSurface.Pump();
        }
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Metadata controls " + language, issues.ToArray()));

        Button[] Tools(string name, params string[] commands)
        {
            var buttons = Named<StackPanel>(root, name).Children.OfType<Button>().ToArray();
            if (!buttons.Select(b => BindingOperations.GetBinding(b, ButtonBase.CommandProperty)?.Path.Path).SequenceEqual(commands) ||
                buttons.Any(b => b.Command == null || b.Content is not MaterialIcon || b.ToolTip is not string ||
                    !b.IsVisible || b.FontWeight != FontWeights.Normal || b.ActualWidth < 25))
                issues.Add("Missing localized native metadata tools: " + name);
            return buttons;
        }
    }
}
