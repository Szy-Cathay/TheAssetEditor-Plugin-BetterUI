using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch3AEditorStyles
{
    private sealed partial class EditorLayout
    {
        private void Combo(ComboBox combo, double? width = null)
        {
            _edits.OverrideResourceValue(combo, Control.TemplateProperty, theme.Template("EditableComboChrome"));
            _edits.Set(combo, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _edits.Set(combo, FrameworkElement.MinHeightProperty, 25d);
            _edits.Set(combo, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            if (width is { } size)
                _edits.Set(combo, FrameworkElement.WidthProperty, size);
        }

        private void Selection(ItemsControl list, ControlTemplate? itemTemplate = null)
        {
            var tree = list is TreeView;
            var native = list.ItemContainerStyle;
            var type = tree ? typeof(TreeViewItem) : list is ListView ? typeof(ListViewItem) : typeof(ListBoxItem);
            var rows = new Style(type, native ?? list.TryFindResource(type) as Style);
            var multiSelect = list.GetType() != typeof(TreeView) && tree;
            if (!multiSelect && list is not ListView { View: GridView })
                rows.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate ?? theme.VisualTemplate(tree ? "VisualTreeItem" : "VisualListItem")));
            rows.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            rows.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 25d));
            rows.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            if (tree && !multiSelect)
                rows.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(7, 0, 6, 0)));

            _edits.OverrideResourceValue(list, ItemsControl.ItemContainerStyleProperty, rows);
            if (list is not ListView { View: GridView })
                _edits.OverrideResourceValue(list, Control.TemplateProperty, theme.VisualTemplate(tree ? "VisualTree" : "VisualList"));
            _edits.OverrideResourceValue(list, Control.BackgroundProperty, Brushes.Transparent);
            _edits.OverrideResourceValue(list, Control.BorderThicknessProperty, new Thickness(0));
        }

        private void Scroll(ScrollViewer scroll, Thickness padding)
        {
            _edits.OverrideResourceValue(scroll, Control.TemplateProperty, theme.VisualTemplate("VisualScroll"));
            _edits.OverrideResourceValue(scroll, Control.BackgroundProperty, Brushes.Transparent);
            _edits.Set(scroll, Control.PaddingProperty, padding);
        }

        private void Table(DataGrid table, bool campaign = false)
        {
            _edits.OverrideResourceValue(table, Control.BackgroundProperty, Brushes.Transparent);
            _edits.OverrideResourceValue(table, Control.BorderThicknessProperty, new Thickness(0));
            _edits.Set(table, DataGrid.GridLinesVisibilityProperty, DataGridGridLinesVisibility.None);
            _edits.Set(table, DataGrid.MinRowHeightProperty, campaign ? 28d : 25d);
            _edits.Set(table, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);

            var native = table.RowStyle ?? table.TryFindResource(typeof(DataGridRow)) as Style;
            var row = new Style(typeof(DataGridRow), native);
            if (campaign)
                row.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1)));
            row.Setters.Add(new Setter(Control.TemplateProperty, theme.DocumentTemplate("DocumentTableRow")));
            row.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            row.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            _edits.OverrideResourceValue(table, DataGrid.RowStyleProperty, row);
        }

        private void StyleMusicContent(FrameworkElement root)
        {
            var script = view.GetType().FullName == MusicDat;
            foreach (var item in Nodes(root).ToArray())
                switch (item)
                {
                    case DataGrid table: Table(table); break;
                    case TreeView tree: Selection(tree); break;
                    case ListBox list: Selection(list); break;
                    case ComboBox combo: Combo(combo); break;
                    case TabControl tabs:
                        _edits.OverrideResourceValue(tabs, Control.TemplateProperty, script
                            ? theme.DocumentTemplate("MusicDatTabs") : theme.AnimationTemplate("InspectorContentTabs"));
                        _edits.OverrideResourceValue(tabs, ItemsControl.ItemsPanelProperty, theme.AnimationItemsPanel("InspectorTabPanel"));
                        foreach (var tab in tabs.Items.OfType<TabItem>())
                            _edits.OverrideResourceValue(tab, FrameworkElement.StyleProperty, theme.KitbashTabStyle);
                        break;
                    case TextBox text when text.IsReadOnly:
                        _edits.OverrideResourceValue(text, Control.TemplateProperty, theme.DocumentTemplate(script ? "MusicDatCode" : "DocumentCode"));
                        _edits.Set(text, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                        _edits.Resource(text, Control.ForegroundProperty, "Appearance.Code.Text");
                        break;
                }
        }

        private void Refresh(object? sender, EventArgs args)
        {
            if (_refreshing || !view.IsVisible)
                return;
            _refreshing = true;
            try
            {
                foreach (var stale in _realized.Where(pair => !pair.Key.IsDescendantOf(view)).ToArray())
                {
                    stale.Value.Restore();
                    _realized.Remove(stale.Key);
                }

                foreach (var item in EditorSurfaceStyles.Descendants(view))
                {
                    if (_realized.ContainsKey(item))
                        continue;
                    switch (item)
                    {
                        case ICSharpCode.AvalonEdit.Editing.LineNumberMargin numbers when view.GetType().FullName == AnimationPack:
                            Apply(numbers, edits => edits.Set(numbers, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0)));
                            break;
                        case Border { Name: "SelectionPill" or "AppearanceVisualListSelectionPill" } pill
                            when view.GetType().FullName == AudioExplorer:
                            Apply(pill, edits => edits.Set(pill, UIElement.VisibilityProperty, Visibility.Collapsed));
                            break;
                        case DataGridCell cell:
                            Apply(cell, edits =>
                            {
                                edits.OverrideResourceValue(cell, Control.TemplateProperty, theme.DocumentTemplate(
                                    view.GetType().FullName == Campaign ? "CampaignCell" : "DocumentTableCell"));
                                edits.Set(cell, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                            });
                            break;
                        case ScrollBar { Name: "PART_VerticalScrollBar" } scroll when scroll.TemplatedParent is ScrollViewer
                            { TemplatedParent: DataGrid } && VisualTreeHelper.GetParent(scroll) is Grid track &&
                            Grid.GetColumn(scroll) is var gutter && gutter < track.ColumnDefinitions.Count:
                            Apply(scroll, edits =>
                            {
                                edits.Set(track.ColumnDefinitions[gutter], ColumnDefinition.WidthProperty, new GridLength(11));
                                edits.Set(scroll, FrameworkElement.WidthProperty, 9d);
                            });
                            break;
                        case TreeViewItem row when row.Template?.FindName("Bd", row) is Border face:
                            Apply(row, edits =>
                            {
                                edits.Set(face, Border.CornerRadiusProperty, new CornerRadius(4));
                                edits.OverrideResourceValue(face, Border.BorderThicknessProperty, new Thickness(0));
                                edits.Set(row, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                            });
                            break;
                        case CheckBox { Content: null } check when check.Parent is Panel row &&
                            row.Children.IndexOf(check) is var index && index >= 0 && index + 1 < row.Children.Count &&
                            row.Children[index + 1] is Label or TextBlock:
                            Apply(check, edits =>
                            {
                                var margin = check.Margin;
                                var label = (FrameworkElement)row.Children[index + 1];
                                var after = label.Margin;
                                margin.Right = 6;
                                after.Left = 0;
                                edits.Set(check, FrameworkElement.MarginProperty, margin);
                                edits.Set(check, Control.PaddingProperty, new Thickness(0));
                                edits.Set(label, FrameworkElement.MarginProperty, after);
                                if (label is Label content)
                                {
                                    edits.Set(content, Control.PaddingProperty, new Thickness(0, 2, 0, 2));
                                    if (view.GetType().FullName == Exporter)
                                        edits.OverrideResourceValue(content, Control.TemplateProperty, theme.DocumentTemplate("DocumentPlainLabel"));
                                }
                            });
                            break;
                    }
                }
            }
            finally { _refreshing = false; }
        }

        private void Apply(FrameworkElement element, Action<LayoutEdits> change)
        {
            var edits = new LayoutEdits();
            _realized.Add(element, edits);
            change(edits);
        }
    }
}
