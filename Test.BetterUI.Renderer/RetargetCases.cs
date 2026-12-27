using System.Collections;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Shared.Core.Common.BaseControl;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static void CheckRetargetRestored(UserControl host)
    {
        var game = CaptureSurface.Elements(host).OfType<WpfGame>().Single();
        if (!game.Components.OfType<BaseComponent>().Single(c => c.GetType().Name == "AnimationReTargetRenderingComponent").Visible ||
            game.Components.Any(c => c.GetType().Name == "RetargetMarkers") ||
            CaptureSurface.Elements(host).Any(e => e.Name == "AppearanceRetargetMarkers"))
            throw new InvalidOperationException("Retarget markers not restored.");
    }

    private void CheckRetarget(string theme, UserControl host, EditorHostBase model, string language = "cn")
    {
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        var panel = Named<Border>(host, "AppearanceEditorHostSidebarCard");
        var issues = new List<string>();
        string Text(string key) => _language.Get("Appearance.AnimationEditors.Retarget" + key);
        var prefix = "Retarget-" + language + "-";
        void Inspect(int index, string name)
        {
            tabs.SelectedIndex = index;
            CaptureSurface.Pump();
            var visible = CaptureSurface.Elements(host).Where(e => e.IsVisible).ToArray();
            if (visible.OfType<TextBlock>().Any(t => t.FontWeight != FontWeights.Normal && BoundsInMain(panel).Contains(BoundsInMain(t))))
                issues.Add("Unexpected emphasis in " + name);
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), BoundsInMain(panel),
                Path.Combine(output, theme, prefix + name + ".png"), magnification: 1);
        }

        Inspect(1, "Settings");
        var footer = Named<Border>(host, "AppearanceAnimationFooter");
        var commands = CaptureSurface.Elements(footer).OfType<Button>().ToArray();
        if (!commands.Select(b => b.Content).SequenceEqual(new[] { Text("Map"), Text("Apply"), Text("Save") }) ||
            commands.Any(b => b.ActualHeight != 30 || b.FontWeight != FontWeights.Normal || b.Command == null ||
                Math.Abs(b.ActualWidth - commands[0].ActualWidth) > 1))
            issues.Add("Footer labels, commands or dimensions changed.");
        var markers = Named<Canvas>(host, "AppearanceRetargetMarkers");
        var tags = markers.Children.OfType<Border>().ToArray();
        if (!tags.Select(b => CaptureSurface.Elements(b).OfType<TextBlock>().Single().Text)
                .SequenceEqual(new[] { Text("Source"), Text("Generated"), Text("Target") }) ||
            tags.Any(b => !b.IsVisible || BoundsInMain(panel).IntersectsWith(BoundsInMain(b))) ||
            markers.IsHitTestVisible)
            issues.Add("Model markers are missing, untranslated or occluded.");

        Inspect(0, "Scene");
        var scene = Named<ScrollViewer>(host, "AppearanceScenePage");
        var titles = CaptureSurface.Elements(scene).OfType<TextBlock>().Select(t => t.Text).ToArray();
        if (!new[] { Text("Source"), Text("Target"), Text("Generated") }.All(titles.Contains))
            issues.Add("Missing model titles.");
        // AE exposes MeshName as a basename and SkeletonName as a full pack path.
        var fields = CaptureSurface.Elements(scene).OfType<TextBox>().Where(t =>
            BindingOperations.GetBinding(t, TextBox.TextProperty)?.Path.Path == "Data.MeshName.Value" &&
            !string.IsNullOrWhiteSpace(t.Text)).ToArray();
        var paths = CaptureSurface.Elements(scene).OfType<Expander>().Where(t =>
            t.Header is string value && value.Contains('\\')).ToArray();
        if (fields.Length < 2 || fields.Any(t => t.ToolTip?.ToString()?.Contains(t.Text) != true) ||
            paths.Length < 2 || paths.Any(t => t.ToolTip?.ToString()?.Contains((string)t.Header) != true))
            issues.Add($"Missing scene readouts: {fields.Length} mesh names, {paths.Length} skeleton paths.");

        Inspect(2, "Before");
        var manager = model.GetType().GetProperty("BoneManager")!.GetValue(model)!;
        var bones = ((IEnumerable)manager.GetType().GetProperty("FlatBones")!.GetValue(manager)!).Cast<object>().ToArray();
        var count = Named<TextBlock>(host, "AppearanceRetargetCount");
        int Mapped() => bones.Count(b => b.GetType().GetProperty("HasMapping")!.GetValue(b) is true);
        var before = Mapped();
        if (bones.Length == 0 || count.Text != string.Format(Text("Count"), before, bones.Length))
            issues.Add("Wrong initial count " + count.Text);
        manager.GetType().GetMethod("ApplyDefaultMapping")!.Invoke(manager, null);
        CaptureSurface.Pump();
        var tree = CaptureSurface.Elements(Named<Border>(host, "AppearanceRetargetTree")).OfType<TreeView>().Single();
        var bone = CaptureSurface.Elements(tree).OfType<TreeViewItem>()
            .First(t => t.DataContext.GetType().GetProperty("BoneName")?.GetValue(t.DataContext) as string == "spine_1");
        bone.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
        ((FrameworkElement)bone.Template.FindName("AppearanceSkeletonBoneSelection", bone)).BringIntoView();
        CaptureSurface.Pump();
        var mapped = Mapped();
        if (mapped <= before || count.Text != string.Format(Text("Count"), mapped, bones.Length) ||
            !ReferenceEquals(manager.GetType().GetProperty("SelectedBone")!.GetValue(manager), bone.DataContext) ||
            Named<TextBlock>(host, "AppearanceRetargetName").Text != "spine_1")
            issues.Add("Mapping count or selected bone was not updated: " + count.Text);
        var selected = Named<Border>(host, "AppearanceRetargetSelectedBone");
        var checks = CaptureSurface.Elements(selected).OfType<CheckBox>().Where(c => c.IsVisible).ToArray();
        if (checks.Length != 6 || checks.Any(c => !BindingOperations.IsDataBound(c, ToggleButton.IsCheckedProperty)))
            issues.Add("Missing bone option or binding.");
        Inspect(2, "Mapped");
        var camera = CaptureSurface.Elements(host).OfType<WpfGame>().Single().GetComponent<ArcBallCamera>();
        var saved = camera.CaptureNavigationState();
        var height = _main.Height;
        try
        {
            var beforeZoom = tags.Select(BoundsInMain).ToArray();
            camera.Zoom = 11.5f;
            camera.Yaw = -0.37f;
            for (var frame = 0; frame < 4; frame++) CaptureSurface.Pump();
            var moved = tags.Select(BoundsInMain).ToArray();
            Console.WriteLine($"Marker positions {theme}/{language}: {string.Join(" ", beforeZoom)} => {string.Join(" ", moved)}");
            if (moved.Zip(beforeZoom).All(p => (p.First.Location - p.Second.Location).Length < 20) || moved.Any(r => r.IntersectsWith(BoundsInMain(panel))))
                issues.Add("Camera change did not reposition markers correctly.");
            if (language == "cn")
                CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(), Path.Combine(output, theme, prefix + "Zoom.png"));
            _main.Height = 720;
            Inspect(2, "Compact");
            var properties = Named<ScrollViewer>(host, "AppearanceRetargetProperties");
            if (tree.ActualHeight < 70 || properties.ViewportHeight < 55 || !footer.IsVisible)
                issues.Add("Compressed panel lost controls.");
        }
        finally
        {
            camera.TryApplyNavigationState(saved);
            _main.Height = height;
            CaptureSurface.Pump();
        }
        Console.WriteLine($"RETARGET {theme}/{language} mapped={before}->{mapped}/{bones.Length} {string.Join(", ", issues)}");
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Retarget controls " + language, issues.ToArray()));
    }
}
