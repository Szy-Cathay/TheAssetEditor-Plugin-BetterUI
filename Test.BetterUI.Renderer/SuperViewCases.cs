using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Shared.Core.Common.BaseControl;
using Material.Icons.WPF;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckSuperScene(string theme, UserControl host, EditorHostBase model, string language, bool empty)
    {
        var issues = new List<string>();
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        var previous = tabs.SelectedIndex;
        tabs.SelectedIndex = 0;
        CaptureSurface.Pump();
        var scene = Named<ScrollViewer>(host, "AppearanceScenePage");
        var root = model.SceneObjects[0];
        var card = CaptureSurface.Elements(scene).OfType<Expander>().Single(e =>
            e.IsVisible && e.Content is Grid && ReferenceEquals(e.DataContext, root));
        var grid = (Grid)card.Content;
        var header = (ToggleButton)card.Template.FindName("HeaderSite", card);
        var arrow = Named<MaterialIcon>(header, "Arrow");
        var check = CaptureSurface.Elements(header).OfType<CheckBox>().Single();
        var texts = CaptureSurface.Elements(header).OfType<TextBlock>().Where(t => t.IsVisible).ToArray();
        string Text(string key) => _language.Get("Appearance.AnimationEditors.Super" + key);
        double Center(FrameworkElement element) => BoundsInMain(element).Top + element.ActualHeight / 2;
        var title = texts.Single(t => t.Text == Text("Model"));
        if (Math.Abs(Center(check) - Center(title)) > 1 || Math.Abs(Center(arrow) - Center(title)) > 1 ||
            texts.Any(t => t.FontWeight != FontWeights.Normal))
            issues.Add("Misaligned or emphasized scene header.");
        if (empty ? header.ActualHeight > 33 : !texts.Any(t => t.Text.Contains(root.Data.Skeleton!.SkeletonName)))
            issues.Add("The empty header kept a blank line or the loaded header lost its summary.");

        var switches = grid.Children.OfType<CheckBox>().ToArray();
        if (switches.Length != 2 || switches.Any(c => Math.Abs(BoundsInMain(c).Left - BoundsInMain(check).Left) > 1))
            issues.Add("Scene visibility switches are not aligned.");
        var fields = grid.Children.OfType<Control>().Where(c => Grid.GetColumn(c) == 3).Select(BoundsInMain).ToArray();
        if (fields.Length != 7 || fields.Any(r => r.Width < 80 || Math.Abs(r.Left - fields[0].Left) > 1 ||
                Math.Abs(r.Right - fields[0].Right) > 1 || Math.Abs(r.Height - fields[0].Height) > 1))
            issues.Add("Scene fields are uneven.");
        var actions = grid.Children.OfType<Button>().Concat(grid.Children.OfType<DockPanel>()
            .SelectMany(panel => panel.Children.OfType<Button>().Where(b => DockPanel.GetDock(b) != Dock.Right))).ToArray();
        if (actions.Length != 5 || actions.Any(b => Math.Abs(BoundsInMain(b).Left - BoundsInMain(actions[0]).Left) > 1))
            issues.Add("Browse actions are not aligned.");
        foreach (var (row, name) in new[] { (7, "AnimationMeta"), (8, "SharedMeta") })
        {
            var input = grid.Children.OfType<TextBox>().Single(t => Grid.GetRow(t) == row);
            if (!grid.Children.OfType<Label>().Any(l => Grid.GetRow(l) == row && Equals(l.Content, Text(name))) ||
                input.ToolTip?.ToString()?.Contains(Text(name + "Hint")) != true)
                issues.Add("Missing localized " + name + " label or hint.");
        }
        var state = empty ? "Empty" : "Loaded";
        var sidebar = BoundsInMain(Named<Border>(host, "AppearanceEditorHostSidebarCard"));
        sidebar.Height = Math.Min(sidebar.Height, BoundsInMain(card).Bottom - sidebar.Top + 12);
        if (empty) OffscreenInput.MoveTo(header);
        CaptureSurface.Pump();
        CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), sidebar,
            Path.Combine(output, theme, $"Super-{language}-Scene{state}.png"), magnification: 2);
        if (empty)
        {
            check.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            if (root.IsVisible || root.Data.ShowMesh.Value || root.Data.ShowSkeleton.Value || !card.IsExpanded)
                issues.Add("Master switch lost the AE visibility binding or collapsed the section.");
            check.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            header.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            if (root.IsExpanded || !root.IsVisible) issues.Add("Scene collapse lost the AE expansion binding.");
            header.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        }
        else
        {
            var bones = grid.Children.OfType<Expander>().Single();
            var show = switches.Single(c => Grid.GetRow(c) == 1);
            var y = Center(show);
            bones.IsExpanded = true;
            CaptureSurface.Pump();
            if (Math.Abs(Center(show) - y) > 1 || !((TreeView)bones.Content).IsVisible)
                issues.Add("Expanded bone tree displaced the visibility control.");
            bones.IsExpanded = false;
        }
        tabs.SelectedIndex = previous;
        CaptureSurface.Pump();
        _runtimeChecks.Add(new NativeLayoutResult(theme, $"SuperView scene {state} {language}", issues.ToArray()));
    }

    private void CheckSuperView(string theme, UserControl host, EditorHostBase model, string language = "cn")
    {
        var issues = new List<string>();
        CaptureSurface.Pump();
        var sidebar = Named<Border>(host, "AppearanceEditorHostSidebarCard");
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        tabs.SelectedIndex = 1;
        CaptureSurface.Pump();
        var footer = Named<Grid>(host, "AppearanceSuperSave");
        string Text(string key) => _language.Get("Appearance.AnimationEditors.Super" + key);
        static object Read(object item, string key) => item.GetType().GetProperty(key)!.GetValue(item)!;
        void Shot(string name) => CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), BoundsInMain(sidebar),
            Path.Combine(output, theme, $"Super-{language}-{name}.png"), magnification: 1);

        tabs.SelectedIndex = 0;
        CaptureSurface.Pump();
        var scene = Named<ScrollViewer>(host, "AppearanceScenePage");
        if (footer.IsVisible || !CaptureSurface.Elements(scene).OfType<TextBlock>().Any(t => t.Text == Text("Model")) ||
            !CaptureSurface.Elements(scene).OfType<Expander>().Any(t => t.Header is string value &&
                value.Contains('\\') && t.ToolTip?.ToString()?.Contains(value) == true))
            issues.Add("Scene caption, path hint or footer visibility.");
        CheckSuperScene(theme, host, model, language, empty: false);
        var tools = Named<Border>(host, "AppearanceSceneTools");
        if (CaptureSurface.Elements(tools).OfType<Button>().Count(b => b.Content is MaterialIcon && b.ToolTip != null) != 4 ||
            CaptureSurface.Elements(tools).OfType<ComboBox>().Single().ActualWidth < 80)
            issues.Add("Toolbar icons, hints or filter size.");
        tabs.SelectedIndex = 1;
        CaptureSurface.Pump();
        var metadata = CaptureSurface.Elements(host).OfType<TabControl>().Single(t =>
            BindingOperations.GetBinding(t, Selector.SelectedIndexProperty)?.Path.Path == "SelectedTabControllerIndex");
        var effects = Named<Expander>(host, "AppearanceSuperViewEffects");
        effects.SetCurrentValue(Expander.IsExpandedProperty, true);
        CaptureSurface.Pump();
        var height = _main.Height;
        try
        {
            foreach (var index in new[] { 1, 0 })
            {
                metadata.SetCurrentValue(Selector.SelectedIndexProperty, index);
                CaptureSurface.Pump();
                var owner = Read(model, index == 0 ? "PersistentMetaEditor" : "MetaEditor");
                var save = footer.Children.OfType<Button>().Single(b => b.IsVisible);
                var bar = Named<DockPanel>(host, "AppearanceSuperEntryBar");
                var buttons = CaptureSurface.Elements(bar).OfType<Button>().Where(b => b.IsVisible).ToArray();
                if (!ReferenceEquals(save.Command, Read(owner, "SaveActionCommand")) || save.FontWeight != FontWeights.Normal ||
                    buttons.Length != 6 || buttons.Any(b => b.Command == null || b.Content is not MaterialIcon ||
                        b.ToolTip == null || !ReferenceEquals(b.DataContext, owner)) ||
                    buttons.Select(b => Math.Round(BoundsInMain(b).Top)).Distinct().Count() != 1)
                    issues.Add($"Wrong action bar or save target at tab {index}.");
                var version = CaptureSurface.Elements(bar).OfType<TextBlock>().Single(t =>
                    BindingOperations.GetBinding(t, TextBlock.TextProperty)?.Path.Path == "MetaDataFileVersion");
                if (version.IsVisible != (Read(owner, "CurrentFile") != null) ||
                    version.IsVisible && version.Text != "v" + Read(owner, "MetaDataFileVersion"))
                    issues.Add($"Wrong file version display at tab {index}.");
                Shot(index == 0 ? "Persistent" : "Animation");
            }
            var entries = Named<ListView>(host, "AppearanceMetadataEntries");
            var attributes = Named<ListView>(host, "AppearanceMetadataAttributes");
            entries.SetCurrentValue(Selector.SelectedIndexProperty, 0);
            CaptureSurface.Pump();
            var listHeight = LayoutAudit.VisibleBounds(entries, _main).Height;
            var visible = CaptureSurface.Elements(host).OfType<TextBlock>().Where(e => e.IsVisible &&
                BoundsInMain(sidebar).Contains(BoundsInMain(e))).ToArray();
            if (!visible.Any(t => t.Text == Text("StartTime") && CaptureSurface.Elements(attributes).OfType<Label>().Any(l => l.Content == t && Equals(l.ToolTip, "Start Time"))))
                issues.Add("Missing localized start time or original field tooltip.");
            foreach (var t in visible.Where(t => t.FontWeight != FontWeights.Normal))
                issues.Add($"Unexpected emphasis: {t.Text}");
            effects.SetCurrentValue(Expander.IsExpandedProperty, false);
            CaptureSurface.Pump();
            var scroll = CaptureSurface.Elements(attributes).OfType<ScrollViewer>().First();
            scroll.ScrollToBottom();
            CaptureSurface.Pump();
            var box = CaptureSurface.Elements(attributes).OfType<CheckBox>().First(b =>
                b.IsVisible && b.IsEnabled && b.Parent is Grid { Name: "AppearanceSuperBoolean" });
            var data = box.DataContext;
            var initial = box.IsChecked == true;
            box.SetCurrentValue(ToggleButton.IsCheckedProperty, !initial);
            CaptureSurface.Pump();
            if ((string)Read(data, "ValueAsString") != (!initial).ToString() || Read(data, "IsValid") is not true)
                issues.Add("Boolean field did not reach AE validation.");
            box.SetCurrentValue(ToggleButton.IsCheckedProperty, initial);
            CaptureSurface.Pump();
            if ((string)Read(data, "ValueAsString") != initial.ToString())
                issues.Add("Boolean restoration failed.");
            var axes = CaptureSurface.Elements(attributes).OfType<TextBox>().Where(t =>
                t.IsVisible && t.Tag is "X" or "Y" or "Z" && !LayoutAudit.VisibleBounds(t, _main).IsEmpty).ToArray();
            if (axes.Length != 6 || axes.Any(t => t.ExtentWidth > t.ViewportWidth + 1) ||
                axes.Max(t => t.ActualWidth) - axes.Min(t => t.ActualWidth) > 1.1)
                issues.Add("Clipped or uneven axes: " + string.Join(", ", axes.Select(t => $"{t.Text} ({t.ActualWidth}, {t.ExtentWidth}/{t.ViewportWidth})")));
            Shot("Fields");
            _main.Height = 720;
            effects.SetCurrentValue(Expander.IsExpandedProperty, true);
            CaptureSurface.Pump();
            var compactHeight = LayoutAudit.VisibleBounds(entries, _main).Height;
            if (listHeight < 75 || compactHeight < 52 || LayoutAudit.VisibleBounds(footer, _main).Height < 28)
                issues.Add("Small panel lost the list or save button.");
            Shot("Compact");
            Console.WriteLine($"SUPERVIEW {theme}/{language} list={listHeight:0} compact={compactHeight:0} axes={axes.Length} " +
                string.Join(" ", issues));
        }
        finally
        {
            _main.Height = height;
            if (model is Shared.Core.ToolCreation.ISaveableEditor saveable) saveable.HasUnsavedChanges = false;
            CaptureSurface.Pump();
        }
        _runtimeChecks.Add(new NativeLayoutResult(theme, "SuperView controls " + language, issues.ToArray()));
    }
}
