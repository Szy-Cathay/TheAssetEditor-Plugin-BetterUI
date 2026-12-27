using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using Editors.Appearance.Theme;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationEditorStyles
{
    private sealed partial class HostLayout
    {
        private void KeyframeFields(StackPanel frame, Expander bones, Expander frames, Expander copy,
            Expander clipboard, Expander interpolation)
        {
            var counters = frame.Children.OfType<TextBlock>().ToArray();
            _layout.Set(counters[0], TextBlock.TextProperty, KeyframeDisplay.Label("Current"));
            _layout.Set(counters[2], TextBlock.TextProperty, KeyframeDisplay.Label("Total"));
            foreach (var counter in counters)
            {
                _layout.Set(counter, TextBlock.FontSizeProperty, 12d);
                _layout.Set(counter, TextBlock.FontWeightProperty, FontWeights.Normal);
                _layout.Set(counter, FrameworkElement.MarginProperty, new Thickness(
                    counter == counters[2] ? 12 : counter == counters[0] ? 0 : 4, 0, 0, 0));
                if (counter == counters[0] || counter == counters[2])
                    _layout.Resource(counter, TextBlock.ForegroundProperty, "Appearance.Muted");
            }

            var pose = (StackPanel)bones.Content;
            CollapseInstructions(pose);
            Rename(pose.Children.OfType<UniformGrid>().First().Children.OfType<Button>().Last(), "Previous");
            var selection = pose.Children.OfType<Grid>().Single();
            var fields = selection.Children.OfType<TextBlock>().ToArray();
            _layout.Collapse(fields[0]);
            var summary = fields[1];
            _layout.Set(summary, FrameworkElement.NameProperty, "AppearanceSelectedBones");
            _layout.Set(summary, FrameworkElement.MarginProperty, new Thickness(2, 2, 2, 1));
            _layout.Resource(summary, TextBlock.ForegroundProperty, "Appearance.Muted");
            _layout.Rebind(summary, TextBlock.TextProperty, SelectionBinding("Bones"));
            _layout.Bind(summary, FrameworkElement.ToolTipProperty, SelectionBinding("Names"));

            static Binding SelectionBinding(string part) => new("SelectedBonesText.Value")
            {
                Mode = BindingMode.OneWay, Converter = new KeyframeDisplay(), ConverterParameter = part,
            };

            var frameTools = (StackPanel)frames.Content;
            Rename(frameTools.Children.OfType<UniformGrid>().Single().Children.OfType<Button>().First(), "Duplicate");
            var duration = frameTools.Children.OfType<Grid>().Single();
            var seconds = duration.Children.OfType<TextBox>().Single();
            _layout.Set(seconds, Control.TemplateProperty, theme.AnimationTemplate("KeyframeInput"));
            _layout.Set(seconds, FrameworkElement.NameProperty, "AppearanceKeyframeDuration");
            _layout.Bind(seconds, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBox.Text)) { Source = seconds });
            for (var i = 3; i <= 4; i++)
                _layout.Set(duration.ColumnDefinitions[i], ColumnDefinition.WidthProperty, GridLength.Auto);
            foreach (var button in duration.Children.OfType<Button>())
                _layout.Set(button, FrameworkElement.MinWidthProperty, 49d);

            var pasteOptions = ((StackPanel)copy.Content).Children.OfType<WrapPanel>().Single();
            foreach (var check in pasteOptions.Children.OfType<CheckBox>())
                _layout.Set(check, FrameworkElement.MarginProperty, new Thickness(5, 2, 10, 2));

            _layout.Set((TextBlock)clipboard.Header, TextBlock.TextProperty, KeyframeDisplay.Label("Clipboard"));
            var range = (StackPanel)clipboard.Content;
            CollapseInstructions(range);
            var length = range.Children.OfType<Grid>().Single();
            _layout.Set(length.Children.OfType<Label>().Single(), ContentControl.ContentProperty, KeyframeDisplay.Label("Length"));
            // Both shortcuts must stay disabled whenever the host disables the length field.
            var sources = new UniformGrid { Columns = 2 };
            sources.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(UIElement.IsEnabled)) { Source = length });
            _layout.Add(range, sources, range.Children.IndexOf(length) + 1);
            foreach (var button in length.Children.OfType<Button>().ToArray())
            {
                Rename(button, Grid.GetColumn(button) == 2 ? "FromClip" : "FromClipboard");
                _layout.Move(length, sources, button, sources.Children.Count);
            }
            var actions = range.Children.OfType<UniformGrid>().Last();
            _layout.Set(actions, UniformGrid.ColumnsProperty, 2);
            var selected = actions.Children.OfType<Button>().Last();
            Rename(selected, "ClipboardPaste");
            _layout.Move(actions, range, selected, range.Children.Count);

            var grids = ((StackPanel)interpolation.Content).Children.OfType<Grid>().ToArray();
            var ends = grids[0];
            foreach (var label in ends.Children.OfType<Label>().Where(label => Grid.GetColumn(label) == 1))
            {
                _layout.Set(label, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center);
                _layout.Set(label, Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
            }
            foreach (var button in ends.Children.OfType<Button>())
            {
                Rename(button, "UseFrame");
                _layout.Set(button, FrameworkElement.MinWidthProperty, 98d);
            }

            var track = grids[1];
            var slider = track.Children.OfType<Slider>().Single();
            var column = new ColumnDefinition { Width = GridLength.Auto };
            track.ColumnDefinitions.Add(column);
            _layout.OnRestore(() => track.ColumnDefinitions.Remove(column));
            var percent = new TextBlock
            {
                Name = "AppearanceKeyframePercent", MinWidth = 40,
                TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 4, 0),
            };
            Grid.SetColumn(percent, 3);
            Typography.SetNumeralAlignment(percent, FontNumeralAlignment.Tabular);
            percent.SetBinding(TextBlock.TextProperty, new Binding(nameof(Slider.Value))
            {
                Source = slider, Mode = BindingMode.OneWay, StringFormat = "{0:0%}",
            });
            _layout.Add(track, percent, track.Children.Count);
        }

        private void Rename(Button action, string key) =>
            _layout.Set(action, ContentControl.ContentProperty, KeyframeDisplay.Label(key));

        private void CollapseInstructions(StackPanel parent)
        {
            var info = parent.Children.OfType<TextBlock>().First();
            var help = new Expander
            {
                Name = "AppearanceKeyframeHelp", Header = KeyframeDisplay.Label("Help"), FontWeight = FontWeights.Normal,
            };
            _layout.Set(help, Control.TemplateProperty, theme.AnimationTemplate("InlineFieldSection"));
            _layout.Set(help, Expander.IsExpandedProperty, false);
            _layout.Set(help, FrameworkElement.MarginProperty, new Thickness(2, 1, 2, 4));
            _layout.MoveToContent(parent, help, info);
            _layout.Add(parent, help, 0);
        }
    }
}
