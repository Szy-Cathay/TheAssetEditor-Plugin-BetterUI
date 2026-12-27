using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Shared.Ui.BaseDialogs.PackFileTree;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// Some MainWindow controls capture their styles or sizes before the startup task.
internal sealed class HostWindowStyles
{
    private readonly List<ContainerStyle> _changes = [];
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
                    // The host owns both grid rows and the cached content. Keep them in place and
                    // draw one background behind the tab strip and the entire editor area.
                    var card = new Border
                    {
                        Name = "AppearanceWorkspaceCard", CornerRadius = new CornerRadius(8),
                        BorderThickness = new Thickness(1), IsHitTestVisible = false, SnapsToDevicePixels = true,
                    };
                    Grid.SetRowSpan(card, workspace.RowDefinitions.Count);
                    card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
                    card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
                    _layout.Add(workspace, card, 0);
                    _layout.Set(frame, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));

                    if (VisualTreeHelper.GetParent(tabs) is Grid shell &&
                        shell.Children.OfType<GridSplitter>().FirstOrDefault(split => Grid.GetColumn(split) == 1) is { } gutter)
                        new SplitterEdge(workspace, card, left: true, _layout, followCard: true).Splitter = gutter;

                    new WorkspaceSurfaceLayout(tabs, workspace, holder, _styles!.VisualEditors)
                    {
                        DocumentWorkspace = _styles.DocumentEditors.GetWorkspace,
                    }.Attach(_layout);
                }
            }
            if (tabs.Template?.FindName("HeaderPanel", tabs) is TabPanel headers)
            {
                _layout.Set(headers, FrameworkElement.MarginProperty, new Thickness(7, 7, 7, 4));
                _layout.Set(headers, Panel.BackgroundProperty, Brushes.Transparent);
            }
        }

        if (window.FindName("titlebar") is Grid title && Find<Menu>(title) is { Name: "MainMenuBar" } menu)
        {
            _layout.CompactMenu(menu, LocExtension.GetText("MenuBar.Tools"));
            _layout.Set(menu, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _layout.Set(menu, FrameworkElement.MarginProperty, new Thickness(4, 0, 8, 0));
        }

        if (window.FindName("rootGrid") is not Grid root)
            return;
        _layout.Resource(root, Panel.BackgroundProperty, "Appearance.Surface.Canvas");
        if (Find<PackFileBrowserView>(root) is { } browser)
        {
            _layout.Set(browser, FrameworkElement.MarginProperty, new Thickness(10, 7, 3, 7));
            _layout.Set(browser, Control.BackgroundProperty, Brushes.Transparent);
            if (browser.Parent is Control parent)
            {
                _layout.Set(parent, Control.BorderThicknessProperty, new Thickness(0));
                _layout.Set(parent, Control.PaddingProperty, new Thickness(0));
                if (parent.Parent is Grid sidebar)
                    PackTreeLayout.AttachSidebarTabs(sidebar, _layout, _styles!);
            }
            PackTreeLayout.Attach(browser, _layout, _styles!);
        }

        if (root.Children.OfType<StatusBar>().FirstOrDefault() is { } status)
        {
            _layout.Set(status, Control.TemplateProperty, _styles!.WorkspaceTemplate("MainStatusBar"));
            _layout.Set(status, Control.BorderThicknessProperty, new Thickness(0));
            _layout.Set(status, Control.BackgroundProperty, Brushes.Transparent);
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
                    _layout.Set(label, FrameworkElement.MarginProperty, new Thickness(0));
                    _layout.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                }
            }
            MainStatusLayout.Attach(window, status, _layout, _styles);
        }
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

}
