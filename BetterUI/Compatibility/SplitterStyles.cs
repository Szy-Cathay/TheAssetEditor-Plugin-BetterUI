using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

internal sealed class SplitterStyles(ThemeStyles styles)
{
    private readonly ILogger _logger = Logging.Create<SplitterStyles>();
    private readonly Dictionary<GridSplitter, LayoutEdits> _tracked = [];
    private bool _active;

    public Style CreateStyle()
    {
        var style = new Style(typeof(GridSplitter));
        style.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent, new RoutedEventHandler(Loaded)));
        style.Setters.Add(new EventSetter(FrameworkElement.UnloadedEvent, new RoutedEventHandler(Unloaded)));
        style.Seal();
        return style;
    }

    public void Attach(Application app)
    {
        _active = true;
        foreach (Window window in app.Windows)
            foreach (var splitter in EditorSurfaceStyles.Descendants(window).OfType<GridSplitter>())
                Track(splitter);
    }

    public void Restore()
    {
        _active = false;
        foreach (var layout in _tracked.Values.Reverse())
            layout.Restore();
        _tracked.Clear();
    }

    private void Loaded(object sender, RoutedEventArgs args) => Track((GridSplitter)sender);

    private void Unloaded(object sender, RoutedEventArgs args)
    {
        if (_tracked.Remove((GridSplitter)sender, out var layout))
            layout.Restore();
    }

    public void Track(GridSplitter splitter)
    {
        if (!_active || _tracked.ContainsKey(splitter) || VisualTreeHelper.GetParent(splitter) is not Grid grid ||
            Batch2EditorStyles.IsInEditor(splitter) || Batch3AEditorStyles.OwnsSplitter(splitter))
            return;
        var layout = new LayoutEdits();
        try
        {
            var column = grid.ColumnDefinitions.ElementAtOrDefault(Grid.GetColumn(splitter));
            var row = grid.RowDefinitions.ElementAtOrDefault(Grid.GetRow(splitter));
            var vertical = splitter.ResizeDirection switch
            {
                GridResizeDirection.Columns => true,
                GridResizeDirection.Rows => false,
                _ => IsThin(column?.Width) || double.IsFinite(splitter.Width) ||
                    !IsThin(row?.Height) && splitter.ActualHeight >= splitter.ActualWidth,
            };
            var workspaceGutter = vertical && Grid.GetColumn(splitter) == 1 &&
                (grid.Parent is UserControl workspaceView && workspaceView.GetType().FullName is (KitbashStyles.ViewName or AnimationEditorStyles.HostView) ||
                 grid.Children.OfType<TabControl>().Any(tabs => tabs.Name == "EditorsTabControl"));
            layout.Set(splitter, Control.TemplateProperty, styles.WorkspaceTemplate(workspaceGutter ? "GutterSplitter" : "PaneSplitter"));
            layout.Set(splitter, Control.BackgroundProperty, Brushes.Transparent);
            layout.Set(splitter, Panel.ZIndexProperty, 2);
            layout.Set(splitter, GridSplitter.ResizeDirectionProperty, vertical ? GridResizeDirection.Columns : GridResizeDirection.Rows);
            layout.Set(splitter, FrameworkElement.CursorProperty, vertical ? Cursors.SizeWE : Cursors.SizeNS);
            var kitbashRow = !vertical && grid.Parent is UserControl host && host.GetType().FullName == KitbashStyles.ViewName;
            layout.Set(splitter, FrameworkElement.MarginProperty,
                workspaceGutter && grid.Parent is UserControl animation && animation.GetType().FullName == AnimationEditorStyles.HostView
                    ? new Thickness(0, SceneOverlay.Inset, 0, SceneOverlay.Axis) :
                workspaceGutter ? new Thickness(0) :
                vertical ? new Thickness(-3, 0, -3, 0) : new Thickness(0, -3, kitbashRow ? KitbashViewportLayout.Inset : 0, -3));
            if (vertical)
            {
                layout.Set(splitter, FrameworkElement.WidthProperty, 7d);
                layout.Set(splitter, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                if (column != null)
                    layout.Set(column, ColumnDefinition.WidthProperty, new GridLength(workspaceGutter ? 7 : 1));
            }
            else
            {
                layout.Set(splitter, FrameworkElement.HeightProperty, 7d);
                layout.Set(splitter, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                if (row != null)
                    layout.Set(row, RowDefinition.HeightProperty, new GridLength(1));
                if (kitbashRow)
                    layout.Set(splitter, GridSplitter.ResizeBehaviorProperty, GridResizeBehavior.PreviousAndNext);
            }
            if (workspaceGutter)
            {
                foreach (var browser in grid.Children.OfType<Control>().Where(control => control.GetType().Name == "FileTreeView"))
                    layout.Set(browser, Control.BorderThicknessProperty, new Thickness(0));
            }
            else
                TrimFacingBorders(layout, grid, splitter, vertical);
            _tracked.Add(splitter, layout);
        }
        catch (Exception error)
        {
            layout.Restore();
            _logger.Here().Error(error, "Could not update the panel splitter");
        }
    }

    private static void TrimFacingBorders(LayoutEdits edits, Grid grid, GridSplitter splitter, bool vertical)
    {
        var index = vertical ? Grid.GetColumn(splitter) : Grid.GetRow(splitter);
        var cross = vertical ? Grid.GetRow(splitter) : Grid.GetColumn(splitter);
        var crossEnd = cross + (vertical ? Grid.GetRowSpan(splitter) : Grid.GetColumnSpan(splitter));
        foreach (var sibling in grid.Children.OfType<FrameworkElement>().Where(child => child != splitter && child is not GridSplitter))
        {
            var start = vertical ? Grid.GetColumn(sibling) : Grid.GetRow(sibling);
            var end = start + (vertical ? Grid.GetColumnSpan(sibling) : Grid.GetRowSpan(sibling));
            var crossStart = vertical ? Grid.GetRow(sibling) : Grid.GetColumn(sibling);
            var otherEnd = crossStart + (vertical ? Grid.GetRowSpan(sibling) : Grid.GetColumnSpan(sibling));
            if (crossStart >= crossEnd || otherEnd <= cross)
                continue;
            var before = end == index;
            var after = start == index + 1;
            if ((!before && !after) || sibling is TabControl || sibling.Name == "AppearanceKitbashSidebarCard")
                continue;
            var property = sibling is Border ? Border.BorderThicknessProperty : Control.BorderThicknessProperty;
            if (sibling is not (Control or Border) || sibling.GetValue(property) is not Thickness t)
                continue;
            var trimmed = vertical
                ? new Thickness(after ? 0 : t.Left, t.Top, before ? 0 : t.Right, t.Bottom)
                : new Thickness(t.Left, after ? 0 : t.Top, t.Right, before ? 0 : t.Bottom);
            if (trimmed != t)
                edits.Set(sibling, property, trimmed);
        }
    }

    private static bool IsThin(GridLength? length) => length is { IsAbsolute: true, Value: > 0 and <= 10 };
}
