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
        private void TextToolBar(DockPanel panel)
        {
            var bar = panel.Children.OfType<ToolBar>().Single();
            BandFrame(panel, bar);
            ToolBand(bar);
            var syntax = bar.Items.OfType<ComboBox>().Single();
            Combo(syntax, 144);
            _edits.Set(syntax, FrameworkElement.HeightProperty, 26d);
            _edits.Set(syntax, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(panel, UIElement.ClipToBoundsProperty, true);
        }

        private void AnimationPackLayout(Grid grid)
        {
            var menuPanel = grid.Children.OfType<DockPanel>().Single();
            MenuBar(menuPanel.Children.OfType<Menu>().Single());
            BandFrame(grid, menuPanel);

            var left = grid.Children.OfType<Grid>().Single();
            var text = grid.Children.OfType<UserControl>().Single();
            var files = Card(grid, left, "AppearanceAnimationPackFiles");
            var document = Card(grid, text, "AppearanceAnimationPackDocument");
            _edits.Set(files, FrameworkElement.MarginProperty, new Thickness(7, 7, 0, 7));
            _edits.Set(document, FrameworkElement.MarginProperty, new Thickness(0, 7, 7, 7));
            _edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 210d);
            _edits.Set(grid.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 200d);
            Split(grid, left, text, files, document);

            var search = left.Children.OfType<TextBox>().Single();
            var list = left.Children.OfType<ListView>().Single();
            var heading = new DockPanel { LastChildFill = true };
            Grid.SetRow(heading, 0);
            _edits.Add(left, heading, 0);
            AddHeading(heading, Loc("AnimationPack.Menu.File").TrimStart('_'));
            _edits.Move(left, heading, search, heading.Children.Count);
            _edits.Set(search, FrameworkElement.MarginProperty, new Thickness(8, 7, 8, 6));
            _edits.Set(search, FrameworkElement.MinHeightProperty, 28d);
            _edits.Set(search, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            if (search.Style is { } filterStyle)
                _edits.OverrideResourceValue(search, FrameworkElement.StyleProperty,
                    theme.ExtendLocalTextBox(filterStyle, animationFilter: true));
            _edits.UseTemplateValidation(search);
            Selection(list, unknownFiles: true);
            TextToolBar((DockPanel)text.Content);
        }

        private void MetadataLayout(Grid grid)
        {
            var entryView = (UserControl)grid.Children[0];
            var attributeView = (UserControl)grid.Children[1];
            var entries = Card(grid, entryView, "AppearanceMetadataEntryCard", outer: true);
            var attributes = Card(grid, attributeView, "AppearanceMetadataAttributeCard");
            _edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(270));
            _edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 190d);
            var splitter = Split(grid, entryView, attributeView, entries, attributes);
            Workspace = new Batch2EditorStyles.Workspace(entries, splitter);

            var styles = new AnimationMetadataStyles(theme, _edits);
            var entry = (DockPanel)entryView.Content;
            var heading = entry.Children.OfType<DockPanel>().Single();
            _edits.Set(heading, FrameworkElement.HeightProperty, 28d);
            _edits.Set(heading, FrameworkElement.MarginProperty, new Thickness(10, 0, 8, 0));
            foreach (var text in heading.Children.OfType<TextBlock>())
            {
                if (!BindingOperations.IsDataBound(text, TextBlock.TextProperty))
                    _edits.Set(text, TextBlock.TextProperty, text.Text.TrimEnd(':', '：'));
                _edits.Set(text, TextBlock.FontSizeProperty, 12d);
                _edits.Set(text, TextBlock.FontWeightProperty, FontWeights.SemiBold);
                _edits.Set(text, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            }
            var line = Rule();
            DockPanel.SetDock(line, Dock.Top);
            _edits.Add(entry, line, 1);

            styles.Entries(entry);
            var actions = entry.Children.OfType<Grid>().Single();
            _edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(4, 3, 4, 9));
            foreach (var button in actions.Children.OfType<Button>())
            {
                var margin = new Thickness(4, 4, 4, 0);
                if (Path(button, ButtonBase.CommandProperty) == "SaveActionCommand")
                {
                    new AnimationEditorForms(theme, _edits).Primary(button, 30);
                    margin.Top = 8;
                }
                else
                    _edits.Set(button, FrameworkElement.MinHeightProperty, 26d);
                _edits.Set(button, FrameworkElement.MarginProperty, margin);
            }

            var attribute = (Border)attributeView.Content;
            _edits.Set(attribute, Border.BorderThicknessProperty, new Thickness(0));
            _edits.Set(attribute, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(attribute, Border.PaddingProperty, new Thickness(11, 7, 4, 4));
            styles.Attributes(attribute);
            if (attribute.Child is Grid { Children: [StackPanel { Children: [TextBlock description, ..] }, ..] })
                _edits.Set(description, TextBlock.TextProperty, Caption(description.Text));
        }

        private void CampaignLayout(Grid grid)
        {
            var bar = grid.Children.OfType<ToolBar>().Single();
            BandFrame(grid, bar);
            ToolBand(bar);
            var readout = bar.Items.OfType<StackPanel>().Single();
            _edits.Set(readout, StackPanel.OrientationProperty, Orientation.Horizontal);
            _edits.Set(readout, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            foreach (var row in readout.Children.OfType<StackPanel>())
            {
                _edits.Set(row, FrameworkElement.MaxWidthProperty, 235d);
                _edits.Set(row, FrameworkElement.MarginProperty, new Thickness(4, 0, 10, 0));
                foreach (var text in row.Children.OfType<TextBlock>())
                    Muted(text);
            }
            var warning = grid.Children.OfType<Border>().First(item => item.Child is TextBlock);
            _edits.Set(warning, UIElement.SnapsToDevicePixelsProperty, true);
            _edits.Resource(warning, Border.BackgroundProperty, "Appearance.Surface.Control");
            _edits.Resource((TextBlock)warning.Child, TextBlock.ForegroundProperty, "Appearance.Warning");

            var body = grid.Children.OfType<Grid>().Single();
            var statuses = body.Children.OfType<DockPanel>().Single();
            var right = body.Children.OfType<Grid>().Single();
            var leftCard = Card(body, statuses, "AppearanceCampaignStatuses");
            var rightCard = Card(body, right, "AppearanceCampaignSections");
            _edits.Set(leftCard, FrameworkElement.MarginProperty, new Thickness(7, 7, 0, 7));
            _edits.Set(rightCard, FrameworkElement.MarginProperty, new Thickness(0, 7, 7, 7));
            Split(body, statuses, right, leftCard, rightCard);
            var statusHead = statuses.Children.OfType<TextBlock>().First();
            FormatHeading(statusHead);
            var hint = statuses.Children.OfType<TextBlock>().Last();
            Muted(hint);
            _edits.Set(hint, FrameworkElement.MarginProperty, new Thickness(10, 5, 10, 7));
            Footer(statuses.Children.OfType<StackPanel>().Single());
            Selection(statuses.Children.OfType<ListBox>().Single());

            foreach (var scroll in right.Children.OfType<ScrollViewer>())
            {
                Scroll(scroll, new Thickness(7, 7, 13, 0));
                var sections = (StackPanel)scroll.Content;
                foreach (var group in sections.Children.OfType<GroupBox>().ToArray())
                {
                    var card = Card(sections, group, "AppearanceCampaignSection");
                    card.Margin = new Thickness(0, 0, 0, 7);
                    Section(group);
                    var content = (DockPanel)group.Content;
                    Footer(content.Children.OfType<StackPanel>().Single());
                    Table(content.Children.OfType<DataGrid>().Single());
                }
            }
        }

        private void MusicProjectLayout(Grid grid)
        {
            DockToolBand(grid, grid.Children.OfType<DockPanel>().Single());
            var empty = grid.Children.OfType<TextBlock>().Single();
            Muted(empty);
            _edits.Set(empty, FrameworkElement.MarginProperty, new Thickness(14, 11, 14, 11));
            var emptyCard = Card(grid, empty, "AppearanceMusicProjectEmpty");
            emptyCard.Margin = new Thickness(8);
            emptyCard.VerticalAlignment = VerticalAlignment.Top;
            MirrorVisibility(emptyCard, empty);

            var loaded = grid.Children.OfType<Grid>().Single();
            _edits.Set(loaded, FrameworkElement.MarginProperty, new Thickness(7));
            var cultures = loaded.Children.OfType<DockPanel>().Single();
            var music = loaded.Children.OfType<Grid>().Single();
            var cultureCard = Card(loaded, cultures, "AppearanceMusicCultures");
            var musicCard = Card(loaded, music, "AppearanceMusicEvents");
            _edits.Set(cultures, FrameworkElement.MarginProperty, new Thickness(8));
            _edits.Set(music, FrameworkElement.MarginProperty, new Thickness(7));
            _edits.Set(loaded.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(360));
            _edits.Set(loaded.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 240d);
            Split(loaded, cultures, music, cultureCard, musicCard);
            var path = cultures.Children.OfType<TextBlock>().First();
            Muted(path);
            var title = cultures.Children.OfType<TextBlock>().Last();
            FormatHeading(title);
            Footer(cultures.Children.OfType<StackPanel>().Single());
            var cultureTable = cultures.Children.OfType<DataGrid>().Single();
            _edits.Set(cultureTable.Columns[^1], DataGridColumn.WidthProperty, new DataGridLength(85));

            var details = music.Children.OfType<TabControl>().Single();
            _edits.Set(details, FrameworkElement.HeightProperty, double.NaN);
            var detailCard = Card(music, details, "AppearanceMusicEventDetails");
            MirrorVisibility(detailCard, details);
            var eventList = music.Children.OfType<DockPanel>().Single();
            var eventCard = Card(music, eventList, "AppearanceMusicEventList");
            FormatHeading(eventList.Children.OfType<TextBlock>().Single());
            var divider = Split(music, eventList, details, eventCard, detailCard, rows: true);
            _edits.Bind(music.RowDefinitions[2], RowDefinition.HeightProperty, new Binding(nameof(UIElement.Visibility))
            {
                Source = details, Converter = DetailRowLength.Instance, ConverterParameter = new GridLength(1.3, GridUnitType.Star),
            });
            _edits.Bind(divider, UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = details });
            var player = music.Children.OfType<UserControl>().Single();
            _edits.Set(player, Grid.RowProperty, 3);
            Transport(player);
            StyleMusicContent(loaded);
        }

        private void MusicDatLayout(Grid grid)
        {
            DockToolBand(grid, grid.Children.OfType<DockPanel>().Single());
            var body = grid.Children.OfType<Grid>().Single();
            _edits.Set(body, FrameworkElement.MarginProperty, new Thickness(7));
            var left = body.Children.OfType<Grid>().Single();
            var code = body.Children.OfType<DockPanel>().Single();
            var right = Card(body, code, "AppearanceMusicDatCode");
            // The left layout holds two independent cards. Its transparent border supplies gutter geometry.
            var leftEdge = _edits.Gate(body, left);
            _edits.Set(left, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(code, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(body.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(345));
            Split(body, left, code, leftEdge, right);
            var functions = left.Children.OfType<DockPanel>().Single();
            var tabs = left.Children.OfType<TabControl>().Single();
            var top = Card(left, functions, "AppearanceMusicDatFunctions");
            var bottom = Card(left, tabs, "AppearanceMusicDatTables");
            _edits.Set(tabs, FrameworkElement.MarginProperty, new Thickness(0));
            Split(left, functions, tabs, top, bottom, rows: true);
            FormatHeading(functions.Children.OfType<TextBlock>().Single());
            FormatHeading(code.Children.OfType<TextBlock>().Single());
            StyleMusicContent(body);
            foreach (var tab in Nodes(code).OfType<TabItem>())
                if (tab.Content is DockPanel panel)
                {
                    _edits.Set(panel, FrameworkElement.MarginProperty, new Thickness(8, 2, 8, 8));
                    Muted(panel.Children.OfType<TextBlock>().Single());
                }
        }

        private void ExportLayout(Grid form)
        {
            _edits.Set(form, FrameworkElement.MarginProperty, new Thickness(16));
            _edits.Set(form.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
            var pack = form.Children.OfType<GroupBox>().Single();
            var card = Card(form, pack, "AppearanceBatchExportForm");
            card.Padding = new Thickness(8, 0, 8, 8);
            Section(pack);
            var list = (ListView)pack.Content;
            Selection(list, well: true);
            _edits.Set(list, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));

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
            if (label.Content is string title)
                _edits.Set(label, ContentControl.ContentProperty, Caption(title));
            _edits.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            Combo(format.Children.OfType<ComboBox>().Single(), 196);

            var apply = form.Children.OfType<Button>().Single();
            _edits.Move(form, footer, apply, 1);
            _edits.Set(apply, Grid.ColumnProperty, 2);
            new AnimationEditorForms(theme, _edits).Primary(apply, 30);
            _edits.Set(apply, FrameworkElement.MinWidthProperty, 104d);
            _edits.Set(apply, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(apply, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var note = form.Children.OfType<TextBlock>().Single();
            _edits.Move(form, footer, note, 2);
            _edits.Set(note, Grid.ColumnProperty, 1);
            Muted(note);
            _edits.Set(note, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            _edits.Set(note, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(note, FrameworkElement.MarginProperty, new Thickness(16, 0, 12, 0));
            _edits.Set(note, TextBlock.FontWeightProperty, FontWeights.Normal);
            _edits.Set(note, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        }

        private void DockToolBand(Grid parent, DockPanel original)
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

        private void FormatHeading(TextBlock title)
        {
            _edits.Set(title, FrameworkElement.HeightProperty, 28d);
            _edits.Set(title, FrameworkElement.MarginProperty, new Thickness(9, 0, 7, 0));
            _edits.Set(title, TextBlock.FontWeightProperty, FontWeights.SemiBold);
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
