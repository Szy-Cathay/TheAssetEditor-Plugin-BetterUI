using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Editors.Appearance.Theme;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Grid;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

// The same scene host is used inside tabs and in standalone preview windows.
// Loading a WpfGame alone doesn't imply 3D content (e.g. TWUI has no grid).
internal sealed class ViewportGridStyles(ThemeStyles theme)
{
    private static WeakReference<ViewportGridStyles>? _active;
    private readonly ConditionalWeakTable<WpfGame, LayoutEdits> _viewports = new();

    static ViewportGridStyles()
    {
        EventManager.RegisterClassHandler(typeof(WpfGame), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
        EventManager.RegisterClassHandler(typeof(WpfGame), FrameworkElement.UnloadedEvent, new RoutedEventHandler(OnUnloaded));
    }

    internal void Attach(Application app)
    {
        _active = new(this);
        // BetterUI can also be enabled with several editors already open.
        foreach (Window window in app.Windows)
            foreach (var game in EditorSurfaceStyles.Descendants(window).OfType<WpfGame>())
                if (game.IsLoaded)
                    Track(game);
    }

    internal void Restore()
    {
        if (_active?.TryGetTarget(out var owner) == true && ReferenceEquals(this, owner))
            _active = null;
        foreach (var (_, edits) in _viewports)
            edits.Restore();
        _viewports.Clear();
    }

    private static void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is WpfGame game && _active?.TryGetTarget(out var owner) == true)
            owner.Track(game);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (sender is WpfGame game && _active?.TryGetTarget(out var owner) == true &&
            owner._viewports.Remove(game, out var edits))
            edits.Restore();
    }

    private void Track(WpfGame game)
    {
        if (_viewports.TryGetValue(game, out _) ||
            game.GetComponent<RenderEngineComponent>() is not { } engine)
            return;

        // Editors and standalone previews can load their first skeleton long after the viewport.
        var lifetime = new LayoutEdits();
        _viewports.Add(game, lifetime);
        SkeletonRenderer.Attach(game, lifetime);

        if (game.GetComponent<GridComponent>() is not { Visible: true } original ||
            game.GetComponent<ArcBallCamera>() is not { } camera)
            return;
        var grid = new GroundGrid(game, camera, original, engine) { Enabled = false };
        lifetime.OnRestore(() =>
        {
            game.RemoveComponent(grid);
            grid.Dispose();
        });
        game.AddComponent(grid);
        if (Window.GetWindow(game) is { } window && window.GetType().FullName != "AssetEditor.Views.MainWindow")
        {
            var edits = new LayoutEdits();
            lifetime.OnRestore(edits.Restore);
            var pending = game.Dispatcher.InvokeAsync(() =>
            {
                if (!game.IsLoaded || Window.GetWindow(game) != window) return;
                try { Preview(game, edits); }
                catch (Exception error)
                {
                    edits.Restore();
                    Logging.Create<ViewportGridStyles>().Here().Warning(error, "Could not arrange standalone viewport");
                }
            }, DispatcherPriority.Loaded);
            edits.OnRestore(() => pending.Abort());
        }
    }

    private void Preview(WpfGame game, LayoutEdits edits)
    {
        // A detached editor retains its editor-specific tools. A bare preview
        // gets just the HUD on its own adorner, preserving its content binding.
        for (var ancestor = VisualTreeHelper.GetParent(game); ancestor != null; ancestor = VisualTreeHelper.GetParent(ancestor))
        {
            if (ancestor is not UserControl view) continue;
            if (Batch2EditorStyles.Matches(view))
            {
                theme.VisualEditors.TryApply(view);
                return;
            }
            if (view.GetType().FullName == AnimationEditorStyles.HostView)
            {
                var animation = new AnimationEditorStyles(theme);
                animation.Apply(view);
                edits.OnRestore(animation.Restore);
                return;
            }
            if (view.GetType().FullName == KitbashStyles.ViewName)
            {
                var kit = new KitbashStyles(theme, () => { });
                kit.Apply(view);
                edits.OnRestore(kit.Restore);
                return;
            }
        }
        if (AdornerLayer.GetAdornerLayer(game) is not { } layer) return;
        var hud = new PreviewHud(game);
        layer.Add(hud);
        edits.OnRestore(() => layer.Remove(hud));
        SceneOverlay.Round(game, edits);
        var handles = new KitbashPanelHandles(hud.Surface, theme, edits, "Preview", 0);
        KitbashHud.Attach(hud.Surface, game, edits, handles, 0);
    }

    private sealed class PreviewHud : Adorner
    {
        internal Grid Surface { get; } = new();
        internal PreviewHud(WpfGame game) : base(game) => AddVisualChild(Surface);
        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => Surface;
        protected override Size MeasureOverride(Size constraint)
        {
            Surface.Measure(AdornedElement.RenderSize);
            return AdornedElement.RenderSize;
        }
        protected override Size ArrangeOverride(Size finalSize)
        {
            Surface.Arrange(new Rect(finalSize));
            return finalSize;
        }
        protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) => null;
    }
}
