using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Appearance.Theme;
using Material.Icons;
using AvalonEditor = ICSharpCode.AvalonEdit.TextEditor;
using static Editors.Appearance.Theme.AnimationPackDisplay;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch3AEditorStyles
{
    private sealed partial class EditorLayout
    {
        private void AnimationPackLayout(Grid grid)
        {
            var display = new AnimationPackDisplay();
            if (WorkspaceCaption() is { } caption)
                _edits.Rebind(caption, TextBlock.TextProperty, new Binding("DisplayName")
                {
                    Mode = BindingMode.OneWay, Converter = display, ConverterParameter = "Caption",
                });

            var menuPanel = grid.Children.OfType<DockPanel>().Single();
            var menu = menuPanel.Children.OfType<Menu>().Single();
            MenuBar(menu);
            _edits.Set(menuPanel, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 6));
            var file = menu.Items.OfType<MenuItem>().Single();
            _edits.Set(file, HeaderedItemsControl.HeaderProperty, Label("File"));
            PackMenuLabels(file);

            var left = grid.Children.OfType<Grid>().Single();
            var text = grid.Children.OfType<UserControl>().Single();
            var files = Card(grid, left, "AppearanceAnimationPackFiles");
            var document = Card(grid, text, "AppearanceAnimationPackDocument");
            _edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 210d);
            _edits.Set(grid.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 200d);
            Split(grid, left, text, files, document);

            var list = left.Children.OfType<ListView>().Single();
            PackSearch(left, list);
            Selection(list, itemTemplate: theme.DocumentTemplate("DocumentListRow"));
            _edits.Set(list, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            _edits.Set(list, ItemsControl.ItemTemplateProperty, theme.DocumentDataTemplate("AnimationPackFile"));
            if (list.ContextMenu != null)
            {
                PackMenuLabels(list.ContextMenu);
                EditorContextMenus.RequireListRow(list, _edits);
            }

            var panel = (DockPanel)text.Content;
            TextToolBar(panel);
            PackCode(panel.Children.OfType<Grid>().Single());
            var hint = new TextBlock
            {
                Name = "AppearanceAnimationPackHint", HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
                FontWeight = FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
                IsHitTestVisible = false, Margin = new Thickness(16),
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            Grid.SetRow(hint, Grid.GetRow(document));
            Grid.SetColumn(hint, Grid.GetColumn(document));
            _edits.Add(grid, hint, grid.Children.Count);
            hint.SetBinding(TextBlock.TextProperty, SelectedFile("Hint"));
            _edits.Bind(text, UIElement.VisibilityProperty, SelectedFile("Editor"));

            // The text editor has a separate data context. The pack's selection
            // remains authoritative even if AE rejects a change of file.
            Binding SelectedFile(string part) => new("DataContext.AnimationPackItems.SelectedItem")
            {
                Source = view, Mode = BindingMode.OneWay, Converter = display, ConverterParameter = part,
            };
        }

        private void PackMenuLabels(ItemsControl menu)
        {
            foreach (var item in menu.Items.OfType<MenuItem>())
            {
                var key = Path(item, MenuItem.CommandProperty) switch
                {
                    "OpenActionCommand" => "Open",
                    "SaveActionCommand" => "Save",
                    "UndoCommand" => "Undo",
                    "RedoCommand" => "Redo",
                    "CreateEmptyWarhammer3AnimSetFileActionCommand" => "NewSet",
                    "ExportAnimationSlotsWh3ActionCommand" => "ExportWh3",
                    "ExportAnimationSlotsWh2ActionCommand" => "ExportWh2",
                    "RenameActionCommand" => "Rename",
                    "RemoveActionCommand" => "Remove",
                    "CopyFullPathActionCommand" => "CopyPath",
                    _ => null,
                };
                if (key != null)
                    _edits.Set(item, HeaderedItemsControl.HeaderProperty, Label(key));
            }
        }

        private void PackSearch(Grid left, ListView list)
        {
            var search = left.Children.OfType<TextBox>().Single();
            var header = new DockPanel();
            _edits.Add(left, header, 0);
            var title = new TextBlock { Text = Label("Files") };
            FormatHeading(title, inspector: true);
            var count = new TextBlock
            {
                Name = "AppearanceAnimationPackCount", FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0),
            };
            count.SetBinding(TextBlock.TextProperty, new Binding("Items.Count") { Source = list });
            count.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            var row = new DockPanel();
            DockPanel.SetDock(count, Dock.Right);
            row.Children.Add(count);
            row.Children.Add(title);
            DockPanel.SetDock(row, Dock.Top);
            header.Children.Add(row);

            var box = new Grid { Margin = new Thickness(8, 3, 8, 6) };
            header.Children.Add(box);
            _edits.Move(left, box, search, 0);
            _edits.Set(search, FrameworkElement.MinHeightProperty, 28d);
            _edits.Set(search, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _edits.Set(search, FrameworkElement.TagProperty, Label("Search"));
            if (search.Style is { } filterStyle)
                _edits.OverrideResourceValue(search, FrameworkElement.StyleProperty,
                    theme.ExtendLocalTextBox(filterStyle, animationFilter: true));
            _edits.Set(search, Control.PaddingProperty, new Thickness(25, 0, 27, 0));
            _edits.Set(search, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            _edits.UseTemplateValidation(search);
            var glass = KitbashStyles.Icon(MaterialIconKind.Magnify, 15);
            glass.HorizontalAlignment = HorizontalAlignment.Left;
            glass.Margin = new Thickness(6, 0, 0, 0);
            glass.SetResourceReference(Control.ForegroundProperty, "Appearance.Muted");
            box.Children.Add(glass);
            var clear = new Button
            {
                Name = "AppearanceAnimationPackClear", Template = theme.WorkspaceTemplate("PackClear"),
                ToolTip = Label("Clear"), HorizontalAlignment = HorizontalAlignment.Right,
                Width = 22, Height = 22, MinWidth = 0, MinHeight = 0, Margin = new Thickness(0, 0, 3, 0),
                FocusVisualStyle = theme.KeyboardFocusVisual,
            };
            AutomationProperties.SetName(clear, Label("Clear"));
            clear.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(TextBox.Text))
            {
                Source = search, Converter = new PackTreeLayout.ClearVisibility(),
            });
            clear.Click += (_, _) =>
            {
                search.SetCurrentValue(TextBox.TextProperty, "");
                search.Focus();
            };
            box.Children.Add(clear);
        }

        private void PackApplyButton(Button button)
        {
            FlatButton(button, new Thickness(7, 0, 8, 0));
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(KitbashStyles.Icon(MaterialIconKind.Check, 16));
            content.Children.Add(new TextBlock
            {
                Text = Label("Apply"), FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0),
            });
            _edits.Set(button, ContentControl.ContentProperty, content);
            _edits.Set(button, FrameworkElement.ToolTipProperty, Label("ApplyHelp"));
            _edits.Set(button, AutomationProperties.NameProperty, Label("Apply"));
        }

        private void PackCode(Grid area)
        {
            var editor = area.Children.OfType<AvalonEditor>().Single();
            EditorContextMenus.TextArea(editor.TextArea, _edits);
            _edits.Set(area, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            var inset = _edits.Gate(area, editor);
            inset.SetResourceReference(Border.BackgroundProperty, "Appearance.Code.Background");
            inset.CornerRadius = new CornerRadius(6);
            inset.Padding = new Thickness(10, 9, 6, 9);
            _edits.Set(editor, Control.BorderThicknessProperty, new Thickness(0));
            _edits.Set(editor, Control.FontWeightProperty, FontWeights.Normal);
            _edits.Set(editor, Control.FontSizeProperty, 15d);
        }
    }
}
