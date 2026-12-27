using System.Windows;
using System.Windows.Controls;
using Editors.Appearance.Theme;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashInspectorTabs
{
    private readonly TabControl _tabs;
    private readonly TabItem[] _items;
    private readonly LayoutEdits _visibility = new();
    private string _selectedPage = "Mesh";

    public KitbashInspectorTabs(ThemeStyles theme, UserControl inspector, LayoutEdits frame)
    {
        _tabs = new TabControl
        {
            Name = "AppearanceKitbashTabs", Template = theme.KitbashTemplate("InspectorTabs"),
            Visibility = Visibility.Collapsed, Focusable = false, Margin = new Thickness(0),
        };
        _items = new[] { "Mesh", "Material", "Animation", "Weighted" }.Select(page => new TabItem
        {
            Tag = page, Header = KitbashStyles.Loc(page), Style = theme.KitbashTabStyle, FontWeight = FontWeights.Normal,
        }).ToArray();
        foreach (var tab in _items)
            _tabs.Items.Add(tab);
        // The native ScrollViewer remains the UserControl's logical content across template swaps.
        frame.Set(inspector, FrameworkElement.TagProperty, _tabs);
        frame.Set(inspector, Control.TemplateProperty, theme.KitbashTemplate("InspectorLayout"));
    }

    public void Show(UserControl[] sections, ScrollViewer body, LayoutEdits layout)
    {
        for (var index = 0; index < _items.Length; index++)
            _items[index].Visibility = sections[index].Visibility;
        var saved = Array.FindIndex(_items, item => Equals(item.Tag, _selectedPage) && item.Visibility == Visibility.Visible);
        _tabs.SelectedIndex = saved >= 0 ? saved : 0;

        void SelectPage(object? sender, SelectionChangedEventArgs args)
        {
            if (!ReferenceEquals(args.Source, _tabs) || _tabs.SelectedIndex < 0)
                return;
            _selectedPage = (string)_items[_tabs.SelectedIndex].Tag;
            ApplySelection();
            body.ScrollToTop();
        }

        void ApplySelection()
        {
            _visibility.Restore();
            for (var index = 0; index < sections.Length; index++)
                if (index != _tabs.SelectedIndex && _items[index].Visibility == Visibility.Visible)
                    _visibility.Collapse(sections[index]);
            if (_tabs.SelectedItem is TabItem selected)
                selected.BringIntoView();
        }

        layout.OnRestore(() =>
        {
            _tabs.SelectionChanged -= SelectPage;
            _tabs.Visibility = Visibility.Collapsed;
            _visibility.Restore();
        });
        _tabs.SelectionChanged += SelectPage;
        _tabs.Visibility = Visibility.Visible;
        ApplySelection();
    }
}
