using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GameWorld.Core.WpfWindow;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckScenePanels(Window window, string name)
    {
        string[] groups = name switch
        {
            "SuperView-MetaTab" => ["Tools", "Sidebar", "Player"],
            "Skeleton-Main" or "Keyframe-PoseTab" or "Rider-WorkTab" or "Retarget-SettingsTab" => ["Sidebar", "Player"],
            "CscEditor" => ["Tools", "Rail", "Tree", "Details", "Timeline"],
            "BmdEditor" => ["Tools", "Rail", "Tree", "Details", "Status"],
            "VfxEditor" => ["Tools", "Effects", "Details", "Playback"],
            "Standalone" => [],
            _ => null!,
        };
        if (groups == null) return;
        var nodes = CaptureSurface.Elements(window).Where(x => x.IsVisible).ToArray();
        var game = nodes.OfType<WpfGame>().Single();
        var scene = Bounds(game);
        var panels = groups.Concat(["Stats", "Axis"]).Select(part =>
        {
            var target = part switch
            {
                "Tools" => "AppearanceSceneTools",
                "Rail" => "AppearanceSceneRail",
                "Tree" or "Effects" => "AppearanceVisualTreeCard",
                "Details" when name == "VfxEditor" => "AppearanceVfxInspector",
                "Details" => "AppearanceVisualDetailsCard",
                "Timeline" => "AppearanceCscTimeline",
                "Status" => "AppearanceBmdStatus",
                "Playback" => "AppearanceVfxPreviewDeck",
                "Sidebar" => "AppearanceEditorHostSidebarCard",
                "Player" => "AppearanceEditorHostPlayerCard",
                _ => "AppearanceKitbash" + part,
            };
            return (Part: part, Card: nodes.Single(x => x.Name == target),
                Handle: nodes.OfType<Button>().Single(b => b.Name == "AppearanceKitbashHandle" + part));
        }).ToArray();
        var issues = new List<string>();
        foreach (var (part, card, button) in panels)
        {
            var area = Bounds(card);
            var limit = scene;
            limit.Inflate(1, 1);
            if (!limit.Contains(area) || !area.Contains(Bounds(button)))
                issues.Add($"{part} or its arrow falls outside the scene or its card: {area}, {Bounds(button)}.");
            if (part == "Axis" && (Math.Abs(area.Right - scene.Right) > 1 || area.Bottom < scene.Top + scene.Height / 2) ||
                part == "Stats" && (Math.Abs(area.Left - scene.Left - 12) > 1 || area.Bottom < scene.Top + scene.Height / 2))
                issues.Add($"{part} is not in its lower corner.");
            Toggle(button);
            if (card.IsVisible || !button.IsVisible || Bounds(game) != scene)
                issues.Add($"Hiding {part} lost its handle or resized the D3D surface.");
        }
        var centre = new Point(scene.Left + scene.Width / 2, scene.Top + scene.Height / 2);
        if (window.InputHitTest(centre) is not WpfGame)
            issues.Add("Hidden surfaces intercept the centre of the viewport.");
        if (name is "CscEditor" or "VfxEditor" or "SuperView-MetaTab" or "Standalone")
            CaptureSurface.Save(window, nodes, Path.Combine(output, "hidden", name + ".png"));
        foreach (var (part, card, button) in panels.Reverse())
        {
            Toggle(button);
            if (!card.IsVisible || !button.IsVisible || Bounds(game) != scene)
                issues.Add($"Failed to restore {part} without resizing the scene.");
        }
        Console.WriteLine($"PANELS {name} {panels.Length} groups: {issues.Count} issues.");
        _runtimeChecks.Add(new NativeLayoutResult("dark", name + " floating panels", issues.ToArray()));

        Rect Bounds(FrameworkElement node) => new(node.TranslatePoint(default, window), node.RenderSize);
        void Toggle(Button button)
        {
            var point = button.TranslatePoint(new Point(button.ActualWidth / 2, button.ActualHeight / 2), window);
            if (window.InputHitTest(point) is not UIElement hit || hit != button && !hit.IsDescendantOf(button))
                issues.Add($"Unreachable arrow {button.Name} at {point}.");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            CaptureSurface.Pump();
        }
    }
}
