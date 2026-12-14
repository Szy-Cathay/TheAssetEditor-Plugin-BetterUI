using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Material.Icons;
using Shared.Ui.BaseDialogs;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles
{
    private sealed partial class EditorLayout
    {
        private ScrollViewer? _details;

        private void Scene(Grid root, bool cinematic)
        {
            var toolbar = root.Children.OfType<ToolBar>().Single();
            var main = root.Children.OfType<Grid>().Single(grid => Grid.GetRow(grid) == 1);
            var viewport = main.Children.OfType<FrameworkElement>().Single(item => Grid.GetColumn(item) == 0);
            var sidebar = cinematic ? main.Children.OfType<Grid>().Single(grid => Grid.GetColumn(grid) == 2) : BmdSidebar(main);
            var groups = sidebar.Children.OfType<GroupBox>().ToArray();
            var tree = (TreeView)groups[0].Content;
            _details = (ScrollViewer)groups[1].Content;
            _layout.Set(_details, FrameworkElement.NameProperty, "AppearanceVisualDetailsScroll");
            _layout.Set(_details, FrameworkElement.MaxHeightProperty, double.PositiveInfinity);
            Scroll(_details, _layout, new Thickness(8, 7, 12, 7));
            Selection(tree, _layout);
            _layout.Set(main.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, (cinematic ? 244d : 140d) + ToolRailWidth);
            _layout.Set(main.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 280d);
            _layout.Set(main.ColumnDefinitions[2], ColumnDefinition.WidthProperty, new GridLength(cinematic ? 342 : 328));
            _layout.Set(sidebar.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(cinematic ? 0.38 : 0.32, GridUnitType.Star));
            _layout.Set(sidebar.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(cinematic ? 0.62 : 0.68, GridUnitType.Star));
            _layout.Set(sidebar.RowDefinitions[0], RowDefinition.MinHeightProperty, 72d);
            _layout.Set(sidebar.RowDefinitions[2], RowDefinition.MinHeightProperty, 94d);
            var scene = new DockPanel();
            Grid.SetRowSpan(scene, Grid.GetRowSpan(viewport));
            _layout.Add(main, scene, main.Children.IndexOf(viewport));
            _layout.Move(root, scene, toolbar, 0);
            _layout.Set(toolbar, DockPanel.DockProperty, Dock.Top);
            ToolbarRule(scene, 1);
            var stage = SceneToolRail(toolbar, cinematic);
            _layout.Add(scene, stage, 2);
            _layout.Move(main, stage, viewport, 2);
            _layout.Set(viewport, Grid.ColumnProperty, 1);
            Toolbar(toolbar);
            var preview = Card(main, scene, "AppearanceVisualWorkspace", workspace: true);
            var sidebarCard = Card(main, sidebar, "AppearanceVisualSidebar");
            if (cinematic && groups[0].Header is string description)
            {
                _layout.Set(groups[0], HeaderedContentControl.HeaderProperty, new global::Shared.Ui.Common.LocExtension("BmdEditor.Components").ProvideValue(null!));
                _layout.Set(groups[0], FrameworkElement.ToolTipProperty, description);
            }
            Section(groups[0], "AppearanceVisualTreeSection");
            Section(groups[1], "AppearanceVisualDetailsSection");
            _layout.Set(tree, FrameworkElement.MarginProperty, new Thickness(6, 4, 6, 3));
            var vertical = main.Children.OfType<GridSplitter>().Single();
            Gutter(main, vertical, false, [], [sidebarCard]);
            var horizontal = sidebar.Children.OfType<GridSplitter>().Single();
            Gutter(sidebar, horizontal, true, [], []);
            SidebarDivider(sidebar, horizontal);
            AccentWorkspace = new Workspace(preview, vertical, cinematic ? CscTimeline(root, main, sidebarCard) : null);
        }

        private const double ToolRailWidth = 39;

        private Grid SceneToolRail(ToolBar toolbar, bool cinematic)
        {
            var stage = new Grid();
            stage.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ToolRailWidth) });
            stage.ColumnDefinitions.Add(new ColumnDefinition());
            var rail = new ToolBarTray { Name = "AppearanceVisualToolRail", Orientation = Orientation.Vertical, IsLocked = true };
            rail.SetResourceReference(ToolBarTray.BackgroundProperty, "Appearance.Surface.Panel");
            var band = new ToolBar();
            rail.ToolBars.Add(band);
            stage.Children.Add(rail);
            var divider = new Border
            {
                Name = "AppearanceVisualToolRailDivider", Width = 1, HorizontalAlignment = HorizontalAlignment.Right,
                IsHitTestVisible = false, SnapsToDevicePixels = true,
            };
            divider.SetResourceReference(Border.BackgroundProperty, "Appearance.Divider");
            stage.Children.Add(divider);

            var actions = toolbar.Items.OfType<Button>().ToArray();
            var separators = toolbar.Items.OfType<Separator>().ToArray();
            if (cinematic)
            {
                _layout.RemoveItem(toolbar, separators[1]);
                var undo = actions.Single(button => Command(button) == null && Path(button, UIElement.IsEnabledProperty) == "CanUndo");
                _layout.InsertItem(toolbar, new Separator(), toolbar.Items.IndexOf(undo));
            }
            else
            {
                _layout.RemoveItem(toolbar, separators[3]);
                var saveIndex = toolbar.Items.IndexOf(actions.Single(button => Command(button) == "SaveCommand"));
                _layout.MoveItem(toolbar, toolbar, actions.Single(button => Command(button) == "ExportCommand"), saveIndex + 1);
                _layout.MoveItem(toolbar, toolbar, separators[1], saveIndex + 2);
            }
            Move("GizmoOffCommand", MaterialIconKind.CursorDefaultOutline);
            Move("GizmoTranslateCommand", MaterialIconKind.ArrowAll);
            Move("GizmoRotateCommand", MaterialIconKind.RotateOrbit);
            Move("GizmoScaleCommand", MaterialIconKind.ArrowExpand);
            if (cinematic)
            {
                _layout.MoveItem(toolbar, band, separators[2], band.Items.Count);
                Move("FocusSelectedCommand", MaterialIconKind.Crosshairs);
                Move("LookThroughCameraCommand", MaterialIconKind.CameraOutline);
                Move("ResetViewCommand", MaterialIconKind.Restore);
            }
            ToolBand(band, vertical: true);
            return stage;

            void Move(string command, MaterialIconKind icon)
            {
                var button = actions.Single(item => Command(item) == command);
                _layout.MoveItem(toolbar, band, button, band.Items.Count);
                ToolbarButton(button, icon, vertical: true);
            }
        }

        private Grid BmdSidebar(Grid main)
        {
            var sidebar = new Grid();
            for (var row = 0; row < 3; row++)
                sidebar.RowDefinitions.Add(new RowDefinition());
            Grid.SetColumn(sidebar, 2);
            Grid.SetRowSpan(sidebar, 3);
            var contents = main.Children.OfType<FrameworkElement>().Where(item => Grid.GetColumn(item) == 2).ToArray();
            _layout.Add(main, sidebar, main.Children.Count);
            foreach (var child in contents)
            {
                _layout.Set(child, Grid.ColumnProperty, 0);
                _layout.Move(main, sidebar, child, sidebar.Children.Count);
            }
            return sidebar;
        }

        private void SidebarDivider(Grid sidebar, GridSplitter splitter)
        {
            var divider = new Border
            {
                Name = "AppearanceVisualSectionDivider", Height = 1, VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false, SnapsToDevicePixels = true,
            };
            var style = new Style(typeof(Border));
            style.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Appearance.Divider")));
            foreach (var (property, token) in new[] { (nameof(Thumb.IsMouseOver), "Appearance.SplitterEdgeHover"), (nameof(Thumb.IsDragging), "Appearance.Focus") })
            {
                var trigger = new DataTrigger { Binding = new Binding(property) { Source = splitter }, Value = true };
                trigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension(token)));
                style.Triggers.Add(trigger);
            }
            divider.Style = style;
            _layout.Add(sidebar, divider, sidebar.Children.Count);
        }

        private GridSplitter CscTimeline(Grid root, Grid main, Border sidebar)
        {
            if (_details?.Content is Grid details)
                foreach (var panel in details.Children.OfType<StackPanel>())
                    _layout.RemoveResource(panel.Resources, typeof(TextBox));

            var timeline = root.Children.OfType<Grid>().Single(grid => Grid.GetRow(grid) == 2);
            var newRow = new RowDefinition { Height = new GridLength(7) };
            root.RowDefinitions.Insert(2, newRow);
            _layout.OnRestore(() => root.RowDefinitions.Remove(newRow));
            _layout.Set(timeline, Grid.RowProperty, 3);
            _layout.Set(root.Children.OfType<StatusBar>().Single(), Grid.RowProperty, 4);
            _layout.Set(root.RowDefinitions[3], RowDefinition.HeightProperty, new GridLength(230));
            _layout.Set(root.RowDefinitions[3], RowDefinition.MinHeightProperty, 154d);
            _layout.Set(root.RowDefinitions[1], RowDefinition.MinHeightProperty, 182d);
            _layout.Set(timeline.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
            _layout.Set(timeline.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(146));
            _layout.Set(timeline, FrameworkElement.MarginProperty, new Thickness(7, 3, 3, 5));
            var bottom = Card(root, timeline, "AppearanceCscTimeline");
            var splitter = new GridSplitter();
            Grid.SetRow(splitter, 2);
            _layout.Add(root, splitter, root.Children.Count);
            Gutter(root, splitter, true, [], [bottom]);
            new SplitterEdge(main, sidebar, left: false, _layout, horizontal: true, followCard: true).Splitter = splitter;
            foreach (var button in Nodes(timeline).OfType<Button>())
            {
                if (Command(button) == "PlayPauseCommand")
                    Icon(button, MaterialIconKind.Play, _layout, "IsPlaying");
                else if (Command(button) == "StopCommand")
                    Icon(button, MaterialIconKind.Stop, _layout);
            }
            Selection(timeline.Children.OfType<ListBox>().Single(), _layout);
            return splitter;
        }

        private void Effects(DockPanel root, Grid frame)
        {
            Toolbar(root.Children.OfType<ToolBar>().Single());
            ToolbarRule(root, 1);
            AccentWorkspace = new Workspace(Card(frame, root, "AppearanceVisualWorkspace", workspace: true));
            var loadArea = root.Children.OfType<Grid>().Single();
            _layout.Set(loadArea, FrameworkElement.MarginProperty, new Thickness(6, 6, 6, 0));
            var panels = loadArea.Children.OfType<Grid>().Single();
            var native = panels.Children.OfType<FrameworkElement>().Where(item => item is not GridSplitter).ToArray();
            if (BindingOperations.GetBinding(panels, UIElement.VisibilityProperty) is { } loaded)
            {
                _layout.SubstituteBinding(panels, UIElement.VisibilityProperty, Visibility.Visible);
                foreach (var content in native)
                    _layout.Bind(content, UIElement.VisibilityProperty, loaded);
                var error = loadArea.Children.OfType<TextBlock>().Single();
                _layout.Set(error, Panel.ZIndexProperty, 1);
                _layout.Set(error, UIElement.IsHitTestVisibleProperty, false);
            }
            _layout.Set(panels.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(245));
            _layout.Set(panels.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 180d);
            _layout.Set(panels.ColumnDefinitions[2], ColumnDefinition.WidthProperty, new GridLength(0.43, GridUnitType.Star));
            _layout.Set(panels.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 300d);
            _layout.Set(panels.ColumnDefinitions[4], ColumnDefinition.WidthProperty, new GridLength(0.57, GridUnitType.Star));
            _layout.Set(panels.ColumnDefinitions[4], ColumnDefinition.MinWidthProperty, 328d);
            Selection((TreeView)native[0], _layout);
            var tree = Card(panels, native[0], "AppearanceVisualTreeCard");
            tree.Padding = new Thickness(6, 6, 6, 5);
            var inspector = (DockPanel)native[1];
            _details = inspector.Children.OfType<ScrollViewer>().Single();
            _layout.Set(_details, FrameworkElement.NameProperty, "AppearanceVfxInspectorScroll");
            Scroll(_details, _layout, new Thickness(3, 2, 12, 5));
            foreach (var field in Nodes(inspector.Children.OfType<StackPanel>().Single()).OfType<Control>())
            {
                if (field is ComboBox or TextBox && field.Width >= 140)
                {
                    _layout.Set(field, FrameworkElement.WidthProperty, double.NaN);
                    _layout.Set(field, FrameworkElement.MaxWidthProperty, 168d);
                }
                if (field is Button button && Command(button) is "AddPropertyCommand" or "AddModifierCommand" or "NewEmitterCommand")
                    new AnimationEditorForms(theme, _layout).Primary(button);
            }
            var properties = Card(panels, inspector, "AppearanceVfxInspector");
            properties.Padding = new Thickness(5, 5, 5, 4);
            var previewGrid = (Grid)native[2];
            var preview = Card(panels, previewGrid, "AppearanceVfxPreview");
            var splitters = panels.Children.OfType<GridSplitter>().OrderBy(Grid.GetColumn).ToArray();
            Gutter(panels, splitters[0], false, [tree], [properties]);
            Gutter(panels, splitters[1], false, [properties], [preview]);
            PreviewDeck(previewGrid);
        }

        private void PreviewDeck(Grid preview)
        {
            var playback = preview.Children.OfType<DockPanel>().Single();
            var projectile = preview.Children.OfType<WrapPanel>().Single();
            var deckRows = new StackPanel();
            var deck = new AnimationEditorForms(theme, _layout).Card("AppearanceVfxPreviewDeck");
            deck.Margin = new Thickness(6);
            deck.Padding = new Thickness(6, 3, 6, 3);
            deck.Child = deckRows;
            Grid.SetRow(deck, 1);
            Grid.SetRowSpan(deck, 2);
            _layout.Add(preview, deck, preview.Children.IndexOf(playback));
            _layout.Move(preview, deckRows, playback, 0);
            _layout.Move(preview, deckRows, projectile, 1);
            _layout.Set(playback, FrameworkElement.MarginProperty, new Thickness(0));
            _layout.Set(projectile, FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 0));

            var transport = playback.Children.OfType<ToggleButton>().First(button => button is not CheckBox);
            Icon(transport, MaterialIconKind.Play, _layout, "IsPlaying");
            var slider = playback.Children.OfType<Slider>().Single();
            var time = playback.Children.OfType<TextBlock>().Single(label => Path(label, TextBlock.TextProperty) == "PreviewTime");
            _layout.Set(time, FrameworkElement.WidthProperty, 48d);
            var controls = playback.Children.OfType<FrameworkElement>().Where(item => item != slider && item != time).ToArray();
            var top = new WrapPanel { Name = "AppearanceVfxPlayback" };
            var scrub = new DockPanel { Name = "AppearanceVfxScrubber", MinWidth = 106, Margin = new Thickness(2, 0, 0, 0) };
            DockPanel.SetDock(time, Dock.Right);
            _layout.Move(playback, scrub, time, 0);
            _layout.Move(playback, scrub, slider, 1);
            foreach (var item in controls)
                _layout.Move(playback, top, item, top.Children.Count);
            top.Children.Add(scrub);
            _layout.Add(playback, top, 0);
            _layout.Set(slider, FrameworkElement.MinWidthProperty, 92d);
            _layout.Set(slider, FrameworkElement.MinHeightProperty, 26d);
            _layout.Set(slider, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));

            var motion = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 6, 0) };
            var actions = new StackPanel { Name = "AppearanceVfxSceneActions", Orientation = Orientation.Horizontal };
            var fields = projectile.Children.OfType<FrameworkElement>().ToArray();
            foreach (var item in fields)
            {
                var command = item is Button button ? Command(button) : null;
                var group = item is Button || item == fields.FirstOrDefault(node => Path(node, TextBlock.TextProperty) == "ModelName")
                    ? actions : motion;
                _layout.Move(projectile, group, item, group.Children.Count);
                if (item is Button action)
                {
                    var kind = command switch
                    {
                        "LoadModelCommand" => MaterialIconKind.CubeOutline,
                        "ClearModelCommand" => MaterialIconKind.Close,
                        "OpenRenderSettingsCommand" => MaterialIconKind.LightbulbOutline,
                        _ => MaterialIconKind.CameraOutline,
                    };
                    if (action.Content is string title)
                        _layout.Set(action, FrameworkElement.ToolTipProperty, title);
                    Icon(action, kind, _layout);
                    _layout.Set(action, FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 0));
                }
                else if (ReferenceEquals(group, actions))
                {
                    var label = (TextBlock)item;
                    _layout.Set(label, FrameworkElement.MaxWidthProperty, 80d);
                    _layout.Set(label, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                    _layout.Bind(label, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = label });
                }
            }
            _layout.Add(projectile, motion, 0);
            _layout.Add(projectile, actions, 1);
            foreach (var input in Nodes(deck).OfType<Control>().Where(item => item is TextBox or ComboBox))
                _layout.Set(input, FrameworkElement.HeightProperty, 26d);
            foreach (var check in Nodes(deck).OfType<CheckBox>())
                _layout.Set(check, FrameworkElement.HeightProperty, 28d);
        }

        private void TexturePreview(DockPanel native, Grid frame)
        {
            var columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240), MinWidth = 202 });
            _layout.Add(frame, columns, 1);
            _layout.Collapse(native);
            var workspace = new DockPanel();
            var canvas = CreateCard("AppearanceVisualWorkspace", workspace: true);
            canvas.Child = workspace;
            _layout.Add(columns, canvas, 0);
            var bar = native.Children.OfType<ToolBar>().Single();
            Toolbar(bar);
            _layout.Move(native, workspace, bar, 0);
            ToolbarRule(workspace, 1);
            var footer = native.Children.OfType<DockPanel>().Single(panel => DockPanel.GetDock(panel) == Dock.Bottom);
            _layout.Set(footer, FrameworkElement.MarginProperty, new Thickness(9, 5, 9, 5));
            var label = footer.Children.OfType<Label>().Single();
            var path = footer.Children.OfType<TextBlock>().Single();
            if (label.Content is string caption)
                _layout.Set(label, ContentControl.ContentProperty, caption.TrimEnd(':', '：').TrimEnd());
            _layout.Set(path, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            _layout.Set(path, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            _layout.Bind(path, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = path });
            _layout.Resource(label, Control.ForegroundProperty, "Appearance.Muted");
            _layout.Move(native, workspace, footer, 2);
            var well = new Border { Margin = new Thickness(8, 0, 8, 0), CornerRadius = new CornerRadius(7) };
            well.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Control");
            Clip(well, 7);
            _layout.Add(workspace, well, 3);
            _layout.MoveToChild(native, well, native.Children.OfType<Image>().Single());
            var originalSidebar = native.Children.OfType<DockPanel>().Single();
            var group = originalSidebar.Children.OfType<GroupBox>().Single();
            var stack = (StackPanel)group.Content;
            var scroll = new ScrollViewer { Name = "AppearanceTextureScroll" };
            Scroll(scroll, _layout, new Thickness(7, 7, 12, 4));
            var sidebar = CreateCard("AppearanceVisualSidebar", workspace: false);
            sidebar.Child = scroll;
            Grid.SetColumn(sidebar, 2);
            _layout.Add(columns, sidebar, 1);
            _layout.OverrideResourceValue(group, Control.TemplateProperty, theme.AnimationTemplate("FormGroup"));
            _layout.MoveToContent(originalSidebar, scroll, group);
            TextureSections(stack);
            var splitter = new GridSplitter();
            Grid.SetColumn(splitter, 1);
            _layout.Add(columns, splitter, 2);
            Gutter(columns, splitter, false, [], [sidebar]);
            AccentWorkspace = new Workspace(canvas, splitter);
        }

        private void TextureSections(StackPanel stack)
        {
            var original = stack.Children.OfType<FrameworkElement>().ToArray();
            var info = NewSection(stack, "TextureInfo", 0, _layout);
            var channels = NewSection(stack, "Channels", 1, _layout);
            var detail = original.OfType<Button>().Single();
            foreach (var row in original.TakeWhile(item => item != detail).Cast<StackPanel>())
            {
                var labels = row.Children.OfType<Label>().ToArray();
                _layout.Collapse(labels[1]);
                _layout.Set(labels[0], FrameworkElement.WidthProperty, 98d);
                _layout.Set(labels[0], Control.PaddingProperty, new Thickness(0, 2, 5, 2));
                _layout.Set(labels[2], Control.PaddingProperty, new Thickness(0, 2, 0, 2));
                _layout.Move(stack, info, row, info.Children.Count);
            }
            _layout.Move(stack, info, detail, info.Children.Count);
            new AnimationEditorForms(theme, _layout).Primary(detail);
            _layout.Set(detail, FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));
            foreach (var row in original.SkipWhile(item => item != detail).Skip(1).Cast<StackPanel>())
            {
                var choice = row.Children.OfType<StackPanel>().Single();
                var radio = choice.Children.OfType<RadioButton>().Single();
                var label = choice.Children.OfType<Label>().Single();
                var image = row.Children.OfType<Image>().Single();
                var face = new Grid();
                face.ColumnDefinitions.Add(new ColumnDefinition());
                face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
                var thumbnail = new Border { CornerRadius = new CornerRadius(5), Width = 72, Height = 72 };
                Clip(thumbnail, 5);
                Grid.SetColumn(thumbnail, 1);
                face.Children.Add(thumbnail);
                _layout.Set(image, FrameworkElement.HeightProperty, double.NaN);
                _layout.Set(image, FrameworkElement.WidthProperty, double.NaN);
                _layout.Set(image, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                _layout.MoveToChild(row, thumbnail, image);
                _layout.Set(label, Control.PaddingProperty, new Thickness(0));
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
                _layout.Set(radio, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
                _layout.Move(choice, channels, radio, channels.Children.Count);
            }
        }

        private void TwuiLayout(Grid grid)
        {
            var hierarchy = (UserControl)grid.Children[0];
            var component = (UserControl)grid.Children[4];
            var scene = (ContentControl)grid.Children[2];
            var splitters = grid.Children.OfType<GridSplitter>().OrderBy(Grid.GetColumn).ToArray();
            _layout.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(260));
            _layout.Set(grid.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 220d);
            _layout.Set(grid.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 100d);
            _layout.Set(grid.ColumnDefinitions[4], ColumnDefinition.WidthProperty, new GridLength(320));
            _layout.Set(grid.ColumnDefinitions[4], ColumnDefinition.MinWidthProperty, 280d);
            var left = Card(grid, hierarchy, "AppearanceTwuiHierarchy");
            var center = Card(grid, scene, "AppearanceVisualWorkspace", workspace: true);
            var right = Card(grid, component, "AppearanceTwuiComponent");
            Gutter(grid, splitters[0], false, [left], [center]);
            Gutter(grid, splitters[1], false, [], [right]);
            AccentWorkspace = new Workspace(center, splitters[1]);
            var hierarchyGrid = (Grid)hierarchy.Content;
            var filter = hierarchyGrid.Children.OfType<DockPanel>().Single();
            _layout.Set(filter, FrameworkElement.MarginProperty, new Thickness(8, 8, 8, 5));
            var filterButton = filter.Children.OfType<Button>().Single();
            _layout.Set(filterButton, FrameworkElement.WidthProperty, double.NaN);
            _layout.Set(filterButton, FrameworkElement.MarginProperty, new Thickness(5, 0, 0, 0));
            ButtonHeight(filterButton, _layout);
            var search = filter.Children.OfType<TextBox>().Single();
            _layout.OverrideResourceValue(search, Control.TemplateProperty, theme.VisualTemplate("VisualSearch"));
            _layout.Set(search, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _layout.Set(search, FrameworkElement.MinHeightProperty, 28d);
            var toggle = hierarchyGrid.Children.OfType<Button>().Single();
            _layout.Set(toggle, FrameworkElement.MarginProperty, new Thickness(8, 5, 8, 8));
            Selection(hierarchyGrid.Children.OfType<TreeView>().Single(), _layout);

            var wrapper = new Grid();
            _layout.WrapContent(component, wrapper);
            var native = wrapper.Children.OfType<DockPanel>().Single();
            _layout.Set(native, DockPanel.LastChildFillProperty, false);
            var scroll = new ScrollViewer { Name = "AppearanceTwuiComponentScroll" };
            Scroll(scroll, _layout, new Thickness(8, 8, 12, 5));
            _details = scroll;
            var panels = new StackPanel();
            scroll.Content = panels;
            _layout.Add(wrapper, scroll, 0);
            var section = NewSection(panels, "Component", 0, _layout);
            _layout.Move(wrapper, section, native, section.Children.Count);
            foreach (var field in native.Children.OfType<AutoAeAttribute>())
            {
                _layout.Set(field, AutoAeAttribute.LabelWidthProperty, 86d);
                _layout.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
                var row = (DockPanel)field.Content;
                _layout.Collapse(row.Children.OfType<Image>().Single());
                var punctuation = row.Children.OfType<TextBlock>().Single(label => label.Text.Trim() == ":");
                _layout.Collapse(punctuation);
                var caption = row.Children.OfType<TextBlock>().First();
                _layout.Set(caption, FrameworkElement.HeightProperty, double.NaN);
                _layout.Set(caption, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
                _layout.Resource(caption, TextBlock.ForegroundProperty, "Appearance.Muted");
            }
        }

        private StackPanel NewSection(Panel parent, string? titleKey, int index, LayoutEdits edits)
        {
            var section = new AnimationEditorForms(theme, edits).Card("AppearanceVisualSection");
            section.Padding = new Thickness(7, 5, 7, 5);
            var fields = new StackPanel();
            section.Child = fields;
            if (titleKey != null)
                fields.Children.Add(new TextBlock
                {
                    Text = Loc(titleKey), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4),
                });
            edits.Add(parent, section, index);
            return fields;
        }
    }
}
