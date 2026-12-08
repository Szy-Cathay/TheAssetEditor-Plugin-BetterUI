using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

internal sealed class WorkspaceAccentRule(TabControl tabs, Grid workspace, Panel holder, Border rule, SplitterEdge rightEdge,
    Batch2EditorStyles visualEditors)
{
    private const double Radius = 8;
    private readonly RectangleGeometry _mainClip = new(Rect.Empty, Radius, Radius);
    private readonly RectangleGeometry _sidebarClip = new(Rect.Empty, Radius, Radius);
    private readonly RectangleGeometry _gutterClip = new();
    private readonly RectangleGeometry _tabJoinClip = new();
    private ContentPresenter? _pane;
    private GridSplitter? _splitter;
    internal Func<UserControl, Batch2EditorStyles.Workspace?>? DocumentWorkspace { get; init; }
    private SplitterEdge _bottomEdge = null!;
    private readonly Border _tabConnector = new()
    {
        Name = "AppearanceWorkspaceTabConnector", Height = 1, IsHitTestVisible = false, SnapsToDevicePixels = true,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed,
    };

    public void Attach(LayoutEdits layout)
    {
        layout.Set(holder, UIElement.ClipProperty, new GeometryGroup
        {
            FillRule = FillRule.Nonzero,
            Children = { _mainClip, _sidebarClip, _gutterClip, _tabJoinClip },
        });
        _bottomEdge = new SplitterEdge(workspace, rule, left: false, layout, horizontal: true, followCard: true);
        Grid.SetRow(_tabConnector, Grid.GetRow(rule));
        _tabConnector.SetResourceReference(Border.BackgroundProperty, "Appearance.Focus");
        layout.Add(workspace, _tabConnector, workspace.Children.Count);
        tabs.LayoutUpdated += LayoutUpdated;
        layout.OnRestore(() => tabs.LayoutUpdated -= LayoutUpdated);
        Update();
    }

    private void LayoutUpdated(object? sender, EventArgs args) => Update();

    private void Update()
    {
        var pane = holder.Children.OfType<ContentPresenter>().FirstOrDefault(item =>
            item.IsVisible && ReferenceEquals(item.Content, tabs.SelectedItem));
        if (!ReferenceEquals(_pane, pane))
        {
            _pane = pane;
            _splitter = null;
        }
        if (pane is { } active && VisualTreeHelper.GetChildrenCount(active) > 0 &&
            VisualTreeHelper.GetChild(active, 0) is UserControl view &&
            (visualEditors.GetWorkspace(view) ?? DocumentWorkspace?.Invoke(view)) is
                { Surface: { IsVisible: true, IsArrangeValid: true } } visual)
        {
            UpdateVisualWorkspace(visual);
            return;
        }
        _bottomEdge.Splitter = null;
        _tabConnector.Visibility = Visibility.Collapsed;
        rule.Height = double.NaN;
        rule.Margin = new Thickness(0);
        rule.VerticalAlignment = VerticalAlignment.Stretch;
        if (_splitter == null && pane is { } current && VisualTreeHelper.GetChildrenCount(current) != 0)
        {
            var root = VisualTreeHelper.GetChild(current, 0);
            if (root is UserControl legacy && legacy.GetType().FullName is (KitbashStyles.ViewName or AnimationEditorStyles.HostView) &&
                legacy.Content is Grid { ColumnDefinitions.Count: 3 } grid)
                _splitter = AnimationEditorStyles.Gutter(grid);
        }

        var split = _splitter is { IsVisible: true, IsArrangeValid: true } splitter && splitter.IsDescendantOf(workspace)
            ? splitter : null;
        rightEdge.Splitter = split;
        double? edge = split?.TranslatePoint(new Point(), workspace).X;
        var width = ScopeWidth(workspace.ActualWidth, edge, VisualTreeHelper.GetDpi(workspace).DpiScaleX);
        if (rule.Width != width)
            rule.Width = width;

        var flushLeft = false;
        if (tabs.ItemContainerGenerator.ContainerFromItem(tabs.SelectedItem) is not TabItem tab ||
            tab.Template?.FindName("WorkspaceTabFace", tab) is not Border face || !face.IsDescendantOf(workspace))
        {
            ClipHolder(width, split?.ActualWidth ?? 0, flushLeft);
            return;
        }
        var origin = face.TranslatePoint(new Point(), workspace);
        flushLeft = origin.X <= 1;
        ClipHolder(width, split?.ActualWidth ?? 0, flushLeft);
        var radius = new CornerRadius(flushLeft ? 0 : Radius, Radius, Radius, Radius);
        if (rule.CornerRadius != radius)
            rule.CornerRadius = radius;

        // Keep the frame above the document but open its top stroke between the active tab's two sides.
        var gap = new Rect(Math.Max(origin.X + 1, 0), 0, Math.Max(face.ActualWidth - 2, 0), 1);
        var frame = new Rect(0, 0, width, rule.ActualHeight);
        if (rule.Clip is not GeometryGroup existing || existing.Children[0].Bounds != frame ||
            existing.Children[1].Bounds != gap)
        {
            rule.Clip = new GeometryGroup
            {
                FillRule = FillRule.EvenOdd,
                Children = { new RectangleGeometry(frame), new RectangleGeometry(gap) },
            };
        }
    }

    private void UpdateVisualWorkspace(Batch2EditorStyles.Workspace visual)
    {
        var origin = holder.TranslatePoint(new Point(), workspace);
        var start = visual.Surface.TranslatePoint(new Point(), workspace);
        var dpi = VisualTreeHelper.GetDpi(workspace);
        var left = Snap(start.X, dpi.DpiScaleX);
        var top = Snap(start.Y, dpi.DpiScaleY);
        var right = Snap(start.X + visual.Surface.ActualWidth, dpi.DpiScaleX);
        var bottom = Snap(start.Y + visual.Surface.ActualHeight, dpi.DpiScaleY);
        // On first layout the surface may have been measured with a zero-sized tab presenter.
        if (right <= left || bottom <= top)
            return;

        var width = right - left;
        var height = bottom - top;
        var margin = new Thickness(left - origin.X, top - origin.Y, 0, 0);
        rule.Margin = margin;
        rule.VerticalAlignment = VerticalAlignment.Top;
        rule.Width = width;
        rule.Height = height;
        rightEdge.Splitter = visual.RightGutter;
        _bottomEdge.Splitter = visual.BottomGutter;
        ClipHolder(holder.ActualWidth, 0, flushLeft: left - origin.X < 1);

        var tabBounds = ActiveTabBounds();
        var cutout = Rect.Empty;
        var joinLeft = left - origin.X < 1 && tabBounds.Left <= left + Radius;
        var joinRight = false;
        if (!tabBounds.IsEmpty)
        {
            var startGap = Math.Max(left, tabBounds.Left + 1);
            var endGap = Math.Min(right, tabBounds.Right - 1);
            if (endGap > startGap)
                cutout = new Rect(startGap - left, 0, endGap - startGap, 1);
            joinLeft |= tabBounds.Left < left + Radius && tabBounds.Right >= left;
            joinRight = tabBounds.Right > right - Radius && tabBounds.Left <= right;
            if (tabBounds.Right < left)
            {
                JoinTab(tabBounds.Right - 1, left + 1, margin.Top, origin.X);
                joinLeft = true;
            }
            else if (tabBounds.Left > right)
            {
                JoinTab(right - 1, tabBounds.Left + 1, margin.Top, origin.X);
                joinRight = true;
            }
            else
                _tabConnector.Visibility = Visibility.Collapsed;
        }
        else
            _tabConnector.Visibility = Visibility.Collapsed;
        rule.CornerRadius = new CornerRadius(joinLeft ? 0 : Radius, joinRight ? 0 : Radius, Radius, Radius);
        var bounds = new Rect(0, 0, width, height);
        if (rule.Clip is not GeometryGroup existing || existing.Children[0].Bounds != bounds ||
            existing.Children[1].Bounds != cutout)
            rule.Clip = new GeometryGroup
            {
                FillRule = FillRule.EvenOdd,
                Children = { new RectangleGeometry(bounds), new RectangleGeometry(cutout) },
            };

        static double Snap(double value, double scale) => Math.Round(value * scale) / scale;
    }

    private Rect ActiveTabBounds() =>
        tabs.ItemContainerGenerator.ContainerFromItem(tabs.SelectedItem) is TabItem tab &&
        tab.Template?.FindName("WorkspaceTabFace", tab) is Border face && face.IsDescendantOf(workspace)
            ? new Rect(face.TranslatePoint(new Point(), workspace), face.RenderSize)
            : Rect.Empty;

    private void JoinTab(double start, double end, double top, double originX)
    {
        _tabConnector.Margin = new Thickness(start - originX, top, 0, 0);
        _tabConnector.Width = end - start;
        _tabConnector.Visibility = Visibility.Visible;
    }

    private void ClipHolder(double mainWidth, double gutterWidth, bool flushLeft)
    {
        var total = holder.ActualWidth;
        var height = holder.ActualHeight;
        var sidebarX = Math.Min(total, mainWidth + gutterWidth);
        SetRect(_mainClip, new Rect(0, 0, Math.Min(total, mainWidth), height));
        SetRect(_sidebarClip, gutterWidth > 0 ? new Rect(sidebarX, 0, total - sidebarX, height) : Rect.Empty);
        SetRect(_gutterClip, gutterWidth > 0 && height > Radius * 2
            ? new Rect(mainWidth, Radius, gutterWidth, height - Radius * 2) : Rect.Empty);
        SetRect(_tabJoinClip, flushLeft && height >= Radius && mainWidth >= Radius
            ? new Rect(0, 0, Radius, Radius) : Rect.Empty);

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
