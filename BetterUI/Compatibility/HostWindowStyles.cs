using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Editors.Appearance.Compatibility;

// Some MainWindow controls capture their styles or sizes before the startup task.
internal sealed class HostWindowStyles
{
    private readonly List<ContainerStyle> _changes = [];
    private readonly List<SearchMetric> _searchMetrics = [];
    private readonly LayoutEdits _layout = new();
    private readonly Window? _window;
    private readonly ThemeStyles? _styles;
    private MenuStyle? _menu;
    private EditorSurfaceStyles? _editor;

    public HostWindowStyles(Window? window, ThemeStyles styles)
    {
        if (window?.GetType().FullName != "AssetEditor.Views.MainWindow")
            return;
        _window = window;
        _styles = styles;

        var tabs = window.FindName("EditorsTabControl") as TabControl;
        if (tabs?.ReadLocalValue(ItemsControl.ItemContainerStyleProperty) is Style originalTabs)
            _changes.Add(new ContainerStyle(tabs, originalTabs, styles.ExtendWorkspaceTab(originalTabs)));

        PackFileBrowserView? browser = null;
        if (window.FindName("rootGrid") is Grid root)
        {
            browser = Find<PackFileBrowserView>(root);
            if (browser?.FindName("tvParameters") is TreeView tree)
                Add(tree, typeof(TreeViewItem), styles);
            if (browser?.FindName("FilterTextBoxItem") is TextBox search)
            {
                AddMetric(search, Control.FontSizeProperty, "Appearance.TextSize");
                AddMetric(search, FrameworkElement.HeightProperty, "Appearance.SearchHeight");
            }
        }

        if (window.FindName("titlebar") is Grid title &&
            Find<Menu>(title) is { Name: "MainMenuBar" } menu &&
            menu.Resources[typeof(MenuItem)] is Style { TargetType: var type } original && type == typeof(MenuItem))
            _menu = new MenuStyle(menu.Resources, original, styles.ExtendMenuItem(original));
        if (tabs != null)
            _editor = new EditorSurfaceStyles(window, tabs, styles);
    }

    public void Attach()
    {
        foreach (var change in _changes)
            change.Control.SetCurrentValue(ItemsControl.ItemContainerStyleProperty, change.Replacement);
        foreach (var metric in _searchMetrics)
            metric.Attach();
        if (_menu is { } menu)
            menu.Resources[typeof(MenuItem)] = menu.Replacement;
        if (_window != null)
            PolishShell(_window);
        _editor?.Attach();
    }

    public void Restore()
    {
        _editor?.Restore();
        _layout.Restore();
        if (_menu is { } menu && ReferenceEquals(menu.Resources[typeof(MenuItem)], menu.Replacement))
            menu.Resources[typeof(MenuItem)] = menu.Original;
        foreach (var metric in _searchMetrics)
            metric.Restore();
        for (var index = _changes.Count - 1; index >= 0; index--)
        {
            var change = _changes[index];
            if (ReferenceEquals(change.Control.ItemContainerStyle, change.Replacement))
                change.Control.SetCurrentValue(ItemsControl.ItemContainerStyleProperty, change.Original);
        }
    }

