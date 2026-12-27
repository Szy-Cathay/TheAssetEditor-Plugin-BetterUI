using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Material.Icons;
using Material.Icons.WPF;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles
{
    private sealed partial class EditorLayout
    {
        private void TexturePreview(DockPanel native, Grid frame)
        {
            var columns = new Grid { Name = "AppearanceTextureContent" };
            columns.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 100 });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240), MinWidth = 202 });
            _layout.Add(frame, columns, 1);
            _layout.Collapse(native);

            var workspace = new DockPanel();
            var canvas = CreateCard("AppearanceVisualWorkspace", workspace: true);
            canvas.Child = workspace;
            columns.Children.Add(canvas);
            var footer = native.Children.OfType<DockPanel>().Single(panel => DockPanel.GetDock(panel) == Dock.Bottom);
            TexturePath(footer);
            _layout.Move(native, workspace, footer, 0);

            var stage = new Grid();
            var well = new Border { CornerRadius = new CornerRadius(8), Child = stage };
            well.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Control");
            Clip(well, 8);
            workspace.Children.Add(well);
            var image = native.Children.OfType<Image>().Single();
            _layout.Move(native, stage, image, 0);

            var bar = native.Children.OfType<ToolBar>().Single();
            Toolbar(bar);
            var tools = SceneOverlay.PanelCard("AppearanceSceneTools");
            tools.HorizontalAlignment = HorizontalAlignment.Left;
            tools.VerticalAlignment = VerticalAlignment.Top;
            tools.Margin = new Thickness(10);
            stage.Children.Add(tools);
            _layout.MoveToChild(native, tools, bar);

            var group = native.Children.OfType<DockPanel>().Single().Children.OfType<GroupBox>().Single();
            var sections = new StackPanel();
            var scroll = new ScrollViewer { Name = "AppearanceTextureScroll", Content = sections };
            Scroll(scroll, _layout, new Thickness(0, 0, 11, 0));
            var sidebar = new Border { Name = "AppearanceVisualSidebar", Child = scroll };
            Grid.SetColumn(sidebar, 2);
            columns.Children.Add(sidebar);
            TextureSections((StackPanel)group.Content, sections);
            var splitter = new GridSplitter();
            Grid.SetColumn(splitter, 1);
            columns.Children.Add(splitter);
            Gutter(columns, splitter, false, [], [sidebar]);
            AccentWorkspace = new Workspace(canvas, splitter);

            // The Tools menu opens a viewer without a file. AE's details handler assumes
            // a loaded image. Also handle a replacement ViewModel on the same document.
            var empty = new StackPanel
            {
                Name = "AppearanceTextureEmpty", HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var icon = new MaterialIcon { Kind = MaterialIconKind.ImageOutline, Width = 34, Height = 34 };
            icon.SetResourceReference(Control.ForegroundProperty, "Appearance.Muted");
            empty.Children.Add(icon);
            empty.Children.Add(new TextBlock
            {
                Text = Loc("TextureEmpty"), TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 8, 0, 14), FontWeight = FontWeights.Normal,
            });
            var open = new Button { Content = Loc("TextureOpen"), MinWidth = 122 };
            open.SetBinding(ButtonBase.CommandProperty, new Binding("OpenCommand"));
            new AnimationEditorForms(theme, _layout).Primary(open, 30, FontWeights.Normal);
            empty.Children.Add(open);
            _layout.Add(frame, empty, 2);

            var ready = new Style(typeof(Grid));
            var noImage = new DataTrigger { Binding = new Binding(nameof(Image.Source)) { Source = image }, Value = null };
            noImage.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            noImage.Setters.Add(new Setter(UIElement.IsEnabledProperty, false));
            ready.Triggers.Add(noImage);
            columns.Style = ready;
            var prompt = new Style(typeof(StackPanel));
            prompt.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            var show = new DataTrigger { Binding = new Binding(nameof(UIElement.Visibility)) { Source = columns }, Value = Visibility.Collapsed };
            show.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
            prompt.Triggers.Add(show);
            empty.Style = prompt;
        }

        private void TexturePath(DockPanel footer)
        {
            _layout.Set(footer, FrameworkElement.MarginProperty, new Thickness(8, 6, 8, 2));
            var label = footer.Children.OfType<Label>().Single();
            var path = footer.Children.OfType<TextBlock>().Single();
            if (label.Content is string caption)
                _layout.Set(label, ContentControl.ContentProperty, caption.TrimEnd(':', '：').TrimEnd());
            _layout.Set(label, Control.FontWeightProperty, FontWeights.Normal);
            _layout.Set(label, Control.PaddingProperty, new Thickness(0, 3, 9, 3));
            _layout.Resource(label, Control.ForegroundProperty, "Appearance.Muted");
            var split = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            split.SetBinding(FrameworkElement.ToolTipProperty, new Binding("ViewModel.ImagePath.Value"));
            split.ColumnDefinitions.Add(new ColumnDefinition());
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foreach (var file in new[] { false, true })
            {
                var part = new TextBlock { FontWeight = FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
                part.SetBinding(TextBlock.TextProperty, new Binding("ViewModel.ImagePath.Value") { Converter = new PathPart(file) });
                Grid.SetColumn(part, file ? 1 : 0);
                split.Children.Add(part);
            }
            _layout.Replace(footer, path, split);
        }

        private sealed class PathPart(bool file) : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                var path = value as string ?? "";
                var start = Math.Max(0, Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\')));
                return file ? path[start..] : path[..start];
            }

            public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        private void TextureSections(StackPanel original, StackPanel stack)
        {
            var info = NewSection(stack, "TextureInfo", 0, _layout);
            var channels = NewSection(stack, "Channels", 1, _layout);
            Property("Format", new Binding("ViewModel.Format.Value"));
            Property("Resolution", new MultiBinding
            {
                StringFormat = "{0} × {1}", Bindings = { new Binding("ViewModel.Width.Value"), new Binding("ViewModel.Height.Value") },
            });
            Property("MipMaps", new Binding("ViewModel.NumMipMaps.Value"));

            void Property(string key, BindingBase binding)
            {
                // Give the stored format all space after its own caption, even at minimum panel width.
                var row = new DockPanel { MinHeight = 23, Margin = new Thickness(2, 0, 2, 0) };
                var caption = new TextBlock
                {
                    Text = Loc(key), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 94,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0), FontWeight = FontWeights.Normal,
                };
                caption.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
                var value = new TextBlock
                {
                    TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal,
                };
                value.SetBinding(TextBlock.TextProperty, binding);
                row.Children.Add(caption);
                row.Children.Add(value);
                info.Children.Add(row);
            }

            var detail = original.Children.OfType<Button>().Single();
            var rows = original.Children.Cast<UIElement>().SkipWhile(item => item != detail).Skip(1).Cast<StackPanel>().ToArray();
            _layout.Move(original, info, detail, info.Children.Count);
            new AnimationEditorForms(theme, _layout).Primary(detail, 27, FontWeights.Normal);
            _layout.Set(detail, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 1));
            foreach (var row in rows)
            {
                var choice = row.Children.OfType<StackPanel>().Single();
                var radio = choice.Children.OfType<RadioButton>().Single();
                var label = choice.Children.OfType<Label>().Single();
                var image = row.Children.OfType<Image>().Single();
                var face = new Grid();
                face.ColumnDefinitions.Add(new ColumnDefinition());
                face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                var thumbnail = new Border { CornerRadius = new CornerRadius(5), Width = 56, Height = 56 };
                Clip(thumbnail, 5);
                Grid.SetColumn(thumbnail, 1);
                face.Children.Add(thumbnail);
                _layout.Set(image, FrameworkElement.HeightProperty, double.NaN);
                _layout.Set(image, FrameworkElement.WidthProperty, double.NaN);
                _layout.Set(image, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                _layout.MoveToChild(row, thumbnail, image);
                _layout.Set(label, Control.PaddingProperty, new Thickness(0));
                _layout.Set(label, FrameworkElement.WidthProperty, double.NaN);
                _layout.Set(label, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                _layout.Set(label, Control.FontWeightProperty, FontWeights.Normal);
                _layout.Set(label, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
                _layout.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                _layout.Move(choice, face, label, 0);
                _layout.Set(radio, ContentControl.ContentProperty, face);
                _layout.Set(radio, AutomationProperties.NameProperty, label.Content);
                _layout.Set(radio, FrameworkElement.NameProperty, "AppearanceTextureChannel");
                _layout.OverrideResourceValue(radio, Control.TemplateProperty, theme.VisualTemplate("TextureChannel"));
                _layout.Set(radio, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                _layout.Set(radio, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
                _layout.Set(radio, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                _layout.Set(radio, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
                _layout.Move(choice, channels, radio, channels.Children.Count);
            }
        }
    }
}
