using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editors.Appearance.Settings;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Navigation;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;
using Microsoft.Xna.Framework;
using Color = System.Windows.Media.Color;
using Matrix = Microsoft.Xna.Framework.Matrix;
using Point = System.Windows.Point;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashHud : BaseComponent
{
    internal const int AxisSize = 110;
    private readonly Func<string> _stats;
    private readonly TextBlock _readout;
    private readonly AxisView _axis;
    private double _elapsed;
    private double _nextStats;
    private int _frames;
    private int _fps;
    private string? _previousStats;

    private KitbashHud(Func<string> stats, TextBlock readout, AxisView axis)
    {
        _stats = stats;
        _readout = readout;
        _axis = axis;
        DrawOrder = (int)ComponentDrawOrderEnum.ModelOverlay;
        Enabled = false; // Only Draw is needed.
    }

    public static void Attach(Grid grid, Grid viewport, LayoutEdits edits, KitbashPanelHandles handles)
    {
        var game = viewport.Children.OfType<ContentControl>().Select(c => c.Content).OfType<WpfGame>().Single();
        Attach(grid, game, edits, handles, 5);
    }

    public static void Attach(Grid grid, WpfGame game, LayoutEdits edits, KitbashPanelHandles handles, int row,
        Func<string, string>? formatStats = null)
    {
        var info = game.GetComponent<SceneInformationComponent>();
        var fps = game.GetComponent<FpsComponent>();
        var gizmo = game.GetComponent<ViewportGizmo>();
        var camera = game.GetComponent<ArcBallCamera>();
        // Reuse AE's cached totals and selection rules for meshes, faces and vertices.
        var method = typeof(SceneInformationComponent).GetMethod("BuildStatsText",
            BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes);
        if (info == null || fps == null || gizmo == null || camera == null || method == null)
            throw new InvalidOperationException("The host's viewport components have changed.");
        var stats = method.CreateDelegate<Func<string>>(info);
        var readout = new TextBlock
        {
            Name = "AppearanceKitbashStats", Margin = new Thickness(12, 0, AxisSize, 10),
            VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left,
            Foreground = Brushes.WhiteSmoke, FontSize = 14, LineHeight = 19, TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 3 },
        };
        Grid.SetRow(readout, row);
        Grid.SetColumnSpan(readout, Math.Max(1, grid.ColumnDefinitions.Count));
        Panel.SetZIndex(readout, 4);
        edits.Add(grid, readout, grid.Children.Count);
        var axis = new AxisView(camera, gizmo)
        {
            Name = "AppearanceKitbashAxis", Width = AxisSize, Height = AxisSize,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
        };
        Grid.SetColumnSpan(axis, Math.Max(1, grid.ColumnDefinitions.Count));
        Grid.SetRow(axis, row);
        Panel.SetZIndex(axis, 4);
        edits.Add(grid, axis, grid.Children.Count);
        handles.Add(KitbashPanel.Stats, readout);
        handles.Add(KitbashPanel.Axis, axis);
        var hud = new KitbashHud(formatStats == null ? stats : () => formatStats(stats()), readout, axis);
        foreach (var original in new BaseComponent[] { info, fps, gizmo })
        {
            var visible = original.Visible;
            original.Visible = false;
            edits.OnRestore(() => original.Visible = visible);
        }
        // Hiding the outliner exposes AE's original axis targets. Its navigation
        // provider still claims left presses on them even when drawing is off.
        void IgnoreOriginalAxis(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || !gizmo.Isinitialized || game.IsMouseCaptured)
                return;
            var position = e.GetPosition(game);
            if (gizmo.HitTestAxis(new Vector2((float)position.X, (float)position.Y)) != NavigationAxis.None)
                e.Handled = true;
        }
        game.PreviewMouseDown += IgnoreOriginalAxis;
        edits.OnRestore(() => game.PreviewMouseDown -= IgnoreOriginalAxis);
        game.AddComponent(hud);
        edits.OnRestore(() => game.RemoveComponent(hud));
    }

    public override void Draw(GameTime gameTime)
    {
        if (_axis.IsVisible)
            _axis.Refresh();
        _frames++;
        var seconds = gameTime.ElapsedGameTime.TotalSeconds;
        _elapsed += seconds;
        _nextStats -= seconds;
        if (_elapsed >= 1)
        {
            _fps = (int)Math.Round(_frames / _elapsed);
            _frames = 0;
            _elapsed = 0;
            _nextStats = 0;
        }
        if (_nextStats > 0 || !_readout.IsVisible)
            return;
        _nextStats = .1;
        var text = $"FPS: {_fps}\n{_stats()}";
        if (_previousStats != text)
            _readout.Text = _previousStats = text;
    }

    private sealed class AxisView(ArcBallCamera camera, ViewportGizmo gizmo) : FrameworkElement
    {
        private const int Center = AxisSize / 2;
        private const int Length = 35;
        private static readonly Color[] Colors = [Color.FromRgb(226, 75, 75), Color.FromRgb(89, 211, 95), Color.FromRgb(91, 144, 246)];
        private readonly Geometry[] _labels = "XYZ".Select(letter =>
        {
            var glyph = new FormattedText(letter.ToString(), CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.White, 1);
            var shape = glyph.BuildGeometry(new Point(-glyph.Width / 2, -glyph.Height / 2));
            shape.Freeze();
            return shape;
        }).ToArray();
        private Matrix _view;
        private ProjectionType _projection;
        private NavigationAxis _hover;

        internal void Refresh()
        {
            if (_view == camera.ViewMatrix && _projection == camera.CurrentProjectionType)
                return;
            _view = camera.ViewMatrix;
            _projection = camera.CurrentProjectionType;
            InvalidateVisual();
        }

        // AE hit-tests its 110-pixel square at the top right. Map only the local
        // pointer into that coordinate system, preserving AE's depth tie-breaks.
        private Vector2 ToNative(Point point)
        {
            var metrics = camera.GetViewportMetrics();
            var viewport = metrics.RenderViewport;
            return new Vector2((float)(viewport.Width - AxisSize + point.X), (float)point.Y) *
                metrics.LogicalSize / new Vector2(viewport.Width, viewport.Height);
        }

        private NavigationAxis Hit(Point point) =>
            gizmo.Isinitialized ? gizmo.HitTestAxis(ToNative(point)) : NavigationAxis.None;

        protected override HitTestResult? HitTestCore(PointHitTestParameters hit) =>
            Hit(hit.HitPoint) == NavigationAxis.None ? null : new PointHitTestResult(this, hit.HitPoint);

        protected override void OnMouseMove(MouseEventArgs e) => Hover(Hit(e.GetPosition(this)));
        protected override void OnMouseLeave(MouseEventArgs e) => Hover(NavigationAxis.None);

        private void Hover(NavigationAxis axis)
        {
            if (_hover == axis)
                return;
            _hover = axis;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = CaptureMouse();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!IsMouseCaptured)
                return;
            var point = e.GetPosition(this);
            ReleaseMouseCapture();
            e.Handled = Activate(point);
        }

        internal bool Activate(Point point) => gizmo.Isinitialized && gizmo.HandleClick(ToNative(point));

        protected override void OnRender(DrawingContext dc)
        {
            var center = new Point(Center, Center);
            var points = new (Point Position, float Depth, int Index)[6];
            for (var i = 0; i < 6; i++)
            {
                var basis = (i / 2) switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };
                var v = Vector3.TransformNormal(i % 2 == 0 ? basis : -basis, _view);
                points[i] = (new Point(Center - Length * v.X, Center - Length * v.Y), v.Z, i);
            }
            Array.Sort(points, (a, b) => a.Depth.CompareTo(b.Depth));
            foreach (var (point, _, i) in points)
                dc.DrawLine(new Pen(_hover != NavigationAxis.None && ((int)_hover - 1) / 2 == i / 2 ?
                    Brushes.Gold : new SolidColorBrush(Colors[i / 2]), 2), center, point);
            var outline = new Pen(new SolidColorBrush(Color.FromRgb(42, 42, 42)), 1);
            var stroke = new Pen(outline.Brush, 2) { LineJoin = PenLineJoin.Round };
            foreach (var (point, depth, i) in points)
            {
                var color = Colors[i / 2];
                if (i % 2 != 0)
                    color = Color.FromRgb((byte)(127 + color.R / 2), (byte)(127 + color.G / 2), (byte)(127 + color.B / 2));
                var fill = (int)_hover == i + 1 ? Brushes.Gold : new SolidColorBrush(color) { Opacity = depth > 0 ? .68 : 1 };
                dc.DrawEllipse(fill, outline, point, 8, 8);
                if (i % 2 == 0)
                {
                    dc.PushTransform(new TranslateTransform(point.X, point.Y));
                    dc.DrawGeometry(null, stroke, _labels[i / 2]);
                    dc.DrawGeometry(Brushes.White, null, _labels[i / 2]);
                    dc.Pop();
                }
            }
            dc.DrawEllipse(Brushes.DimGray, outline, center, 6, 6);
            if (_projection == ProjectionType.Perspective)
                dc.DrawEllipse(Brushes.White, null, center, 2, 2);
            else
                dc.DrawRectangle(null, new Pen(Brushes.White, 1), new Rect(Center - 3, Center - 3, 6, 6));
        }
    }
}
