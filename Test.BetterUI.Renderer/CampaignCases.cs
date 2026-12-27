using System.Collections;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckCampaign(string theme, UserControl root, bool detailed, List<string> issues)
    {
        var nodes = CaptureSurface.Elements(root).ToArray();
        var list = nodes.OfType<ListBox>().Single(l => l is not ListView);
        var band = nodes.OfType<ToolBar>().Single();
        var info = nodes.Single(e => e.Name == "AppearanceCampaignReadout");
        var description = nodes.OfType<TextBlock>().Single(e => e.Name == "AppearanceCampaignHint");
        var counter = nodes.OfType<TextBlock>().Single(e => e.Name == "AppearanceCampaignCount");
        var split = nodes.OfType<GridSplitter>().Single();
        var left = nodes.OfType<Border>().Single(e => e.Name == "AppearanceCampaignStatuses");
        var right = nodes.OfType<Border>().Single(e => e.Name == "AppearanceCampaignSections");
        if (nodes.Any(n => n.Name is "AppearanceDocumentToolDivider" or "AppearanceVisualListSelectionPill") ||
            nodes.OfType<TextBlock>().Any(t => t.IsVisible && t.FontWeight >= FontWeights.SemiBold) ||
            counter.Text != list.Items.Count.ToString() || description.FontStyle != FontStyles.Normal ||
            description.Text != _language.Get("Appearance.Campaign.global") ||
            Math.Abs(info.TranslatePoint(new Point(info.ActualWidth, 0), root).X - root.ActualWidth) > 2 ||
            right.Background != null || right.BorderThickness != new Thickness() ||
            left.TranslatePoint(default, root).Y != right.TranslatePoint(default, root).Y)
            issues.Add("Unexpected campaign typography, count, explanation, toolbar or column alignment.");
        if (!detailed) return;

        void Save(string state) => CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(),
            Path.Combine(output, theme, $"CampaignAnimSet-{state}.png"));
        var initial = list.SelectedItem;
        var grid = (Grid)split.Parent;
        var width = grid.ColumnDefinitions[0].Width;
        var nativeWidth = root.Width;
        try
        {
            var rows = CaptureSurface.Elements(list).OfType<ListBoxItem>().ToArray();
            object Find(string name) => rows.First(row =>
                CaptureSurface.Elements(row).OfType<TextBlock>().Any(t => t.Text == name)).DataContext;
            var ordinary = Find("status_normal");
            var march = Find("status_stance_march");
            foreach (var state in new[] { initial, ordinary })
            {
                list.SetCurrentValue(Selector.SelectedItemProperty, state);
                CaptureSurface.Pump();
                var panels = CaptureSurface.Elements(root).OfType<Border>()
                    .Where(b => b.Name == "AppearanceCampaignSection" && b.IsVisible).ToArray();
                if (panels.Length != (state == initial ? 3 : 7))
                    issues.Add($"Unexpected campaign section count {panels.Length}");
                if (state == ordinary)
                {
                    if (description.Text != _language.Get("Appearance.Campaign.status_normal"))
                        issues.Add("Explanation did not follow the selected status.");
                    Save("Normal");
                }

                foreach (var section in panels)
                {
                    var contents = CaptureSurface.Elements(section).ToArray();
                    var table = contents.OfType<DataGrid>().Single();
                    var header = contents.Single(e => e.Name == "AppearanceCampaignHeader");
                    var actions = CaptureSurface.Elements(header).OfType<Button>().ToArray();
                    if (actions.Length != 2 || actions.Any(b => b.Command == null) ||
                        !ReferenceEquals(table.DataContext, state) || header.ActualHeight != 34 ||
                        header.TranslatePoint(default, root).Y >= table.TranslatePoint(default, root).Y ||
                        table.Columns.OfType<DataGridTemplateColumn>().Count(c =>
                            c.CellTemplate?.LoadContent() is ContentPresenter && c.CellEditingTemplate != null) != 3)
                        throw new InvalidOperationException("Invalid campaign header or path templates in " + table.Name);

                    // Exercise the original commands only with the renderer’s in-memory sample.
                    var items = (IList)table.ItemsSource;
                    var before = items.Cast<object>().ToArray();
                    actions[0].Command.Execute(actions[0].CommandParameter);
                    CaptureSurface.Pump();
                    if (items.Count != before.Length + 1)
                        throw new InvalidOperationException("Wrong add command in " + table.Name);
                    var added = items[items.Count - 1];
                    table.SelectedItem = added;
                    CaptureSurface.Pump();
                    if (!ReferenceEquals(actions[1].CommandParameter, added))
                        throw new InvalidOperationException($"Lost SelectedItem parameter in {table.Name}, selected={ReferenceEquals(table.SelectedItem, added)}, parameter={actions[1].CommandParameter}, binding={actions[1].GetBindingExpression(ButtonBase.CommandParameterProperty)?.Status}");
                    actions[1].Command.Execute(actions[1].CommandParameter);
                    CaptureSurface.Pump();
                    if (!before.SequenceEqual(items.Cast<object>()))
                        throw new InvalidOperationException("Wrong remove command in " + table.Name);
                }
                if (state == initial)
                {
                    var poses = panels.SelectMany(CaptureSurface.Elements).OfType<DataGrid>().Single(g => g.Name == "PosesGrid");
                    var display = CaptureSurface.Elements(poses).OfType<DockPanel>().First(e =>
                        e.Name == "CampaignFile" && e.ToolTip is string value && value.EndsWith(".anim"));
                    var path = (string)display.ToolTip;
                    if (!path.Contains('/') && !path.Contains('\\') ||
                        !CaptureSurface.Elements(display).OfType<TextBlock>().Any(t => t.Text == Path.GetFileNameWithoutExtension(path)))
                        issues.Add("Animation filename or tooltip did not preserve the original path.");
                    poses.CurrentCell = new DataGridCellInfo(poses.Items[0], poses.Columns[0]);
                    if (!poses.BeginEdit()) issues.Add("Campaign path editor could not be activated.");
                    CaptureSurface.Pump();
                    if (!CaptureSurface.Elements(poses).OfType<TextBox>().Any(t => t.Text == path))
                        issues.Add("Path editor lost the full animation path.");
                    poses.CancelEdit(DataGridEditingUnit.Cell);
                    poses.CancelEdit(DataGridEditingUnit.Row);
                    CaptureSurface.Pump();
                }
            }
            list.SetCurrentValue(Selector.SelectedItemProperty, march);
            grid.ColumnDefinitions[0].Width = new GridLength(308);
            root.Width = 840;
            CaptureSurface.Pump();
            if (Math.Abs(left.ActualWidth - 308) > 1 || band.HasOverflowItems ||
                info.TranslatePoint(default, root).Y < band.ActualHeight ||
                !description.Text.Contains(_language.Get("Appearance.Campaign.march")))
                issues.Add("Campaign splitter, narrow readout or stance description failed.");
            Save("Narrow");
            grid.ColumnDefinitions[0].Width = width;
            root.Width = nativeWidth;
            list.SetCurrentValue(Selector.SelectedItemProperty, initial);
            CaptureSurface.Pump();
            foreach (var language in new[] { "en", "fr" })
            {
                SetEnabled(false);
                if (band.Items.OfType<StackPanel>().Single().Orientation != Orientation.Vertical ||
                    CaptureSurface.Elements(root).Any(e => e.Name == "AppearanceCampaignHeader"))
                    issues.Add("The original toolbar or card layout was not restored.");
                _language.LoadLanguage(language);
                SetEnabled(true);
                if (!CaptureSurface.Elements(root).OfType<TextBlock>().Any(t =>
                    t.Name == "AppearanceCampaignHint" && t.Text == _language.Get("Appearance.Campaign.global")))
                    issues.Add($"Missing {language} campaign explanation.");
                Save(language);
            }
        }
        finally
        {
            root.Width = nativeWidth;
            grid.ColumnDefinitions[0].Width = width;
            list.SetCurrentValue(Selector.SelectedItemProperty, initial);
            SetEnabled(false);
            _language.LoadLanguage("cn");
            SetEnabled(true);
        }
    }
}
