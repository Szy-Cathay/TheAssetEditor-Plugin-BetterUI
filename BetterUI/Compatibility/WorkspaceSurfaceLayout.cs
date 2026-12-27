using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

// Track the editor surface for rounded clipping and splitter feedback only.
// The outer card and tab strip stay independent of the selected editor.
internal sealed class WorkspaceSurfaceLayout(TabControl tabs, Grid workspace, Panel holder, Batch2EditorStyles visualEditors)
{
    private const double Radius = 8;
    private readonly RectangleGeometry _mainClip = new(Rect.Empty, Radius, Radius);
    private readonly RectangleGeometry _sidebarClip = new(Rect.Empty, Radius, Radius);
    private readonly RectangleGeometry _gutterClip = new();
    internal Func<UserControl, Batch2EditorStyles.Workspace?>? DocumentWorkspace { get; init; }
    private SplitterEdge _rightEdge = null!;
    private SplitterEdge _bottomEdge = null!;
    private readonly Border _bounds = new()
    {
        Name = "AppearanceWorkspaceSurfaceBounds", CornerRadius = new CornerRadius(Radius),
        IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
    };

    public void Attach(LayoutEdits layout)
    {
        layout.Set(holder, UIElement.ClipProperty, new GeometryGroup
        {
            FillRule = FillRule.Nonzero,
            Children = { _mainClip, _sidebarClip, _gutterClip },
        });
        Grid.SetRow(_bounds, Grid.GetRow((FrameworkElement)VisualTreeHelper.GetParent(holder)));
        layout.Add(workspace, _bounds, workspace.Children.Count);
        _rightEdge = new SplitterEdge(workspace, _bounds, left: false, layout, followCard: true);
        _bottomEdge = new SplitterEdge(workspace, _bounds, left: false, layout, horizontal: true, followCard: true);
        tabs.LayoutUpdated += LayoutUpdated;
        layout.OnRestore(() => tabs.LayoutUpdated -= LayoutUpdated);
        Update();
    }

    private void LayoutUpdated(object? sender, EventArgs args) => Update();

    private void Update()
    {
        if (!holder.IsArrangeValid || !holder.IsDescendantOf(workspace))
            return;
        var pane = holder.Children.OfType<ContentPresenter>().FirstOrDefault(item =>
            item.IsVisible && ReferenceEquals(item.Content, tabs.SelectedItem));
        var origin = holder.TranslatePoint(default, workspace);
        var dpi = VisualTreeHelper.GetDpi(workspace);
        var surface = new Rect(0, 0, holder.ActualWidth, holder.ActualHeight);
        GridSplitter? right = null, bottom = null;
        double gutter = 0;
        var clipWidth = holder.ActualWidth;
        if (pane != null && VisualTreeHelper.GetChildrenCount(pane) > 0 &&
            VisualTreeHelper.GetChild(pane, 0) is UserControl view)
        {
            if ((visualEditors.GetWorkspace(view) ?? DocumentWorkspace?.Invoke(view)) is
                { Surface: { IsVisible: true, IsArrangeValid: true } } visual && visual.Surface.IsDescendantOf(holder))
            {
                var start = visual.Surface.TranslatePoint(default, holder);
                var x = Snap(start.X, dpi.DpiScaleX);
                var y = Snap(start.Y, dpi.DpiScaleY);
                var endX = Snap(start.X + visual.Surface.ActualWidth, dpi.DpiScaleX);
                var endY = Snap(start.Y + visual.Surface.ActualHeight, dpi.DpiScaleY);
                if (endX > x && endY > y)
                {
                    surface = new Rect(x, y, endX - x, endY - y);
                    right = visual.RightGutter;
                    bottom = visual.BottomGutter;
                }
            }
        }
        _rightEdge.Splitter = right;
        _bottomEdge.Splitter = bottom;
        // The bounds share the content row, whose top is the holder's top.
        _bounds.Margin = new Thickness(origin.X + surface.X, surface.Y, 0, 0);
        _bounds.Width = surface.Width;
        _bounds.Height = surface.Height;
        ClipHolder(clipWidth, gutter);

        static double Snap(double value, double scale) => Math.Round(value * scale) / scale;
    }

    private void ClipHolder(double mainWidth, double gutterWidth)
    {
        var total = holder.ActualWidth;
        var height = holder.ActualHeight;
        var sidebarX = Math.Min(total, mainWidth + gutterWidth);
        SetRect(_mainClip, new Rect(0, 0, Math.Min(total, mainWidth), height));
        SetRect(_sidebarClip, gutterWidth > 0 ? new Rect(sidebarX, 0, total - sidebarX, height) : Rect.Empty);
        SetRect(_gutterClip, gutterWidth > 0 && height > Radius * 2
            ? new Rect(mainWidth, Radius, gutterWidth, height - Radius * 2) : Rect.Empty);

        static void SetRect(RectangleGeometry geometry, Rect rectangle)
        {
            if (geometry.Rect != rectangle)
                geometry.Rect = rectangle;
        }
    }

    internal static double ScopeWidth(double workspaceWidth, double? rightEdge, double dpiScale)
    {
        if (rightEdge is not double edge || !double.IsFinite(edge))
            return workspaceWidth;
        return Math.Clamp(Math.Round(edge * dpiScale) / dpiScale, 0, workspaceWidth);
    }
}
