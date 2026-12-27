using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Editors.Appearance.Theme;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Editors.Appearance.Compatibility;

internal static class PackTreeLayout
{
    public static void Attach(PackFileBrowserView browser, LayoutEdits edits, ThemeStyles styles, bool hideTitle = false)
    {
        if (browser.Content is not Grid pane || browser.FindName("tvParameters") is not TreeView tree)
            return;

        // Base the new rows on AE's style so selection, expansion and the per-window commands survive.
        if (tree.ReadLocalValue(ItemsControl.ItemContainerStyleProperty) is Style originalRows &&
            originalRows.TargetType == typeof(TreeViewItem))
            edits.Set(tree, ItemsControl.ItemContainerStyleProperty, styles.ExtendPackTree(originalRows));

        edits.CompactNodeMenu(tree, styles.NodeMenuHeader);
        // The popup has no UserControl ancestor. Follow AE's command collection as the selected node changes.
        if (tree.Resources["NodeContextMenu"] is ContextMenu menu &&
            BindingOperations.GetBinding(menu, ItemsControl.ItemsSourceProperty) is
                { Path.Path: "DataContext.ContextMenu", RelativeSource.Mode: RelativeSourceMode.FindAncestor } original)
        {
            edits.Rebind(menu, ItemsControl.ItemsSourceProperty,
                new Binding(original.Path.Path) { Source = tree, Mode = BindingMode.OneWay });

            // While closed the shared popup misses resource changes. These brushes update in place.
            var brushes = new ResourceDictionary
            {
                ["Appearance.Surface.Flyout"] = tree.FindResource("Popup.Static.Background"),
                ["Appearance.Border"] = tree.FindResource("App.Border"),
            };
            menu.Resources.MergedDictionaries.Add(brushes);
            edits.OnRestore(() => menu.Resources.MergedDictionaries.Remove(brushes));
        }

        if (pane.Children.OfType<TextBlock>().FirstOrDefault() is { } title)
        {
            if (hideTitle)
                edits.Set(title, UIElement.VisibilityProperty, Visibility.Collapsed);
            else
            {
                edits.Set(title, FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 8));
                edits.Set(title, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                edits.Set(title, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                edits.Resource(title, TextBlock.FontSizeProperty, "Appearance.PaneHeadingSize");
                edits.Resource(title, TextBlock.ForegroundProperty, "Appearance.Text");
            }
        }
        edits.Set(tree, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
        edits.Set(tree, Control.PaddingProperty, new Thickness(0));
        edits.Set(tree, Control.BorderThicknessProperty, new Thickness(0));

        if (browser.FindName("FilterTextBoxItem") is not TextBox search ||
            search.Parent is not Grid searchRow || searchRow.Parent is not Border searchFrame)
            return;
        edits.Resource(search, Control.FontSizeProperty, "Appearance.TextSize");
        edits.Resource(search, FrameworkElement.HeightProperty, "Appearance.SearchHeight");
        edits.Set(searchFrame, Border.CornerRadiusProperty, new CornerRadius(5));
        edits.Set(searchFrame, Border.BorderThicknessProperty, new Thickness(0));
        edits.Resource(searchFrame, Border.BackgroundProperty, "Appearance.Surface.Control");
        edits.Set(search, Control.TemplateProperty, styles.WorkspaceTemplate("PackSearch"));
        if (searchRow.Children.OfType<Button>().FirstOrDefault() is { } clear)
        {
            edits.Set(clear, Control.TemplateProperty, styles.WorkspaceTemplate("PackClear"));
            edits.Set(clear, FrameworkElement.MarginProperty, new Thickness(0, 0, 2, 0));
            edits.Bind(clear, UIElement.VisibilityProperty, new Binding(nameof(TextBox.Text))
            {
                Source = search, Converter = new ClearVisibility(),
            });
        }
    }

    // Git Manager inserts its header in the same startup pass, sometimes after BetterUI.
    public static void AttachSidebarTabs(Grid sidebar, LayoutEdits edits, ThemeStyles styles)
    {
        if (TryAttach())
            return;
        var pending = sidebar.Dispatcher.InvokeAsync(() => { TryAttach(); }, DispatcherPriority.Loaded);
        edits.OnRestore(() => pending.Abort());

        bool TryAttach()
        {
            var tabs = sidebar.Children.OfType<TabControl>().FirstOrDefault(t => t.Name == "GitSidebarTabs");
            if (tabs == null)
                return false;
            edits.Set(tabs, FrameworkElement.MarginProperty, new Thickness(9, 6, 2, 0));
            var original = tabs.ItemContainerStyle;
            edits.Set(tabs, ItemsControl.ItemContainerStyleProperty, styles.KitbashTabStyle);
            foreach (var tab in tabs.Items.OfType<TabItem>())
            {
                // On re-enable WPF can leave the previous container style local to an existing TabItem.
                if (original != null && tab.Style == original)
                    edits.Set(tab, FrameworkElement.StyleProperty, styles.KitbashTabStyle);
                edits.Set(tab, Control.FontWeightProperty, FontWeights.Normal);
                // The two inner 1 DIP margins leave a gap even when the neighbour is hovered.
                edits.Set(tab, FrameworkElement.MarginProperty, new Thickness(1, 0, 1, 0));
                edits.Set(tab, Control.PaddingProperty, new Thickness(6, 5, 6, 5));
            }
            return true;
        }
    }

    internal sealed class ClearVisibility : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, CultureInfo culture) =>
            value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