    private void PolishShell(Window window)
    {
        if (window.FindName("EditorsTabControl") is TabControl tabs)
        {
            _layout.Set(tabs, FrameworkElement.MarginProperty, new Thickness(0, 0, 7, 7));
            tabs.ApplyTemplate();
            if (tabs.Template?.FindName("Border", tabs) is Border frame &&
                tabs.Template.FindName("PART_ItemsHolder", tabs) is Panel holder)
            {
                _layout.OverrideResourceValue(frame, Border.BackgroundProperty, Brushes.Transparent);
                _layout.Set(frame, Border.BorderThicknessProperty, new Thickness(0));
                if (VisualTreeHelper.GetParent(frame) is Grid workspace)
                {
                    var rule = new Border
                    {
                        Name = "AppearanceWorkspaceAccentFrame", BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Left, SnapsToDevicePixels = true,
                        IsHitTestVisible = false,
                    };
                    Grid.SetRow(rule, Grid.GetRow(frame));
                    rule.SetResourceReference(Border.BorderBrushProperty, "Appearance.Focus");
                    rule.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(ItemsControl.HasItems))
                    {
                        Source = tabs, Converter = new BooleanToVisibilityConverter(),
                    });
                    _layout.Add(workspace, rule, workspace.Children.Count);
                    var rightEdge = new SplitterEdge(workspace, rule, left: false, _layout, followCard: true);
                    new WorkspaceAccentRule(tabs, workspace, holder, rule, rightEdge, _styles!.VisualEditors)
                    {
                        DocumentWorkspace = _styles.DocumentEditors.GetWorkspace,
                    }.Attach(_layout);

                    var empty = new Border
                    {
                        Name = "AppearanceEmptyWorkspaceCard", CornerRadius = new CornerRadius(8),
                        BorderThickness = new Thickness(1), IsHitTestVisible = false, SnapsToDevicePixels = true,
                    };
                    Grid.SetRow(empty, Grid.GetRow(frame));
                    empty.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
                    empty.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
                    empty.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(ItemsControl.HasItems))
                    {
                        Source = tabs, Converter = new EmptyWorkspaceVisibility(),
                    });
                    _layout.Add(workspace, empty, workspace.Children.Count);
                    if (VisualTreeHelper.GetParent(tabs) is Grid shell &&
                        shell.Children.OfType<GridSplitter>().FirstOrDefault(split => Grid.GetColumn(split) == 1) is { } gutter)
                    {
                        new SplitterEdge(workspace, rule, left: true, _layout, followCard: true).Splitter = gutter;
                        new SplitterEdge(workspace, empty, left: true, _layout).Splitter = gutter;
                    }
                }
            }
            if (tabs.Template?.FindName("HeaderPanel", tabs) is TabPanel headers)
            {
                _layout.Set(headers, FrameworkElement.MarginProperty, new Thickness(8, 2, 0, 0));
                _layout.Resource(headers, Panel.BackgroundProperty, "Appearance.Surface.Canvas");
            }
        }

        if (window.FindName("titlebar") is Grid title && Find<Menu>(title) is { } menu)
        {
            _layout.Set(menu, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _layout.Set(menu, FrameworkElement.MarginProperty, new Thickness(4, 0, 8, 0));
        }

        if (window.FindName("rootGrid") is not Grid root)
            return;
        _layout.Resource(root, Panel.BackgroundProperty, "Appearance.Surface.Canvas");
        if (Find<PackFileBrowserView>(root) is { } browser)
        {
            _layout.Set(browser, FrameworkElement.MarginProperty, new Thickness(10, 8, 10, 8));
            if (browser.Parent is Control parent)
            {
                _layout.Set(parent, Control.BorderThicknessProperty, new Thickness(0));
                _layout.Set(parent, Control.PaddingProperty, new Thickness(0));
            }
            if (browser.Content is Grid pane)
            {
                foreach (var heading in pane.Children.OfType<TextBlock>())
                    _layout.Set(heading, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 8));
                foreach (var tree in pane.Children.OfType<TreeView>())
                    _layout.Set(tree, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
            }
            if (browser.FindName("FilterTextBoxItem") is TextBox search &&
                search.Parent is Grid searchRow && searchRow.Parent is Border searchFrame)
            {
                _layout.Set(searchFrame, Border.CornerRadiusProperty, new CornerRadius(5));
                _layout.Resource(searchFrame, Border.BackgroundProperty, "Appearance.Surface.Control");
                _layout.Set(search, Control.TemplateProperty, _styles!.WorkspaceTemplate("PackSearch"));
                if (searchRow.Children.OfType<Button>().FirstOrDefault() is { } clear)
                {
                    _layout.Set(clear, Control.TemplateProperty, _styles.WorkspaceTemplate("PackClear"));
                    _layout.Set(clear, FrameworkElement.MarginProperty, new Thickness(0, 0, 2, 0));
                }
            }
        }

        if (root.Children.OfType<StatusBar>().FirstOrDefault() is { } status)
        {
            _layout.Set(status, Control.TemplateProperty, _styles!.WorkspaceTemplate("MainStatusBar"));
            _layout.Set(status, FrameworkElement.MinHeightProperty, 0d);
            _layout.Set(status, FrameworkElement.HeightProperty, 24d);
            _layout.Set(status, Control.PaddingProperty, new Thickness(10, 0, 10, 0));
            _layout.Set(status, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            var items = status.Items.OfType<StatusBarItem>().ToArray();
            foreach (var item in items)
            {
                _layout.Set(item, Control.PaddingProperty, new Thickness(0));
                _layout.Set(item, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
                if (item.Content is TextBlock label)
                {
                    _layout.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, item == items[^1] ? 0 : 8, 0));
                    _layout.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                }
            }
        }
    }

    private sealed class EmptyWorkspaceVisibility : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is false ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            Binding.DoNothing;
    }

    private void Add(ItemsControl items, Type type, ThemeStyles styles)
    {
        if (items.ReadLocalValue(ItemsControl.ItemContainerStyleProperty) is Style original && original.TargetType == type)
            _changes.Add(new ContainerStyle(items, original, styles.ExtendContainer(original, type)));
    }

    private void AddMetric(TextBox search, DependencyProperty property, string key)
    {
        if (search.ReadLocalValue(property) is double original)
            _searchMetrics.Add(new SearchMetric(search, property, original, key));
    }

    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T item)
            return item;
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (Find<T>(child) is { } match)
                return match;
        }
        return null;
    }

    private sealed record ContainerStyle(ItemsControl Control, Style Original, Style Replacement);
    private sealed record MenuStyle(ResourceDictionary Resources, Style Original, Style Replacement);

    private sealed class SearchMetric(TextBox input, DependencyProperty property, double original, string key)
    {
        private object? _expression;

        public void Attach()
        {
            input.SetResourceReference(property, key);
            _expression = input.ReadLocalValue(property);
        }

        public void Restore()
        {
            if (_expression != null && ReferenceEquals(input.ReadLocalValue(property), _expression))
                input.SetValue(property, original);
        }
    }
}
