using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Editors.Appearance.Compatibility;

internal sealed class PackLabelStyles(ThemeStyles styles)
{
    private readonly Dictionary<PackFileBrowserView, BrowserLabels> _browsers = [];
    private bool _active;

    public Style CreateStyle()
    {
        var style = new Style(typeof(PackFileBrowserView));
        style.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent, new RoutedEventHandler(Loaded)));
        style.Setters.Add(new EventSetter(FrameworkElement.UnloadedEvent, new RoutedEventHandler(Unloaded)));
        style.Seal();
        return style;
    }

    public void Attach()
    {
        _active = true;
        foreach (Window window in Application.Current.Windows)
            foreach (var browser in EditorSurfaceStyles.Descendants(window).OfType<PackFileBrowserView>())
                Track(browser);
    }

    public void Restore()
    {
        _active = false;
        foreach (var labels in _browsers.Values)
            labels.Restore();
        _browsers.Clear();
    }

    private void Loaded(object sender, RoutedEventArgs args) => Track((PackFileBrowserView)sender);

    private void Unloaded(object sender, RoutedEventArgs args)
    {
        if (_browsers.Remove((PackFileBrowserView)sender, out var labels))
            labels.Restore();
    }

    private void Track(PackFileBrowserView browser)
    {
        // The main explorer binds its own row template. Dialogs still use the native labels.
        if (browser.Parent?.GetType().FullName == "AssetEditor.Views.FileTreeView")
            return;
        if (_active && !_browsers.ContainsKey(browser))
        {
            var labels = new BrowserLabels(browser, styles);
            _browsers.Add(browser, labels);
            labels.Attach();
        }
    }

    private sealed class BrowserLabels(PackFileBrowserView browser, ThemeStyles styles)
    {
        private readonly Dictionary<TextBlock, SurfaceAdjustment> _changes = [];
        private readonly ILogger _logger = Logging.Create<BrowserLabels>();
        private DispatcherOperation? _scan;

        public void Attach()
        {
            browser.ContextMenuOpening += CheckCommands;
            browser.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(Scrolled));
            browser.AddHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler(Expanded), true);
            RequestScan();
        }

        public void Restore()
        {
            browser.ContextMenuOpening -= CheckCommands;
            browser.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(Scrolled));
            browser.RemoveHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler(Expanded));
            _scan?.Abort();
            foreach (var change in _changes.Values)
                change.Restore();
            _changes.Clear();
        }

        private static void CheckCommands(object sender, ContextMenuEventArgs args)
        {
            if (sender is PackFileBrowserView { DataContext: PackFileBrowserViewModel model } browser &&
                browser.FindName("tvParameters") is TreeView tree &&
                args.OriginalSource is Visual source && tree.IsAncestorOf(source) &&
                model.ContextMenu is not { Count: > 0 })
                args.Handled = true;
        }

        private void Scrolled(object sender, ScrollChangedEventArgs args)
        {
            if (args.VerticalChange != 0 || args.ExtentHeightChange != 0 || args.ViewportHeightChange != 0)
                RequestScan();
        }

        private void Expanded(object sender, RoutedEventArgs args) => RequestScan();

        private void RequestScan()
        {
            if (_scan?.Status != DispatcherOperationStatus.Pending && !browser.Dispatcher.HasShutdownStarted)
                _scan = browser.Dispatcher.InvokeAsync(Scan, DispatcherPriority.Background);
        }

        private void Scan()
        {
            try
            {
                UpdateLabels();
            }
            catch (Exception error)
            {
                Restore();
                _logger.Here().Error(error, "Could not apply pack file label styles");
            }
        }

        private void UpdateLabels()
        {
            if (browser.FindName("tvParameters") is not TreeView tree)
                return;
            var seen = new HashSet<TextBlock>();
            foreach (var label in EditorSurfaceStyles.Descendants(tree).OfType<TextBlock>())
            {
                if (VisualTreeHelper.GetParent(label) is not Grid)
                    continue;
                seen.Add(label);
                if (_changes.ContainsKey(label))
                    continue;
                var column = Grid.GetColumn(label);
                if (column is 3 or 4 && label.Foreground is SolidColorBrush { Color: var color } && color == Colors.Gray &&
                    !DependencyPropertyHelper.GetValueSource(label, TextBlock.ForegroundProperty).IsExpression)
                {
                    _changes.Add(label, SurfaceAdjustment.Apply(label, TextBlock.ForegroundProperty,
                        () => label.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted")));
                }
                else if (column is 1 or 2 && label.Style is { } original &&
                    BindingOperations.GetBinding(label, TextBlock.TextProperty)?.Path.Path is "Name" or "UnsavedChanged")
                {
                    var style = styles.ExtendDirtyLabel(original, "UnsavedChanged");
                    _changes.Add(label, SurfaceAdjustment.Apply(label, FrameworkElement.StyleProperty, () => label.Style = style));
                }
            }
            foreach (var label in _changes.Keys.Where(label => !seen.Contains(label)).ToArray())
            {
                _changes[label].Restore();
                _changes.Remove(label);
            }
        }
    }
}
