using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Shared.Core.Common.BaseControl;
using Material.Icons.WPF;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckSkeletonFixture(string theme, UserControl host, EditorHostBase model, string language = "cn")
    {
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        var panel = Named<Border>(host, "AppearanceEditorHostSidebarCard");
        var issues = new List<string>();
        string Text(string key) => _language.Get("Appearance.AnimationEditors." + key);

        void CapturePanel(string name)
        {
            var visible = CaptureSurface.Elements(host).Where(e => e.IsVisible).ToArray();
            if (visible.OfType<TextBlock>().Any(t => t.FontWeight != FontWeights.Normal && BoundsInMain(panel).Contains(BoundsInMain(t))))
                issues.Add("Unexpected emphasis in " + name);
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), BoundsInMain(panel),
                Path.Combine(output, theme, $"Skeleton-{language}-{name}.png"), magnification: 1);
        }

        if (tabs.SelectedIndex != 1 || !tabs.Items.Cast<TabItem>().Select(tab => tab.Header as string)
            .SequenceEqual(new[] { Text("Scene"), Text("BoneEdit"), Text("BoneSettings") }))
            issues.Add("Unexpected skeleton page labels or initial page.");
        var footer = Named<Border>(host, "AppearanceAnimationFooter");
        var history = CaptureSurface.Elements(footer).OfType<Button>().ToArray();
        if (footer.BorderThickness != default || history.Length != 3 ||
            history.Any(b => b.FontWeight != FontWeights.Normal || b.ActualHeight != 28) ||
            history.Count(b => b.Content is MaterialIcon) != 2)
            issues.Add("Unexpected footer button metrics, weight or divider.");
        var tree = Named<Border>(host, "AppearanceSkeletonTree");
        var buttons = CaptureSurface.Elements(tree).OfType<Button>().Where(b => b.Content is MaterialIcon).ToArray();
        if (buttons.Length != 5 || buttons.Select(AutomationProperties.GetName).Distinct().Count() != 5 ||
            buttons.Any(b => b.ActualHeight != buttons[0].ActualHeight || Math.Abs(b.ActualWidth - buttons[0].ActualWidth) > 1))
            issues.Add("Bone actions must have five distinct captions and equal dimensions.");
        var selected = Named<Expander>(host, "AppearanceSelectedBone");
        var tools = CaptureSurface.Elements(selected).OfType<RadioButton>().ToArray();
        if (tools.Length != 3 || tools.Any(t => t.Content is not MaterialIcon ||
                BindingOperations.GetBinding(t, ToggleButton.IsCheckedProperty)?.Mode != BindingMode.TwoWay))
            issues.Add("3D tools lost their icons or bindings.");
        CapturePanel("Edit");
        var previous = tree.ActualHeight;
        selected.IsExpanded = false;
        CaptureSurface.Pump();
        if (tree.ActualHeight < previous + 70)
            issues.Add("The tree did not fill the freed property area.");
        selected.IsExpanded = true;
        foreach (var index in new[] { 0, 2, 1 })
        {
            tabs.SelectedIndex = index;
            CaptureSurface.Pump();
            if (index == 0)
            {
                var assets = Named<Border>(host, "AppearanceSkeletonAssets");
                var paths = CaptureSurface.Elements(assets).OfType<Border>().Where(b => b.Child is ContentControl && b.ToolTip is string).ToArray();
                if (paths.Length != 2 || paths.All(b => !b.ToolTip.ToString()!.EndsWith("humanoid01.anim")) ||
                    paths.Any(p => ((ContentControl)p.Child).VerticalAlignment != VerticalAlignment.Center))
                    issues.Add("Missing source path or uncentered scene readout.");
            }
            if (index != 1)
                CapturePanel(index == 0 ? "Scene" : "Settings");
        }

        // Work only on the in-memory editor fixture. Never invoke Save or the clipboard.
        var hint = CaptureSurface.Elements(host).OfType<TextBlock>().Single(t => t.Name == "AppearanceBoneBakeHint");
        void ExpectHint(bool expected, string step)
        {
            CaptureSurface.Pump();
            if (hint.IsVisible != expected || model.SceneObjects[0].Data.Skeleton.HasBoneScale() != expected)
                issues.Add($"Unexpected scale or hint state after {step}.");
        }
        ExpectHint(false, "load");
        var scale = CaptureSurface.Elements(selected).OfType<TextBox>()
            .Single(t => BindingOperations.GetBinding(t, TextBox.TextProperty)?.Path.Path == "BoneScale");
        scale.SetCurrentValue(TextBox.TextProperty, "2");
        scale.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        ExpectHint(true, "scaling");
        CapturePanel("Scale");
        var child = CaptureSurface.Elements(tree).OfType<TreeViewItem>().Skip(1).First();
        child.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
        ExpectHint(true, "selecting another bone");
        SelectRootBone(host);
        var bake = CaptureSurface.Elements(selected).OfType<Button>().Single(b => Equals(b.Content, Text("BoneBake")));
        bake.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        ExpectHint(false, "baking");
        model.UndoCommand!.Execute(null);
        ExpectHint(true, "undo");
        model.RedoCommand!.Execute(null);
        ExpectHint(false, "redo");
        model.UndoCommand.Execute(null);
        model.UndoCommand.Execute(null);
        ExpectHint(false, "restoring the loaded skeleton");
        SelectRootBone(host);
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Skeleton actions and scale " + language, issues.ToArray()));
    }
}
