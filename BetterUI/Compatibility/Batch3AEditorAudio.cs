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
            var line = grid.Children.OfType<Border>().Single();
            _edits.Set(line, FrameworkElement.MarginProperty, new Thickness(0));

            var body = grid.Children.OfType<Grid>().Last();
            _edits.Set(body, FrameworkElement.MarginProperty, new Thickness(7));
            var left = body.Children.OfType<Grid>().First();
            var right = body.Children.OfType<Grid>().Last();
            var explorerCard = Card(body, left, "AppearanceAudioEditorExplorer");
            var editorCard = Card(body, right, "AppearanceAudioEditorWorkspace");
            _edits.Set(body.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 340d);
            Split(body, left, right, explorerCard, editorCard);

            var stack = left.Children.OfType<Grid>().Single();
            var sections = stack.Children.OfType<UserControl>().ToArray();
            var project = Card(stack, sections[0], "AppearanceAudioProjectExplorer");
            var files = Card(stack, sections[1], "AppearanceAudioFilesExplorer");
            var engine = Card(stack, sections[2], "AppearanceAudioEngine");
            Split(stack, sections[0], sections[1], project, files, rows: true);
            Split(stack, sections[1], sections[2], files, engine, rows: true);
            // The transport's waveform retains the host's SizeChanged callback.
            Transport(sections[2]);

            foreach (var element in Nodes(body).ToArray())
            {
                switch (element)
                {
                    case TreeView tree: Selection(tree); break;
                    case DataGrid table: Table(table); break;
                    case ListBox list: Selection(list); break;
                    case ComboBox combo: Combo(combo); break;
                    case TextBox text when !text.IsReadOnly:
                        _edits.OverrideResourceValue(text, Control.TemplateProperty, theme.Template("TextChrome"));
                        _edits.Set(text, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                        break;
                    case CheckBox check: FilterCheck(check); break;
                    case Label name when Path(name, ContentControl.ContentProperty) is
                        "AudioFilesExplorerLabel" or "AudioProjectExplorerLabel" or "EditorLabel" or "ViewerLabel":
                        LabelHeading(name);
                        break;
                    case Button button when button.Parent is Grid actions &&
                        actions.Children.OfType<Button>().Any(item => Path(item, ButtonBase.CommandProperty) == "ImportWavFilesCommand"):
                        _edits.Set(button, FrameworkElement.WidthProperty, double.NaN);
                        _edits.Set(button, FrameworkElement.MinWidthProperty, 0d);
                        _edits.Set(button, Control.PaddingProperty, new Thickness(7, 2, 7, 2));
                        break;
                }
            }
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
            Combo(filterBar.Children.OfType<ComboBox>().Single());
            foreach (var check in Nodes(left).OfType<CheckBox>())
                FilterCheck(check);
            var expander = left.Children.OfType<Expander>().Single();
            _edits.OverrideResourceValue(expander, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
            _edits.OverrideResourceValue(expander, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            var languages = Nodes(expander).OfType<ListBox>().Single();
            _edits.Set(languages, FrameworkElement.MaxHeightProperty, 180d);
            Selection(languages);

            var separator = left.Children.OfType<Border>().Single();
            _edits.Set(separator, FrameworkElement.HeightProperty, 1d);
            _edits.Set(separator, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 0));
            LabelHeading(left.Children.OfType<Label>().Single());
            var tree = left.Children.OfType<TreeView>().Single();
            var player = left.Children.OfType<UserControl>().Single();
            var treeCard = Card(left, tree, "AppearanceAudioHierarchyTree");
            var transport = Card(left, player, "AppearanceAudioEngine");
            Split(left, tree, player, treeCard, transport, rows: true);
            Selection(tree);
            Transport(player);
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
            _edits.Set(label, Control.FontWeightProperty, FontWeights.SemiBold);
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
            _edits.Set(waveform, FrameworkElement.MarginProperty, new Thickness(8, 4, 8, 0));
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
            _edits.Set(controls, FrameworkElement.MarginProperty, new Thickness(8, 4, 8, 0));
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
