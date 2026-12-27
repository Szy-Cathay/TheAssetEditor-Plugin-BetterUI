using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Material.Icons;
using Material.Icons.WPF;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch3AEditorStyles
{
    private sealed partial class EditorLayout
    {
        private void AudioEditorLayout(Grid grid)
        {
            var menuPanel = grid.Children.OfType<Grid>().First();
            var menu = menuPanel.Children.OfType<Menu>().Single();
            MenuBar(menu);
            _edits.Set(menu, FrameworkElement.NameProperty, "AppearanceAudioMenuBar");
            _edits.Set(menu, FrameworkElement.HeightProperty, 32d);
            _edits.Set(menu, Control.PaddingProperty, new Thickness(0, 3, 0, 3));
            foreach (var header in menu.Items.OfType<MenuItem>())
                _edits.Set(header, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Collapse(grid.Children.OfType<Border>().Single());

            var body = grid.Children.OfType<Grid>().Last();
            var left = body.Children.OfType<Grid>().First();
            var right = body.Children.OfType<Grid>().Last();
            // The splitter needs a size anchor, but the three cards need no outer chrome.
            var column = _edits.Gate(body, left);
            column.Name = "AppearanceAudioEditorColumn";
            var editorCard = Card(body, right, "AppearanceAudioEditorWorkspace");
            _edits.Set(body.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 340d);
            Split(body, left, right, column, editorCard);
            AddAudioProjectHint(right);

            var stack = left.Children.OfType<Grid>().Single();
            var sections = stack.Children.OfType<UserControl>().ToArray();
            var project = Card(stack, sections[0], "AppearanceAudioProjectExplorer");
            var files = Card(stack, sections[1], "AppearanceAudioFilesExplorer");
            var engine = Card(stack, sections[2], "AppearanceAudioEngine");
            Split(stack, sections[0], sections[1], project, files, rows: true);
            Split(stack, sections[1], sections[2], files, engine, rows: true);
            _edits.Set(stack.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(1.35, GridUnitType.Star));
            ArrangeAudioFilters(sections[0]);
            ArrangeAudioActions(sections[1], inset: 8);
            Transport(sections[2]);
            var playerRow = stack.RowDefinitions[Grid.GetRow(sections[2])];
            _edits.Set(playerRow, RowDefinition.MinHeightProperty, 78d);
            _edits.Bind(playerRow, RowDefinition.HeightProperty, new Binding("DataContext.AudioWaveformBaseImageSource")
            {
                Source = sections[2], Converter = AudioPlayerHeight.Instance, Mode = BindingMode.OneWay,
            });

            foreach (var element in Nodes(body).ToArray())
            {
                switch (element)
                {
                    case TreeView tree: Selection(tree); break;
                    case DataGrid table:
                        Table(table);
                        if (table.Name == "AudioProjectEditorDataGrid")
                            EditorContextMenus.AudioRows(table, _edits);
                        break;
                    case ListBox list: Selection(list); break;
                    case ComboBox combo: Combo(combo); break;
                    case TextBox { Name: "FilterTextBoxItem" } search:
                        AudioSearch(search);
                        break;
                    case TextBox text when !text.IsReadOnly:
                        _edits.OverrideResourceValue(text, Control.TemplateProperty, theme.Template("TextChrome"));
                        _edits.Set(text, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                        break;
                    case CheckBox check: FilterCheck(check); break;
                    case Label name when Path(name, ContentControl.ContentProperty) is "AudioFilesExplorerLabel" or "AudioProjectExplorerLabel":
                        LabelHeading(name);
                        _edits.OverrideResourceValue(name, Control.TemplateProperty, theme.DocumentTemplate("AudioHeading"));
                        break;
                    case Label name when Path(name, ContentControl.ContentProperty) is "EditorLabel" or "ViewerLabel":
                        LabelHeading(name);
                        break;
                }
            }
        }

        private void AddAudioProjectHint(Grid right)
        {
            var hint = new TextBlock
            {
                Name = "AppearanceAudioEmptyHint",
                Text = string.Format(Loc("Appearance.Audio.Empty"), Loc("AudioEditor.Menu.File")),
                TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false, FontWeight = FontWeights.Normal, Margin = new Thickness(16),
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            Grid.SetRowSpan(hint, right.RowDefinitions.Count);
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            var empty = new DataTrigger { Binding = new Binding("IsAudioProjectLoaded"), Value = false };
            empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
            style.Triggers.Add(empty);
            hint.Style = style;
            _edits.Add(right, hint, right.Children.Count);
        }

        private void ArrangeAudioFilters(UserControl pane)
        {
            var checks = Nodes(pane).OfType<CheckBox>().ToArray();
            var general = (Grid)checks[0].Parent;
            var filters = (Grid)general.Parent;
            var combos = filters.Children.OfType<Grid>().Single(group => group.Children.OfType<ComboBox>().Any());
            _edits.Set(filters, FrameworkElement.MarginProperty, new Thickness(8, 6, 8, 0));
            _edits.Set(general, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(combos, FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));
            foreach (var label in general.Children.OfType<Label>().Concat(combos.Children.OfType<Label>()))
            {
                _edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
                _edits.Set(label, Control.PaddingProperty, new Thickness(0));
                _edits.Set(label, Control.FontWeightProperty, FontWeights.Normal);
            }

            var wrapped = new WrapPanel();
            Grid.SetRow(wrapped, 1);
            Grid.SetColumnSpan(wrapped, general.ColumnDefinitions.Count);
            _edits.Add(general, wrapped, general.Children.Count);
            foreach (var column in general.ColumnDefinitions.Concat(combos.ColumnDefinitions))
                _edits.Set(column, ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            foreach (var check in checks)
            {
                _edits.Move(general, wrapped, check, wrapped.Children.Count);
                _edits.Set(check, FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            }
            foreach (var combo in combos.Children.OfType<ComboBox>().ToArray())
            {
                int col = Grid.GetColumn(combo);
                _edits.Set(combo, FrameworkElement.WidthProperty, double.NaN);
                _edits.Set(combo, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                _edits.Set(combo, FrameworkElement.MarginProperty,
                    col == 0 ? new Thickness(0, 0, 3, 0) : new Thickness(3, 0, 0, 0));
                // Keep the two prompts distinct even at the minimum column width.
                var prompt = new TextBlock
                {
                    Text = Loc(col == 0 ? "Appearance.Audio.EventType" : "Appearance.Audio.EventProfile"),
                    IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7 + combo.Margin.Left, 0, 28, 0),
                };
                prompt.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
                var style = new Style(typeof(TextBlock));
                style.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
                var blank = new DataTrigger { Binding = new Binding(nameof(ComboBox.SelectedIndex)) { Source = combo }, Value = -1 };
                blank.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
                style.Triggers.Add(blank);
                prompt.Style = style;
                Grid.SetColumn(prompt, col);
                Grid.SetRow(prompt, Grid.GetRow(combo));
                _edits.Add(combos, prompt, combos.Children.Count);
            }
            ArrangeAudioActions(pane, inset: 0);
        }

        private void ArrangeAudioActions(UserControl pane, double inset)
        {
            var toggle = Nodes(pane).OfType<Button>().Single(button =>
                Path(button, ButtonBase.CommandProperty) == "CollapseOrExpandTreeCommand");
            var actions = (Grid)toggle.Parent;
            var wrap = new WrapPanel { Margin = new Thickness(inset, 6, inset - 5, 0) };
            Grid.SetRow(wrap, Grid.GetRow(actions));
            _edits.Replace((Grid)actions.Parent, actions, wrap);
            foreach (var button in actions.Children.OfType<Button>().ToArray())
            {
                _edits.Move(actions, wrap, button, wrap.Children.Count);
                _edits.Set(button, FrameworkElement.WidthProperty, double.NaN);
                _edits.Set(button, FrameworkElement.MinWidthProperty, 0d);
                _edits.Set(button, FrameworkElement.HeightProperty, 25d);
                _edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0, 0, 5, 4));
                _edits.Set(button, Control.PaddingProperty, new Thickness(8, 2, 8, 2));
            }
        }

        private void AudioSearch(TextBox search)
        {
            var row = (Grid)search.Parent;
            var frame = (Border)row.Parent;
            if (Path(search, TextBox.TextProperty) == "FilterQuery")
                _edits.Set(frame.Parent, FrameworkElement.MarginProperty, new Thickness(8, 2, 8, 0));
            else
                _edits.Set(frame, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
            _edits.Set(frame, Border.CornerRadiusProperty, new CornerRadius(5));
            _edits.Set(frame, Border.BorderThicknessProperty, new Thickness(0));
            _edits.Resource(frame, Border.BackgroundProperty, "Appearance.Surface.Control");
            _edits.OverrideResourceValue(search, Control.TemplateProperty, theme.WorkspaceTemplate("PackSearch"));
            _edits.Set(search, Control.PaddingProperty, new Thickness(0));
            _edits.Set(search, FrameworkElement.HeightProperty, 26d);
            var clear = row.Children.OfType<Button>().Single();
            _edits.Set(clear, Control.TemplateProperty, theme.WorkspaceTemplate("PackClear"));
            _edits.Set(clear, FrameworkElement.MarginProperty, new Thickness(0, 0, 2, 0));
            _edits.Bind(clear, UIElement.VisibilityProperty, new Binding(nameof(TextBox.Text))
            {
                Source = search, Converter = new PackTreeLayout.ClearVisibility(),
            });
        }

        private void AudioExplorerLayout(Grid grid)
        {
            var left = grid.Children.OfType<Grid>().First();
            var right = grid.Children.OfType<Grid>().Last();
            var hierarchy = Card(grid, left, "AppearanceAudioHierarchy", outer: true);
            var details = Card(grid, right, "AppearanceAudioDetails");
            var splitter = Split(grid, left, right, hierarchy, details);
            Workspace = new Batch2EditorStyles.Workspace(hierarchy, splitter);

            _edits.OverrideResourceValue(right, Panel.BackgroundProperty, Brushes.Transparent);
            var detailHeader = right.Children.OfType<Label>().Single();
            LabelHeading(detailHeader);
            _edits.OverrideResourceValue(detailHeader, Control.BackgroundProperty, Brushes.Transparent);
            var scroll = right.Children.OfType<ScrollViewer>().Single();
            Scroll(scroll, new Thickness(9, 7, 13, 7));
            var detail = (TextBox)scroll.Content;
            _edits.OverrideResourceValue(detail, Control.BackgroundProperty, Brushes.Transparent);
            _edits.OverrideResourceValue(detail, Control.TemplateProperty, theme.DocumentTemplate("DocumentCode"));
            _edits.Resource(detail, Control.ForegroundProperty, "Appearance.Code.Text");

            var filterBar = left.Children.OfType<Grid>().First();
            _edits.Set(filterBar, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 5));
            Combo(filterBar.Children.OfType<ComboBox>().Single());
            var filters = left.Children.OfType<Grid>().Last();
            var options = new WrapPanel();
            Grid.SetRow(options, Grid.GetRow(filters));
            _edits.Add(left, options, left.Children.IndexOf(filters));
            _edits.Collapse(filters);
            foreach (var check in filters.Children.OfType<CheckBox>().ToArray())
            {
                _edits.Move(filters, options, check, options.Children.Count);
                FilterCheck(check);
                _edits.Set(check, FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 2));
            }
            var expander = left.Children.OfType<Expander>().Single();
            _edits.Set(expander, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 7));
            _edits.OverrideResourceValue(expander, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
            _edits.OverrideResourceValue(expander, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            var languages = Nodes(expander).OfType<ListBox>().Single();
            _edits.Set(languages, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(languages, FrameworkElement.MaxHeightProperty, 104d);
            _edits.Set(languages, ItemsControl.ItemsPanelProperty, theme.AudioLanguagePanel);
            Selection(languages);

            _edits.Collapse(left.Children.OfType<Border>().Single());
            var heading = left.Children.OfType<Label>().Single();
            var tree = left.Children.OfType<TreeView>().Single();
            var player = left.Children.OfType<UserControl>().Single();
            var section = new Grid();
            section.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            section.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(section, Grid.GetRow(tree));
            _edits.Add(left, section, left.Children.IndexOf(heading));
            _edits.Move(left, section, heading, 0);
            _edits.Move(left, section, tree, 1);
            _edits.Set(heading, Grid.RowProperty, 0);
            _edits.Set(tree, Grid.RowProperty, 1);
            _edits.Set(tree, FrameworkElement.MarginProperty, new Thickness(0));
            LabelHeading(heading);
            Selection(tree);
            var treeCard = Card(left, section, "AppearanceAudioHierarchyTree");
            var transport = Card(left, player, "AppearanceAudioEngine");
            var playerRow = left.RowDefinitions[Grid.GetRow(player)];
            _edits.Set(playerRow, RowDefinition.HeightProperty, new GridLength(146));
            _edits.Set(playerRow, RowDefinition.MinHeightProperty, 116d);
            Split(left, section, player, treeCard, transport, rows: true);
            Transport(player);
        }

        private void FitAudioWaveform(Grid layout, Label title, Grid waveform)
        {
            // A WEM name is literal text, not a WPF access key.
            _edits.OverrideResourceValue(title, Control.TemplateProperty, theme.DocumentTemplate(
                view.GetType().FullName is AudioEditor or MusicProject ? "AudioHeading" : "DocumentPlainLabel"));
            _edits.Set(layout.RowDefinitions[Grid.GetRow(waveform)], RowDefinition.HeightProperty,
                new GridLength(1, GridUnitType.Star));
            // Scale the two native layers together so the host's pixel-space playback clip
            // stays aligned even when the cached image and the current viewport differ.
            var layers = new Grid();
            foreach (var image in waveform.Children.OfType<Image>().ToArray())
            {
                _edits.Move(waveform, layers, image, layers.Children.Count);
                _edits.Set(image, Image.StretchProperty, Stretch.Fill);
            }
            // The native unplayed peaks are nearly white, even in the light theme.
            // Tint only the peaks in light mode, below the native playhead.
            var mask = new ImageBrush { Stretch = Stretch.Fill };
            BindingOperations.SetBinding(mask, ImageBrush.ImageSourceProperty,
                new Binding(nameof(Image.Source)) { Source = layers.Children[0] });
            var peaks = new Border { OpacityMask = mask, IsHitTestVisible = false };
            peaks.SetResourceReference(Border.BackgroundProperty, "Appearance.AudioWaveformTint");
            layers.Children.Insert(1, peaks);
            _edits.Add(waveform, new Viewbox { Child = layers, Stretch = Stretch.Fill }, 0);
        }

        private void LabelHeading(Label label)
        {
            var wrapper = _edits.Gate((Panel)label.Parent, label);
            wrapper.BorderThickness = new Thickness(0, 0, 0, 1);
            wrapper.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
            _edits.Set(label, FrameworkElement.HeightProperty, 28d);
            _edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(label, Control.PaddingProperty, new Thickness(9, 0, 7, 0));
            _edits.OverrideResourceValue(label, Control.BorderThicknessProperty, new Thickness(0));
            _edits.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(label, Control.FontWeightProperty, FontWeights.Normal);
        }

        private void FilterCheck(CheckBox check)
        {
            _edits.OverrideResourceValue(check, Control.TemplateProperty, theme.Template("CheckChrome"));
            _edits.Set(check, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _edits.Set(check, Control.PaddingProperty, new Thickness(2, 2, 4, 2));
        }

        private void Transport(UserControl player)
        {
            var layout = (Grid)player.Content;
            _edits.OverrideResourceValue(layout, Panel.BackgroundProperty, Brushes.Transparent);
            var title = layout.Children.OfType<Label>().Single();
            LabelHeading(title);
            var waveform = layout.Children.OfType<Grid>().First();
            var fit = view.GetType().FullName is AudioExplorer or AudioEditor or MusicProject;
            if (fit)
                FitAudioWaveform(layout, title, waveform);
            _edits.Set(waveform, FrameworkElement.MarginProperty, fit ? new Thickness(10, 8, 10, 0) : new Thickness(8, 4, 8, 0));
            _edits.Set(waveform, UIElement.ClipToBoundsProperty, true);
            var controls = layout.Children.OfType<Grid>().Last();
            var play = controls.Children.OfType<Button>().Single();
            FlatButton(play, new Thickness(0));
            _edits.Set(play, FrameworkElement.WidthProperty, 28d);

            var icon = KitbashStyles.Icon(MaterialIconKind.Play, 18);
            icon.SetBinding(MaterialIcon.KindProperty, new Binding("IsPlaying") { Converter = TransportIcon.Instance });
            icon.SetBinding(Control.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = play });
            _edits.SubstituteBinding(play, ContentControl.ContentProperty, icon);
            _edits.Bind(play, FrameworkElement.ToolTipProperty, new Binding("PlayPauseButtonText"));
            _edits.Bind(play, AutomationProperties.NameProperty, new Binding("PlayPauseButtonText"));
            _edits.Set(play, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            _edits.Set(play, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(controls, FrameworkElement.MarginProperty, fit ? new Thickness(10, 4, 10, 7) : new Thickness(8, 4, 8, 0));
            _edits.Set(controls, FrameworkElement.MinHeightProperty, 30d);
            var times = controls.Children.OfType<Grid>().ToArray();
            var start = times[0];
            var end = times[1];
            _edits.Set(start, FrameworkElement.MarginProperty, new Thickness(34, 0, 0, 0));
            _edits.Set(end, FrameworkElement.MarginProperty, new Thickness(0));
            foreach (var time in times)
            {
                _edits.Set(time, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                var text = time.Children.OfType<TextBlock>().Single();
                _edits.Set(text, TextBlock.FontFamilyProperty, new FontFamily("Consolas"));
                Muted(text);
            }

            var progress = new ProgressBar
            {
                Name = "AppearanceAudioProgress", Height = 4, Maximum = 1, IsHitTestVisible = false,
                Margin = new Thickness(91, 0, 57, 0), VerticalAlignment = VerticalAlignment.Center,
                Template = theme.KitbashTemplate("AnimationProgress"),
            };
            var elapsed = new MultiBinding { Converter = PlaybackProgress.Instance, Mode = BindingMode.OneWay };
            elapsed.Bindings.Add(new Binding("CurrentPlaybackTime"));
            elapsed.Bindings.Add(new Binding("TotalPlaybackTime"));
            progress.SetBinding(RangeBase.ValueProperty, elapsed);
            _edits.Add(controls, progress, 0);
        }

        private sealed class AudioPlayerHeight : IValueConverter
        {
            internal static readonly AudioPlayerHeight Instance = new();
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                var height = value is ImageSource ? 146d : 78d;
                return targetType == typeof(double) ? height : new GridLength(height);
            }
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        private sealed class TransportIcon : IValueConverter
        {
            internal static readonly TransportIcon Instance = new();
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                value is true ? MaterialIconKind.Pause : MaterialIconKind.Play;
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        private sealed class PlaybackProgress : IMultiValueConverter
        {
            internal static readonly PlaybackProgress Instance = new();
            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
                values is [TimeSpan elapsed, TimeSpan duration] && duration > TimeSpan.Zero
                    ? Math.Clamp(elapsed.TotalSeconds / duration.TotalSeconds, 0, 1) : 0d;
            public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
                throw new NotSupportedException();
        }
    }
}
