using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Material.Icons;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationEditorForms
{
    private static string SuperText(string key) => AnimationEditorStyles.Loc("Super" + key);

    private void SuperScene(Expander section, Grid grid)
    {
        edits.Set(section, Control.TemplateProperty, theme.AnimationTemplate("SuperSceneSection"));
        edits.Set(section, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        edits.Set(grid, FrameworkElement.MarginProperty, new Thickness(0));

        // Keep AE's grid and handlers. Reserve the same trailing column for actions on every row.
        var spacing = new Thickness(2, 3, 2, 3);
        foreach (var field in grid.Children.OfType<Control>())
        {
            if (field is Expander)
                edits.Set(field, Grid.ColumnSpanProperty, 1);
            if (field is Button)
                edits.Set(field, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            if (field is TextBox or ComboBox or Button or Expander)
                edits.Set(field, FrameworkElement.MarginProperty, spacing);
            if (field is TextBox or ComboBox)
                edits.Set(field, FrameworkElement.HeightProperty, 24d);

            // Expanding the bone tree must not pull its visibility switch down with it.
            if (Grid.GetRow(field) == 1 && field is CheckBox or Label)
            {
                edits.Set(field, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
                edits.Set(field, FrameworkElement.HeightProperty, 30d);
            }
        }
        foreach (var panel in grid.Children.OfType<DockPanel>().Where(panel => Grid.GetRow(panel) is 7 or 8))
        {
            var shared = Grid.GetRow(panel) == 8;
            foreach (var action in panel.Children.OfType<Button>())
            {
                edits.Set(action, FrameworkElement.MarginProperty, spacing);
                var clear = DockPanel.GetDock(action) == Dock.Right;
                var hint = shared ? (clear ? "ClearSharedMeta" : "BrowseSharedMeta")
                                  : (clear ? "ClearAnimationMeta" : "BrowseAnimationMeta");
                edits.Set(action, FrameworkElement.ToolTipProperty, SuperText(hint));
            }
        }
    }

    private void SuperPageLabels(TabControl metadata)
    {
        foreach (var tab in metadata.Items.OfType<TabItem>())
        {
            var persistent = metadata.Items.IndexOf(tab) == 0;
            edits.Set(tab, HeaderedContentControl.HeaderProperty, SuperText(persistent ? "Persistent" : "Animation"));
            if (tab.Content is not DockPanel page) continue;
            foreach (var info in page.Children.OfType<TextBlock>())
                edits.Set(info, TextBlock.TextProperty, SuperText(persistent ? "NotNamedPersistent" : "NotNamedAnimation"));
            foreach (var note in page.Children.OfType<Border>())
            {
                if (note.Child is not StackPanel content) continue;
                foreach (var text in content.Children.OfType<TextBlock>())
                    edits.Set(text, TextBlock.TextProperty, SuperText("NoFile"));
                foreach (var create in content.Children.OfType<Button>())
                    edits.Set(create, ContentControl.ContentProperty, SuperText("Create"));
            }
        }
    }

    private void SuperTools(Border toolbar)
    {
        foreach (var button in Nodes(toolbar).OfType<Button>())
        {
            var command = BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path;
            var icon = command switch
            {
                "UndoEditIn3DCommand" => MaterialIconKind.UndoVariant,
                "RedoEditIn3DCommand" => MaterialIconKind.RedoVariant,
                "FocusSelectedTagCommand" => MaterialIconKind.CrosshairsGps,
                null => MaterialIconKind.Refresh,
                _ => (MaterialIconKind?)null,
            };
            if (icon.HasValue) SuperIcon(button, icon.Value);
        }
        foreach (var combo in Nodes(toolbar).OfType<ComboBox>())
        {
            if (combo.Parent is StackPanel group)
                foreach (var label in group.Children.OfType<TextBlock>())
                    edits.Set(label, TextBlock.TextProperty, SuperText("VfxFilter"));
            edits.Set(combo, FrameworkElement.MinWidthProperty, 86d);
            edits.Set(combo, FrameworkElement.HeightProperty, 26d);
            edits.Set(combo, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        }
        foreach (var toggle in Nodes(toolbar).OfType<CheckBox>())
        {
            edits.Set(toggle, ContentControl.ContentProperty, SuperText("ShowVfx"));
            edits.Set(toggle, FrameworkElement.MarginProperty, new Thickness(7, 0, 6, 0));
        }
    }

    private void SuperIcon(Button button, MaterialIconKind icon)
    {
        var name = SuperText(icon switch
        {
            MaterialIconKind.Refresh => "Refresh", MaterialIconKind.UndoVariant => "Undo",
            MaterialIconKind.RedoVariant => "Redo", MaterialIconKind.CrosshairsGps => "Focus",
            MaterialIconKind.Plus => "New", MaterialIconKind.DeleteOutline => "Delete",
            MaterialIconKind.ArrowUp => "Up", MaterialIconKind.ArrowDown => "Down",
            MaterialIconKind.ContentCopy => "Copy", MaterialIconKind.ContentPaste => "Paste",
            _ => throw new ArgumentOutOfRangeException(nameof(icon)),
        });
        edits.Set(button, AutomationProperties.NameProperty, name);
        edits.Set(button, FrameworkElement.ToolTipProperty, button.ToolTip is string hint && hint != name
            ? name + Environment.NewLine + hint : name);
        edits.Set(button, ToolTipService.ShowOnDisabledProperty, true);
        edits.Set(button, FrameworkElement.MarginProperty, new Thickness(1, 0, 1, 0));
        edits.Set(button, FrameworkElement.WidthProperty, 28d);
        edits.Set(button, FrameworkElement.HeightProperty, 26d);
        edits.Set(button, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
        Icon(button, icon);
    }

    private void SuperEntryTools(DockPanel panel, TabItem owner, Grid footer)
    {
        if (panel.Children is not [DockPanel title, Grid commands, ListView list])
            throw new InvalidOperationException("Unknown SuperView entry panel.");

        var bar = new DockPanel { Name = "AppearanceSuperEntryBar", Margin = new Thickness(2, 0, 0, 4) };
        DockPanel.SetDock(bar, Dock.Top);
        edits.Add(panel, bar, 0);
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(actions, Dock.Right);
        bar.Children.Add(actions);
        var caption = new TextBlock { FontWeight = FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis };
        caption.Text = SuperText("Entries");
        var version = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        version.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        version.SetBinding(TextBlock.TextProperty, new Binding("MetaDataFileVersion") { StringFormat = "v{0}" });
        var style = new Style(typeof(TextBlock));
        // CurrentFile itself doesn't notify on load. Follow the two native,
        // mutually exclusive missing-file notices, which do update on each load.
        if (owner.Content is DockPanel page)
            foreach (var notice in page.Children.OfType<FrameworkElement>().Where(c => c is Border or TextBlock))
            {
                var noFile = new DataTrigger { Binding = new Binding("Visibility") { Source = notice }, Value = Visibility.Visible };
                noFile.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
                style.Triggers.Add(noFile);
            }
        version.Style = style;
        bar.Children.Add(caption);
        bar.Children.Add(version);
        edits.Collapse(title);
        edits.Collapse(commands);
        edits.Set(list, FrameworkElement.MarginProperty, new Thickness(0));

        // Keep AE's buttons, commands and current document, even when a timeline
        // click switches the selected native tab instead of a mouse click.
        foreach (var button in commands.Children.OfType<Button>().ToArray())
        {
            var command = BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path;
            if (command == "SaveActionCommand")
            {
                edits.Move(commands, footer, button, footer.Children.Count);
                edits.Bind(button, FrameworkElement.DataContextProperty, new Binding("DataContext") { Source = panel });
                edits.Bind(button, UIElement.VisibilityProperty, new Binding("IsSelected")
                {
                    Source = owner, Converter = new BooleanToVisibilityConverter(),
                });
                edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0));
                edits.Set(button, ContentControl.ContentProperty, SuperText("Save"));
                Primary(button, 30, FontWeights.Normal);
                continue;
            }
            var icon = command switch
            {
                "NewActionCommand" => MaterialIconKind.Plus,
                "DeleteActionCommand" => MaterialIconKind.DeleteOutline,
                "MoveUpActionCommand" => MaterialIconKind.ArrowUp,
                "MoveDownActionCommand" => MaterialIconKind.ArrowDown,
                "CopyActionCommand" => MaterialIconKind.ContentCopy,
                "PasteActionCommand" => MaterialIconKind.ContentPaste,
                _ => (MaterialIconKind?)null,
            };
            if (!icon.HasValue) continue;
            edits.Move(commands, actions, button, actions.Children.Count);
            SuperIcon(button, icon.Value);
        }
    }
}
