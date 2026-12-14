using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

internal sealed class EditorSurfaceStyles(Window window, TabControl tabs, ThemeStyles styles)
{
    private const string KeyframeView = "AnimationEditor.AnimationKeyframeEditor.EditorView";
    private const string SkeletonView = "Editor.VisualSkeletonEditor.SkeletonEditor.EditorView";
    private const string SceneObjectView = "Editors.Shared.Core.Common.ReferenceModel.SceneObjectView";
    private const string RiderView = "AnimationEditor.MountAnimationCreator.EditorView";
    private readonly ILogger _logger = Logging.Create<EditorSurfaceStyles>();
    private readonly Dictionary<(FrameworkElement Element, DependencyProperty Property), SurfaceAdjustment> _adjustments = [];
    private readonly HashSet<FrameworkElement> _seen = [];
    private DispatcherOperation? _scan;
    private KitbashStyles? _kitbash;
    private readonly AnimationEditorStyles _animationEditors = new(styles);
    private ContentPresenter? _preparedPane;

    public void Attach()
    {
        window.AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler(SelectionChanged));
        window.AddHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler(TreeExpanded), handledEventsToo: true);
        window.AddHandler(TreeView.SelectedItemChangedEvent, new RoutedPropertyChangedEventHandler<object>(TreeSelectionChanged));
        window.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(Scrolled));
        tabs.LayoutUpdated += PrepareEditor;
        RequestScan();
    }

    public void Restore()
    {
        window.RemoveHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler(SelectionChanged));
        window.RemoveHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler(TreeExpanded));
        window.RemoveHandler(TreeView.SelectedItemChangedEvent, new RoutedPropertyChangedEventHandler<object>(TreeSelectionChanged));
        window.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(Scrolled));
        tabs.LayoutUpdated -= PrepareEditor;
        _preparedPane = null;
        _scan?.Abort();
        _kitbash?.Restore();
        _animationEditors.Restore();
        foreach (var change in _adjustments.Values)
            change.Restore();
        _adjustments.Clear();
        _seen.Clear();
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (args.OriginalSource is TabControl)
            RequestScan();
    }

    private void TreeExpanded(object sender, RoutedEventArgs args) => RequestScan();
    private void TreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> args) => RequestScan();

    private void Scrolled(object sender, ScrollChangedEventArgs args)
    {
        if (args.VerticalChange != 0 || args.ExtentHeightChange != 0 || args.ViewportHeightChange != 0)
            RequestScan();
    }

    private void RequestScan()
    {
        if (_scan?.Status != DispatcherOperationStatus.Pending && !window.Dispatcher.HasShutdownStarted)
            _scan = window.Dispatcher.InvokeAsync(Scan, DispatcherPriority.Background);
    }

    private void PrepareEditor(object? sender, EventArgs args)
    {
        if (tabs.Template?.FindName("PART_ItemsHolder", tabs) is not Panel holder ||
            holder.Children.OfType<ContentPresenter>().FirstOrDefault(pane =>
                pane.IsVisible && ReferenceEquals(pane.Content, tabs.SelectedItem)) is not { } pane ||
            pane == _preparedPane || VisualTreeHelper.GetChildrenCount(pane) == 0)
            return;
        if (VisualTreeHelper.GetChild(pane, 0) is UserControl host &&
            (host.GetType().FullName == AnimationEditorStyles.HostView && !_animationEditors.Apply(host) ||
             Batch2EditorStyles.Matches(host) && !styles.VisualEditors.TryApply(host) ||
             Batch3AEditorStyles.Matches(host) && !styles.DocumentEditors.TryApply(host)))
            return;
        _preparedPane = pane;
    }

    private void Scan()
    {
        try
        {
            _seen.Clear();
            if (tabs.Template?.FindName("HeaderPanel", tabs) is Panel headers)
                PatchWorkspaceHeaders(headers);

            if (tabs.Template?.FindName("PART_ItemsHolder", tabs) is Panel holder)
                foreach (var pane in holder.Children.OfType<ContentPresenter>().Where(item => item.Visibility == Visibility.Visible))
                    PatchEditor(pane);

            foreach (var key in _adjustments.Keys.Where(key => !_seen.Contains(key.Element)).ToArray())
            {
                _adjustments[key].Restore();
                _adjustments.Remove(key);
            }
        }
        catch (Exception error)
        {
            Restore();
            _logger.Here().Error(error, "Could not apply editor surface adjustments");
        }
    }

    private void PatchWorkspaceHeaders(Panel headers)
    {
        foreach (var element in Descendants(headers))
        {
            _seen.Add(element);
            if (element is TextBlock label && BindingOperations.GetBinding(label, TextBlock.TextProperty)?.Path.Path == "DisplayName")
                WrapStyle(label, styles.ExtendWorkspaceTitle);
            if (element is Button close && BindingOperations.GetBinding(close, ButtonBase.CommandProperty)?.Path.Path == "DataContext.CloseToolCommand")
                Set(close, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
        }
    }

    private void PatchEditor(ContentPresenter pane)
    {
        var editorNodes = Descendants(pane).ToArray();
        if (editorNodes.OfType<UserControl>().FirstOrDefault(Batch2EditorStyles.Matches) is { } visualEditor)
        {
            styles.VisualEditors.TryApply(visualEditor);
            return;
        }
        if (VisualTreeHelper.GetChildrenCount(pane) > 0 && VisualTreeHelper.GetChild(pane, 0) is UserControl document &&
            Batch3AEditorStyles.Matches(document))
        {
            styles.DocumentEditors.TryApply(document);
            return;
        }
        if (editorNodes.OfType<UserControl>().FirstOrDefault(view => view.GetType().FullName == KitbashStyles.ViewName) is { } kitbash)
        {
            _kitbash ??= new KitbashStyles(styles, RequestScan);
            _kitbash.Apply(kitbash);
        }
        if (editorNodes.OfType<UserControl>().FirstOrDefault(view => view.GetType().FullName == AnimationEditorStyles.HostView) is { } host &&
            _animationEditors.Apply(host))
        {
            foreach (var splitter in editorNodes.OfType<GridSplitter>())
                styles.Splitters.Track(splitter);
            return;
        }
        var superView = editorNodes.Any(element => element.GetType().FullName == "Editors.SuperView.EditorView");
        var keyframe = editorNodes.Any(element => element.GetType().FullName == KeyframeView);
        foreach (var element in editorNodes)
        {
            _seen.Add(element);
            if (element is GridSplitter splitter)
                styles.Splitters.Track(splitter);
            if (element is TextBlock { Foreground: SolidColorBrush { Color: var textColor } } status &&
                textColor == Colors.Orange && AncestorByName(status, RiderView))
                UseResource(status, TextBlock.ForegroundProperty, "Appearance.Warning");

            if (element is Rectangle { Height: > 0 and <= 3 } rectangle &&
                rectangle.Fill is SolidColorBrush { Color: var color } && color == Colors.LightGray)
            {
                UseResource(rectangle, Shape.FillProperty, "Appearance.Border");
                Set(rectangle, FrameworkElement.HeightProperty, 1d);
            }

            if (element is Button wav && BindingOperations.GetBinding(wav, ButtonBase.CommandProperty)?.Path.Path == "ImportWavFilesCommand" &&
                wav.Parent is Grid audioActions)
            {
                foreach (var action in audioActions.Children.OfType<Button>())
                {
                    Set(action, FrameworkElement.WidthProperty, double.NaN);
                    Set(action, Control.PaddingProperty, new Thickness(8, 2, 8, 2));
                }
            }

            if (superView && element is Border { BorderBrush: SolidColorBrush { Color: var edge } } border &&
                edge.A == 255 && edge.R >= 180 && Math.Abs(edge.R - edge.B) <= 8)
                UseResource(border, Border.BorderBrushProperty, "Appearance.Border");

            if (element is Expander sceneExpander && AncestorByName(sceneExpander, SceneObjectView))
                PatchSceneHeader(sceneExpander);

            if (element is TextBlock or Expander or CheckBox && AncestorByName(element, KeyframeView))
                PatchKeyframe(element);

            if (element is TextBlock path && AncestorByName(path, SkeletonView) &&
                BindingOperations.GetBinding(path, TextBlock.TextProperty)?.Path.Path is "SkeletonName" or "RefMeshName")
            {
                Set(path, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
                Set(path, TextBlock.TextTrimmingProperty, TextTrimming.None);
            }

            if (keyframe && element is Control control && (AncestorByName(control, KeyframeView) || AncestorByName(control, SceneObjectView)))
                LimitKeyframeInspector(control);

            if (element is TreeView { Height: 400 } tree && tree.Parent is DockPanel panel &&
                AncestorByName(tree, SkeletonView) &&
                Ancestor<ScrollViewer>(tree) is { } scroll && !_adjustments.ContainsKey((tree, FrameworkElement.HeightProperty)))
                FitSkeletonTree(tree, panel, scroll);
        }
    }


    private void WrapStyle(FrameworkElement element, Func<Style, Style> extend)
    {
        if (element.Style is { } original && !_adjustments.ContainsKey((element, FrameworkElement.StyleProperty)))
            Set(element, FrameworkElement.StyleProperty, extend(original));
    }

    private void LimitKeyframeInspector(Control control)
    {
        // Leave locally fixed dimensions and the editable ComboBox's inner text box alone.
        if (control.ReadLocalValue(Control.PaddingProperty) == DependencyProperty.UnsetValue)
        {
            if (control is Button)
                UseResource(control, Control.PaddingProperty, "Appearance.Inspector.ButtonPadding");
            else if (control is TextBox or ComboBox && control.TemplatedParent is not ComboBox)
                UseResource(control, Control.PaddingProperty, "Appearance.Inspector.InputPadding");
            else if (control is Label)
                Set(control, Control.PaddingProperty, new Thickness(3, 1, 3, 1));
        }
        if (control is TextBox or ComboBox && control.TemplatedParent is not ComboBox && double.IsNaN(control.Height) &&
            control.ReadLocalValue(FrameworkElement.MinHeightProperty) == DependencyProperty.UnsetValue)
            UseResource(control, FrameworkElement.MinHeightProperty, "Appearance.Inspector.ControlHeight");
    }

    private void PatchSceneHeader(Expander expander)
    {
        if (BindingOperations.GetBinding(expander, HeaderedContentControl.HeaderProperty)?.Path.Path == "Data.SkeletonName.Value")
            Set(expander, HeaderedContentControl.HeaderTemplateProperty, styles.FileNameHeader);

        if (expander.Header is StackPanel { Orientation: Orientation.Horizontal } header && header.Children.OfType<TextBlock>()
            .FirstOrDefault(label => label.Inlines.OfType<Run>().Any(run =>
                BindingOperations.GetBinding(run, Run.TextProperty)?.Path.Path == "SubHeaderName")) is { } summary)
        {
            Set(summary, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            Set(summary, TextBlock.TextTrimmingProperty, TextTrimming.None);
            Change(summary, FrameworkElement.MaxWidthProperty, () => BindingOperations.SetBinding(summary, FrameworkElement.MaxWidthProperty,
                new Binding(nameof(FrameworkElement.ActualWidth)) { Source = expander, Converter = new SceneHeaderWidth() }));
            Change(summary, FrameworkElement.ToolTipProperty, () => BindingOperations.SetBinding(summary, FrameworkElement.ToolTipProperty,
                new Binding(nameof(TextBlock.Text)) { Source = summary }));
        }
    }

    private void PatchKeyframe(FrameworkElement element)
    {
        if (element is TextBlock label)
        {
            if (label.FontSize is 18)
                UseResource(label, TextBlock.FontSizeProperty, "Appearance.PaneHeadingSize");
            else if (label.FontSize is 16)
                UseResource(label, TextBlock.FontSizeProperty, "Appearance.TextSize");
            if (label.Foreground is SolidColorBrush { Color: var color } && color == Colors.Red)
                UseResource(label, TextBlock.ForegroundProperty, "Appearance.Warning");
        }
        else if (element is Expander && element.Margin == new Thickness(0, 4, 0, 0))
            Set(element, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
        else if (element is CheckBox && element.Margin == new Thickness(2))
            Set(element, FrameworkElement.MarginProperty, new Thickness(2, 1, 2, 1));
    }

    private void FitSkeletonTree(TreeView tree, DockPanel panel, ScrollViewer scroll)
    {
        var fixedMargin = tree.Margin.Top + tree.Margin.Bottom + 2;
        var binding = new MultiBinding { Mode = BindingMode.OneWay, FallbackValue = 400d };
        binding.Bindings.Add(new Binding(nameof(ScrollViewer.ViewportHeight)) { Source = scroll });
        foreach (var sibling in panel.Children.OfType<FrameworkElement>().Where(child => !ReferenceEquals(child, tree)))
        {
            binding.Bindings.Add(new Binding(nameof(FrameworkElement.ActualHeight)) { Source = sibling });
            fixedMargin += sibling.Margin.Top + sibling.Margin.Bottom;
        }
        binding.Converter = new RemainingHeight(fixedMargin);
        Change(tree, FrameworkElement.HeightProperty, () => BindingOperations.SetBinding(tree, FrameworkElement.HeightProperty, binding));
    }

    private void Set(FrameworkElement element, DependencyProperty property, object value) =>
        Change(element, property, () => element.SetValue(property, value));

    private void UseResource(FrameworkElement element, DependencyProperty property, string key) =>
        Change(element, property, () => element.SetResourceReference(property, key));

    private void Change(FrameworkElement element, DependencyProperty property, Action apply)
    {
        var key = (element, property);
        if (_adjustments.ContainsKey(key) || BindingOperations.IsDataBound(element, property) ||
            (element.ReadLocalValue(property) != DependencyProperty.UnsetValue &&
                DependencyPropertyHelper.GetValueSource(element, property).IsExpression))
            return;
        _adjustments.Add(key, SurfaceAdjustment.Apply(element, property, apply));
    }

    internal static IEnumerable<FrameworkElement> Descendants(DependencyObject element)
    {
        if (element is FrameworkElement item)
            yield return item;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(element, index)))
                yield return child;
    }

    private static T? Ancestor<T>(DependencyObject element) where T : DependencyObject
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is T match)
                return match;
        return null;
    }

    private static bool AncestorByName(DependencyObject element, string type)
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent.GetType().FullName == type)
                return true;
        return false;
    }

    private sealed class RemainingHeight(double margin) : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values.FirstOrDefault() is double viewport && viewport > 0
                ? Math.Clamp(Math.Floor(viewport - values.Skip(1).OfType<double>().Sum() - margin), 90, 400)
                : 400d;

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private sealed class SceneHeaderWidth : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is double width ? Math.Max(0, width - 46) : double.PositiveInfinity;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
