using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Material.Icons;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch3AEditorStyles
{
    private sealed partial class EditorLayout
    {
        private void TextToolBar(DockPanel panel)
        {
            var bar = panel.Children.OfType<ToolBar>().Single();
            ToolBand(bar);
            var syntax = bar.Items.OfType<ComboBox>().Single();
            Combo(syntax, 144);
            var standalone = view.GetType().FullName == TextEditor;
            _edits.Set(syntax, FrameworkElement.HeightProperty, standalone ? 28d : 26d);
            if (standalone)
            {
                _edits.Set(syntax, FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));
                _edits.Set(syntax, FrameworkElement.ToolTipProperty, Loc("Appearance.TextEditor.Syntax"));
                _edits.Set(syntax, Control.FontWeightProperty, FontWeights.Normal);
                TextEditorPresentation.Attach(panel, theme, _edits);
            }
            _edits.Set(syntax, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(panel, UIElement.ClipToBoundsProperty, true);
        }

        private void MetadataLayout(Grid wrapper, Grid grid)
        {
            var entryView = (UserControl)grid.Children[0];
            var attributeView = (UserControl)grid.Children[1];
            var entries = Card(grid, entryView, "AppearanceMetadataEntryCard", outer: true);
            var attributes = Card(grid, attributeView, "AppearanceMetadataAttributeCard");
            _edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(270));
            _edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 190d);
            _edits.Set(grid.ColumnDefinitions[1], ColumnDefinition.MinWidthProperty, 310d);
            var splitter = Split(grid, entryView, attributeView, entries, attributes);
            Workspace = new Batch2EditorStyles.Workspace(entries, splitter);

            var styles = new AnimationMetadataStyles(theme, _edits);
            var entry = (DockPanel)entryView.Content;
            var heading = entry.Children.OfType<DockPanel>().Single();
            _edits.Remove(entry, heading);
            var title = new DockPanel { Margin = new Thickness(8, 3, 8, 0), MinHeight = 28, LastChildFill = false };
            var version = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal,
                Name = "AppearanceMetadataFileVersion", Margin = new Thickness(4, 0, 0, 0),
            };
            version.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            version.SetBinding(TextBlock.TextProperty, new Binding("MetaDataFileVersion")
            {
                StringFormat = AnimationEditorStyles.Loc("MetadataFileVersion"),
            });
            var noFile = new DataTrigger { Binding = new Binding("DisplayName"), Value = "Metadata Editor" };
            noFile.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            version.Style = new Style(typeof(TextBlock)) { Triggers = { noFile } };
            DockPanel.SetDock(version, Dock.Right);
            title.Children.Add(version);
            title.Children.Add(new TextBlock
            {
                Text = AnimationEditorStyles.Loc("MetadataEntries"), FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            DockPanel.SetDock(title, Dock.Top);
            _edits.Add(entry, title, 0);
            MetadataTools(wrapper, grid, entry);
            styles.Entries(entry);

            var attribute = (Border)attributeView.Content;
            _edits.Set(attribute, Border.BorderThicknessProperty, new Thickness(0));
            _edits.Set(attribute, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(attribute, Border.PaddingProperty, new Thickness(11, 8, 4, 4));
            styles.Attributes(attribute);

            var attributesHost = new Grid();
            _edits.WrapContent(attributeView, attributesHost);
            var prompt = new TextBlock
            {
                Text = AnimationEditorStyles.Loc("MetadataSelect"), FontWeight = FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(12),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            prompt.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            var empty = new DataTrigger { Binding = new Binding("SelectedTag"), Value = null };
            empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
            prompt.Style = new Style(typeof(TextBlock))
            {
                Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) },
                Triggers = { empty },
            };
            attributesHost.Children.Add(prompt);
        }

        private void MetadataTools(Grid wrapper, Grid grid, DockPanel entry)
        {
            var files = new StackPanel
            {
                Name = "AppearanceMetadataFileTools", Orientation = Orientation.Horizontal,
                Margin = new Thickness(2, 0, 0, 6),
            };
            wrapper.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            wrapper.RowDefinitions.Add(new RowDefinition());
            _edits.Set(grid, Grid.RowProperty, 1);
            _edits.Add(wrapper, files, wrapper.Children.Count);

            var items = new StackPanel
            {
                Name = "AppearanceMetadataEntryTools", Orientation = Orientation.Horizontal,
                Margin = new Thickness(2, 0, 0, 4),
            };
            DockPanel.SetDock(items, Dock.Top);
            _edits.Add(entry, items, 1);

            // Reparent the original controls, retaining AE's command, visibility and availability bindings.
            var actions = entry.Children.OfType<Grid>().Single();
            var buttons = actions.Children.OfType<Button>().ToDictionary(b => Path(b, ButtonBase.CommandProperty)!);
            Move("OpenActionCommand", files, MaterialIconKind.FolderOpenOutline, "MetadataOpen");
            Move("SaveActionCommand", files, MaterialIconKind.ContentSaveOutline, "SuperSave");
            Move("UndoCommand", files, MaterialIconKind.UndoVariant, "SuperUndo");
            Move("RedoCommand", files, MaterialIconKind.RedoVariant, "SuperRedo");
            Move("NewActionCommand", items, MaterialIconKind.Plus, "SuperNew");
            Move("DeleteActionCommand", items, MaterialIconKind.DeleteOutline, "SuperDelete");
            Move("MoveUpActionCommand", items, MaterialIconKind.ArrowUp, "SuperUp");
            Move("MoveDownActionCommand", items, MaterialIconKind.ArrowDown, "SuperDown");
            Move("CopyActionCommand", items, MaterialIconKind.ContentCopy, "SuperCopy");
            Move("PasteActionCommand", items, MaterialIconKind.ContentPaste, "SuperPaste");

            void Move(string path, StackPanel bar, MaterialIconKind icon, string key)
            {
                if (!buttons.TryGetValue(path, out var button)) return;
                _edits.Move(actions, bar, button, bar.Children.Count);
                FlatButton(button, new Thickness(0));
                _edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
                var caption = AnimationEditorStyles.Loc(key);
                var hint = path switch
                {
                    "UndoCommand" => " (Ctrl+Z)",
                    "RedoCommand" => " (Ctrl+Y / Ctrl+Shift+Z)",
                    _ => "",
                };
                _edits.Set(button, FrameworkElement.ToolTipProperty, caption + hint);
                SetIcon(button, icon, caption);
            }
        }

        private void MusicProjectLayout(Grid grid)
        {
            var toolbar = grid.Children.OfType<DockPanel>().Single();
            // The workspace tab already follows HasUnsavedChanges.
            var dirty = toolbar.Children.OfType<TextBlock>().First();
            _edits.Remove(toolbar, dirty);
            foreach (var button in toolbar.Children.OfType<Button>())
                _edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
            DockToolBand(grid, toolbar, divider: false);
            var status = toolbar.Children.OfType<TextBlock>().Single();
            MusicText.Translate(_edits, status);
            _edits.Bind(status, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = status });
            var empty = grid.Children.OfType<TextBlock>().Single();
            Muted(empty);
            _edits.Set(empty, FrameworkElement.NameProperty, "AppearanceMusicProjectEmpty");
            _edits.Set(empty, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            _edits.Set(empty, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(empty, TextBlock.TextAlignmentProperty, TextAlignment.Center);
            _edits.SubstituteBinding(empty, TextBlock.TextProperty, MusicText.Get("Empty"));
            _edits.Set(empty, FrameworkElement.ToolTipProperty, MusicText.Get("EmptyHelp"));

            var loaded = grid.Children.OfType<Grid>().Single();
            _edits.Set(loaded, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 0));
            var cultures = loaded.Children.OfType<DockPanel>().Single();
            var music = loaded.Children.OfType<Grid>().Single();
            var cultureCard = Card(loaded, cultures, "AppearanceMusicCultures");
            var musicCard = _edits.Gate(loaded, music);
            musicCard.Name = "AppearanceMusicColumn";
            _edits.Set(cultures, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(music, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(loaded.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(380));
            _edits.Set(loaded.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 240d);
            Split(loaded, cultures, music, cultureCard, musicCard);
            var path = cultures.Children.OfType<TextBlock>().First();
            Muted(path);
            _edits.Move(cultures, toolbar, path, toolbar.Children.IndexOf(status));
            _edits.Set(path, DockPanel.DockProperty, Dock.Right);
            _edits.Set(path, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(path, FrameworkElement.MarginProperty, new Thickness(10, 0, 8, 0));
            _edits.Set(path, FrameworkElement.MaxWidthProperty, 340d);
            _edits.Bind(path, FrameworkElement.ToolTipProperty, new Binding("FilePathText"));
            FormatHeading(cultures.Children.OfType<TextBlock>().Single(), inspector: true);
            Footer(cultures.Children.OfType<StackPanel>().Single());
            var cultureTable = cultures.Children.OfType<DataGrid>().Single();
            _edits.Set(cultureTable.Columns[^1], DataGridColumn.MinWidthProperty, 106d);
            MusicTable(cultureTable);

            var details = music.Children.OfType<TabControl>().Single();
            _edits.RegularHeadings(Nodes(details));
            foreach (var text in Nodes(details).OfType<TextBlock>())
                if (Path(text, TextBlock.TextProperty) is "SelectedEvent.Title" or "SelectedEvent.Note")
                    MusicText.Translate(_edits, text);
            _edits.Set(details, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(details, FrameworkElement.HeightProperty, double.NaN);
            var detailCard = Card(music, details, "AppearanceMusicEventDetails");
            MirrorVisibility(detailCard, details);
            var eventList = music.Children.OfType<DockPanel>().Single();
            var eventCard = Card(music, eventList, "AppearanceMusicEventList");
            FormatHeading(eventList.Children.OfType<TextBlock>().Single(), inspector: true);
            MusicTable(eventList.Children.OfType<DataGrid>().Single());
            var divider = Split(music, eventList, details, eventCard, detailCard, rows: true, autoGutter: true);
            _edits.Bind(music.RowDefinitions[2], RowDefinition.HeightProperty, new Binding(nameof(UIElement.Visibility))
            {
                Source = details, Converter = DetailRowLength.Instance, ConverterParameter = new GridLength(1.3, GridUnitType.Star),
            });
            _edits.Bind(divider, UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = details });
            var player = music.Children.OfType<UserControl>().Single();
            _edits.Set(player, Grid.RowProperty, 3);
            _edits.Set(player, FrameworkElement.MarginProperty, new Thickness(0));
            var engine = Card(music, player, "AppearanceMusicEngine");
            engine.Margin = new Thickness(0, 7, 0, 0);
            MirrorVisibility(engine, player);
            _edits.Bind(player, FrameworkElement.HeightProperty, new Binding("DataContext.AudioWaveformBaseImageSource")
            {
                Source = player, Converter = AudioPlayerHeight.Instance, Mode = BindingMode.OneWay,
            });
            Transport(player);
            StyleMusicContent(loaded);
        }

        private void MusicTable(DataGrid table)
        {
            _edits.Set(table, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            foreach (var column in table.Columns.OfType<DataGridTextColumn>())
            {
                var cell = new Style(typeof(TextBlock), column.ElementStyle);
                cell.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,
                    new Binding(nameof(TextBlock.Text)) { RelativeSource = RelativeSource.Self }));
                _edits.OverrideResourceValue(column, DataGridBoundColumn.ElementStyleProperty, cell);
                if (column.Binding is not Binding original ||
                    original.Path.Path is not ("Summary" or "Title" or "EventText" or "AudioSummary"))
                    continue;
                DisplayColumn(column, MusicText.Display(original.Path.Path));
            }
        }

        private void DisplayColumn(DataGridTextColumn column, Binding display)
        {
            var original = column.Binding;
            _edits.OnRestore(() =>
            {
                if (column.Binding == display)
                    column.Binding = original;
            });
            column.Binding = display;
        }

        private TextBlock? WorkspaceCaption()
        {
            for (var parent = VisualTreeHelper.GetParent(view); parent != null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (parent is not TabControl tabs || tabs.ItemContainerGenerator.ContainerFromItem(view.DataContext) is not TabItem tab)
                    continue;
                return EditorSurfaceStyles.Descendants(tab).OfType<TextBlock>().FirstOrDefault(t =>
                    ReferenceEquals(t.DataContext, view.DataContext) && Path(t, TextBlock.TextProperty) == "DisplayName");
            }
            return null;
        }

        private void ExportLayout(Grid form)
        {
            static string Text(string key) => Loc("Appearance.BatchExport." + key);
            if (WorkspaceCaption() is { } caption)
                _edits.SubstituteBinding(caption, TextBlock.TextProperty, Text("Title"));

            _edits.Set(form, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(form.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
            var pack = form.Children.OfType<GroupBox>().Single();
            var card = Card(form, pack, "AppearanceBatchExportForm");
            card.Padding = new Thickness(6);
            _edits.OverrideResourceValue(pack, Control.TemplateProperty, theme.DocumentTemplate("BatchExportGroup"));
            _edits.Set(pack, HeaderedContentControl.HeaderProperty, Text("Sources"));
            _edits.Set(pack, FrameworkElement.MarginProperty, new Thickness(0));
            var list = (ListView)pack.Content;
            Selection(list, itemTemplate: theme.DocumentTemplate("DocumentListRow"));
            _edits.Set(list, FrameworkElement.MarginProperty, new Thickness(0));

            var footer = new Grid
            {
                ColumnDefinitions = { new() { Width = GridLength.Auto }, new(), new() { Width = GridLength.Auto } },
            };
            Grid.SetRow(footer, 1);
            _edits.Add(form, footer, form.Children.Count);
            var actionBar = Card(form, footer, "AppearanceBatchExportActions");
            actionBar.Margin = new Thickness(0, 8, 0, 0);
            actionBar.Padding = new Thickness(12, 8, 12, 8);

            var format = form.Children.OfType<DockPanel>().Single();
            _edits.Move(form, footer, format, 0);
            _edits.Set(format, DockPanel.LastChildFillProperty, false);
            _edits.Set(format, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(format, FrameworkElement.MarginProperty, new Thickness(0));
            var label = format.Children.OfType<Label>().Single();
            _edits.Set(label, ContentControl.ContentProperty, Text("Format"));
            _edits.Set(label, Control.PaddingProperty, new Thickness(0));
            _edits.OverrideResourceValue(label, Control.TemplateProperty, theme.DocumentTemplate("DocumentPlainLabel"));
            _edits.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            var versions = format.Children.OfType<ComboBox>().Single();
            Combo(versions, 104);
            _edits.Set(versions, FrameworkElement.HeightProperty, 30d);
            _edits.Set(versions, ItemsControl.ItemStringFormatProperty, Text("Version"));

            var apply = form.Children.OfType<Button>().Single();
            _edits.Move(form, footer, apply, 1);
            _edits.Set(apply, Grid.ColumnProperty, 2);
            _edits.Set(apply, ContentControl.ContentProperty, Text("Apply"));
            new AnimationEditorForms(theme, _edits).Primary(apply, 30, FontWeights.Normal);
            _edits.Set(apply, FrameworkElement.MinWidthProperty, 104d);
            _edits.Set(apply, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(apply, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var note = form.Children.OfType<TextBlock>().Single();
            _edits.Move(form, footer, note, 2);
            _edits.Set(note, Grid.ColumnProperty, 1);
            _edits.Set(note, TextBlock.TextProperty, Text("Destination"));
            Muted(note);
            _edits.Set(note, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            _edits.Set(note, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(note, FrameworkElement.MarginProperty, new Thickness(12, 0, 12, 0));
            _edits.Set(note, TextBlock.FontWeightProperty, FontWeights.Normal);
            _edits.Set(note, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        }

        private void DockToolBand(Grid parent, DockPanel original, bool divider = true)
        {
            var band = new ToolBar();
            DockPanel.SetDock(band, Dock.Left);
            _edits.Add(original, band, 0);
            foreach (var button in original.Children.OfType<Button>().ToArray())
            {
                _edits.Remove(original, button);
                _edits.InsertItem(band, button, band.Items.Count);
            }
            _edits.Set(original, FrameworkElement.MarginProperty, new Thickness(0));
            ToolBand(band);
            if (divider)
                BandFrame(parent, original);
            foreach (var status in original.Children.OfType<TextBlock>())
            {
                Muted(status);
                _edits.Set(status, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            }
        }

        private void Section(GroupBox group)
        {
            _edits.OverrideResourceValue(group, Control.TemplateProperty, theme.VisualTemplate("VisualGroup"));
            _edits.Set(group, FrameworkElement.MarginProperty, new Thickness(0));
            if (group.Header is string header)
                _edits.Set(group, HeaderedContentControl.HeaderProperty, Caption(header));
        }

        private void AddHeading(DockPanel target, string title)
        {
            var text = new TextBlock { Text = Caption(title) };
            DockPanel.SetDock(text, Dock.Top);
            _edits.Add(target, text, 0);
            FormatHeading(text);
        }

        private void FormatHeading(TextBlock title, bool inspector = false)
        {
            _edits.Set(title, FrameworkElement.HeightProperty, 28d);
            _edits.Set(title, FrameworkElement.MarginProperty, new Thickness(9, 0, 7, 0));
            _edits.Set(title, TextBlock.FontWeightProperty, inspector ? FontWeights.Normal : FontWeights.SemiBold);
            _edits.Set(title, TextBlock.FontSizeProperty, 12d);
            _edits.Set(title, TextBlock.PaddingProperty, new Thickness(0, 6, 0, 0));
            _edits.Set(title, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        }

        private void Footer(StackPanel actions)
        {
            _edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(7, 5, 7, 6));
            foreach (var button in actions.Children.OfType<Button>())
                _edits.Set(button, FrameworkElement.MinHeightProperty, 25d);
        }

        private static void MirrorVisibility(Border card, UIElement element) =>
            card.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = element });

        private void Muted(TextBlock text)
        {
            _edits.Set(text, UIElement.OpacityProperty, 1d);
            _edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Muted");
        }

        private sealed class DetailRowLength : IValueConverter
        {
            internal static readonly DetailRowLength Instance = new();
            public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                value is Visibility.Visible ? parameter : new GridLength(0);
            public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => Binding.DoNothing;
        }
    }
}
