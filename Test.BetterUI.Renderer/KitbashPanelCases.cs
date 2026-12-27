using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Editors.KitbasherEditor.Events;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;
using Material.Icons.WPF;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Events;
using Shared.Core.Settings;
using Shared.Core.ToolCreation;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void VerifyKitbashHandles(string theme, IEditorInterface editor)
    {
        var grid = (Grid)VisibleView("KitbasherView").Content;
        var game = CaptureSurface.Elements(grid).OfType<WpfGame>().Single();
        var viewportSize = game.RenderSize;
        var store = _services.GetRequiredService<ApplicationSettingsService>();
        var live = store.GetPluginSettings("better-ui", _settingsType);
        var flags = _settingsType.GetProperty("HiddenKitbashPanels")!;
        var initial = flags.GetValue(live);
        var issues = new List<string>();
        var parts = new Dictionary<string, string>
        {
            ["Tools"] = "Tools", ["Rail"] = "Rail", ["Sidebar"] = "SidebarCard",
            ["Axis"] = "Axis", ["Stats"] = "Stats", ["Player"] = "Player",
        };
        if (Panel("ViewportOptions")?.IsVisible == true)
            parts.Add("Options", "ViewportOptions");
        var animation = Named<ToggleButton>(grid, "AppearanceKitbashAnimationBar");
        var expanded = animation.IsChecked;
        try
        {
            animation.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            CaptureSurface.Pump();
            if (!Handle("Player").IsVisible || CaptureSurface.Elements(animation).OfType<MaterialIcon>().Any())
                issues.Add("The player header should only have its panel visibility arrow.");
            // Test the former arrow position, the title, and a blank section of the header.
            CheckPlayerToggle(animation.ActualWidth - 20, true);
            CheckPlayerToggle(animation.ActualWidth / 2, false);
            CheckPlayerToggle(animation.ActualWidth / 4, true);
            var inspector = Panel("SidebarCard")!.RenderSize;
            var player = Panel("Player")!.RenderSize;
            OffscreenInput.MoveTo(game);
            grid.UpdateLayout();
            foreach (var id in parts.Keys)
                CheckIdle(Handle(id));
            Save("idle");
            foreach (var (id, name) in parts)
            {
                var panel = Panel(name)!;
                var bounds = BoundsInMain(panel);
                var button = Handle(id);
                CheckHover(button);
                if (BoundsInMain(panel) != bounds || !bounds.Contains(BoundsInMain(button)))
                    issues.Add($"Hover moved the {id} panel or its chevron protrudes.");
                if (id is "Tools" or "Rail" or "Options")
                    CheckToolbarHandle((Border)panel, button, issues);
                if (id == "Tools") Save("hover");
                if (id == "Player") Save("player-hover");
                Click(button);
                if (panel.IsVisible || !button.IsVisible || game.RenderSize != viewportSize)
                    issues.Add($"Hiding {id} changed the scene size or lost its restore handle.");
            }
            OffscreenInput.MoveTo(game);
            grid.UpdateLayout();
            foreach (var id in parts.Keys)
                CheckIdle(Handle(id));
            Save("hidden");
            var camera = game.GetComponent<ArcBallCamera>();
            var end = camera.ViewMatrix.Right;
            var pixels = camera.GetViewportMetrics().RenderViewport;
            var originalAxis = new Point((pixels.Width - 55 - end.X * 35) * game.ActualWidth / pixels.Width,
                (55 - end.Y * 35) * game.ActualHeight / pixels.Height);
            if (!Intercepted(originalAxis) || Intercepted(new Point(game.ActualWidth / 2, game.ActualHeight / 2)))
                issues.Add("The old axis can still redirect the camera, or an ordinary scene press was blocked.");
            var hub = _services.GetRequiredService<IScopeRepository>().GetRequiredService<IEventHub>(editor);
            hub.Publish(new SceneNodeSelectedEvent([]));
            CaptureSurface.Pump();
            hub.Publish(new SceneNodeSelectedEvent([_fixtures.KitbashMesh(editor)]));
            CaptureSurface.Pump();
            var card = Panel("SidebarCard")!;
            if (card.IsVisible || _main.InputHitTest(card.TranslatePoint(new Point(70, 70), _main)) is not WpfGame)
                issues.Add("Selection reopened the hidden inspector or its surface still intercepts clicks.");
            var saved = new ApplicationSettingsService();
            saved.LoadFromJson(store.ToJson());
            if (Convert.ToInt32(flags.GetValue(saved.GetPluginSettings("better-ui", _settingsType))) !=
                (parts.ContainsKey("Options") ? 127 : 123))
                issues.Add("Hidden panel flags did not survive settings serialization.");
            foreach (var (id, name) in parts.Reverse())
            {
                CheckHover(Handle(id));
                Click(Handle(id));
                if (Panel(name)?.IsVisible != true)
                    issues.Add($"The {id} panel did not reappear.");
            }
            if (card.RenderSize != inspector || Panel("Player")!.RenderSize != player || animation.IsChecked != true ||
                game.RenderSize != viewportSize || !Equals(initial, flags.GetValue(live)))
                issues.Add("Restoring all panels lost a size, expansion state or original visibility flags.");

            animation.SetCurrentValue(ToggleButton.IsCheckedProperty, expanded);
            CaptureSurface.Pump();
            foreach (var id in parts.Keys)
                Click(Handle(id));
            SetEnabled(false);
            SetEnabled(true);
            foreach (var (id, name) in parts)
            {
                if (Panel(name)!.IsVisible || !Handle(id).IsVisible)
                    issues.Add($"The reattached view forgot the hidden {id} panel.");
                Click(Handle(id));
            }
            if (!parts.ContainsKey("Options") && Handle("Options").IsVisible)
                issues.Add("No viewport widget is installed but its handle is visible.");
        }
        catch (Exception error)
        {
            issues.Add(error.GetBaseException().Message);
        }
        finally
        {
            flags.SetValue(live, initial);
            SetEnabled(false);
            SetEnabled(true);
            Named<ToggleButton>(grid, "AppearanceKitbashAnimationBar").SetCurrentValue(ToggleButton.IsCheckedProperty, expanded);
            CaptureSurface.Pump();
        }
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Kitbash floating panel arrows and persistence", issues.ToArray()));

        FrameworkElement? Panel(string name) =>
            CaptureSurface.Elements(grid).SingleOrDefault(item => item.Name == "AppearanceKitbash" + name);
        Button Handle(string id) => (Button)Panel("Handle" + id)!;
        void CheckPlayerToggle(double x, bool expected)
        {
            OffscreenInput.Click(animation, x);
            CaptureSurface.Pump();
            if (!animation.IsVisible || animation.IsChecked != expected ||
                (Panel("Transport")?.IsVisible == true) != expected || !Handle("Player").IsVisible ||
                CaptureSurface.Elements(animation).OfType<MaterialIcon>().Any())
                issues.Add($"Click at {x} failed to toggle the player content independently of the panel.");
        }
        void Save(string name) => CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(),
            Path.Combine(output, "viewport", (theme == "dark" ? "" : theme + "-") + name + ".png"));
        void CheckIdle(Button button)
        {
            if (!button.IsVisible || button.IsMouseOver || button.Opacity < 0.5 ||
                button.Template.FindName("Chrome", button) is not Border { Background: SolidColorBrush { Color.A: 0 } })
                issues.Add($"The idle {button.Name} should be visible without a backing.");
        }
        void CheckHover(Button button)
        {
            OffscreenInput.MoveTo(button);
            grid.UpdateLayout();
            if (!button.IsMouseOver || button.Opacity != 1 ||
                button.Template.FindName("Chrome", button) is not Border { Background: SolidColorBrush hover } chrome ||
                chrome.CornerRadius != new CornerRadius(4) ||
                hover.Color != ((SolidColorBrush)button.FindResource("Appearance.Hover")).Color ||
                button.Content is not MaterialIcon { Foreground: SolidColorBrush { Color: var color } } ||
                color != ((SolidColorBrush)button.FindResource("Appearance.Text")).Color)
                issues.Add($"Expected the standard toolbar hover and foreground for {button.Name}.");
        }
        bool Intercepted(Point point)
        {
            OffscreenInput.MoveTo(game, point);
            var preview = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = Mouse.PreviewMouseDownEvent };
            game.RaiseEvent(preview);
            return preview.Handled;
        }
        void Click(Button button)
        {
            var center = button.TranslatePoint(new Point(button.ActualWidth / 2, button.ActualHeight / 2), _main);
            if (!button.IsVisible || _main.InputHitTest(center) is not UIElement hit ||
                hit != button && !hit.IsDescendantOf(button))
                throw new InvalidOperationException($"Cannot click {button.Name} at {center}.");
            OffscreenInput.Click(button);
            CaptureSurface.Pump();
        }
    }

    private void CheckToolbarHandle(Border panel, Button button, List<string> issues)
    {
        var target = BoundsInMain(button);
        foreach (var item in CaptureSurface.Elements(panel).Where(item =>
                     item.IsVisible && item is ButtonBase or ComboBox))
        {
            var overlap = Rect.Intersect(target, BoundsInMain(item));
            if (overlap.Width > 0.5 && overlap.Height > 0.5)
                issues.Add($"{button.Name} overlaps {item.GetType().Name} by {overlap.Size}.");
        }
    }
}
