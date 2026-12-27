using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Editing;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal static class EditorContextMenus
{
    public static void CinematicTree(TreeView tree, LayoutEdits edits)
    {
        // CSC's existing commands act on SelectedElement, irrespective of where the mouse is.
        void Opening(object sender, ContextMenuEventArgs e)
        {
            if (e.CursorLeft < 0)
            {
                e.Handled = tree.SelectedItem?.GetType().Name != "CscElementViewModel";
                return;
            }
            var source = e.OriginalSource as DependencyObject;
            while (source is Visual && source != tree && source is not TreeViewItem)
                source = VisualTreeHelper.GetParent(source);
            if (source is not TreeViewItem item || item.DataContext?.GetType().Name != "CscElementViewModel")
            {
                e.Handled = true;
                return;
            }
            item.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
            if (!ReferenceEquals(tree.SelectedItem, item.DataContext))
                e.Handled = true;
        }
        tree.ContextMenuOpening += Opening;
        edits.OnRestore(() => tree.ContextMenuOpening -= Opening);
    }

    public static void RequireListRow(ListView list, LayoutEdits edits)
    {
        void Opening(object sender, ContextMenuEventArgs e)
        {
            if (list.SelectedItem == null || e.CursorLeft >= 0 &&
                ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) is not ListViewItem)
                e.Handled = true;
        }
        list.ContextMenuOpening += Opening;
        edits.OnRestore(() => list.ContextMenuOpening -= Opening);
    }

    public static void MusicSymbols(DataGrid table, LayoutEdits edits)
    {
        // The shared row popup has no access to the view's XAML name scope. Only redirect
        // the command source. The native PlacementTarget binding still supplies the row.
        for (var style = table.RowStyle; style != null; style = style.BasedOn)
        {
            if (style.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == FrameworkElement.ContextMenuProperty)
                    ?.Value is not ContextMenu menu)
                continue;
            foreach (var item in menu.Items.OfType<MenuItem>())
                if (BindingOperations.GetBinding(item, MenuItem.CommandProperty) is
                    { ElementName: "Root", Path.Path: "DataContext.FindInAudioExplorerCommand" } binding)
                    edits.Rebind(item, MenuItem.CommandProperty, new Binding(binding.Path.Path) { Source = table });
            break;
        }
    }

    public static void AudioRows(DataGrid table, LayoutEdits edits)
    {
        if (table.ContextMenu is not { } menu)
            return;
        // Make visibility available before WPF sets PlacementTarget on open.
        edits.Rebind(menu, FrameworkElement.DataContextProperty, new Binding("DataContext") { Source = table });
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            var flag = BindingOperations.GetBinding(item, MenuItem.CommandProperty)?.Path.Path switch
            {
                "CopyRowsCommand" => "IsCopyEnabled",
                "PasteRowsCommand" => "IsPasteEnabled",
                _ => null,
            };
            if (flag != null)
                edits.Bind(item, UIElement.IsEnabledProperty, new Binding(flag));
        }
        void Opening(object sender, ContextMenuEventArgs e)
        {
            if (!menu.Items.OfType<MenuItem>().Any(item => item.Visibility == Visibility.Visible))
                e.Handled = true;
        }
        table.ContextMenuOpening += Opening;
        edits.OnRestore(() => table.ContextMenuOpening -= Opening);
    }

    public static void TextArea(TextArea area, LayoutEdits edits)
    {
        if (area.ContextMenu != null || area.ReadLocalValue(FrameworkElement.ContextMenuProperty) != DependencyProperty.UnsetValue)
            return;
        var menu = new ContextMenu();
        foreach (var command in new[] { ApplicationCommands.Undo, ApplicationCommands.Redo,
                     ApplicationCommands.Cut, ApplicationCommands.Copy, ApplicationCommands.Paste, ApplicationCommands.SelectAll })
            menu.Items.Add(new MenuItem
            {
                Header = LocExtension.GetText("Appearance.Context." + command.Name),
                Command = command, CommandTarget = area, FontWeight = FontWeights.Normal,
            });
        edits.Set(area, FrameworkElement.ContextMenuProperty, menu);
    }
}
