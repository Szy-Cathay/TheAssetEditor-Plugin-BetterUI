using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Settings;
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
            if (cinematic && tree.Name == "ComponentTree")
                EditorContextMenus.CinematicTree(tree, _layout);
            _details = (ScrollViewer)groups[1].Content;
            _layout.Set(_details, FrameworkElement.NameProperty, "AppearanceVisualDetailsScroll");
            _layout.Set(_details, FrameworkElement.MaxHeightProperty, double.PositiveInfinity);
            Scroll(_details, _layout, new Thickness(8, 7, 12, 7));
            Selection(tree, _layout);
            _layout.Set(main.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, cinematic ? 240d : 140d);
            _layout.Set(main.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 280d);
            _layout.Set(main.ColumnDefinitions[2], ColumnDefinition.WidthProperty, new GridLength(cinematic ? 342 : 328));
            _layout.Set(sidebar.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(cinematic ? 0.38 : 0.32, GridUnitType.Star));
            _layout.Set(sidebar.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(cinematic ? 0.62 : 0.68, GridUnitType.Star));
            _layout.Set(sidebar.RowDefinitions[0], RowDefinition.MinHeightProperty, 72d);
            _layout.Set(sidebar.RowDefinitions[2], RowDefinition.MinHeightProperty, 94d);
            Section(groups[0], "AppearanceVisualTreeSection");
            Section(groups[1], "AppearanceVisualDetailsSection");
            _layout.Set(tree, FrameworkElement.MarginProperty, new Thickness(6, 4, 6, 3));

            // Keep the camera mask and the D3D image together behind every floating panel.
            _layout.Move(main, root, viewport, 0);
            var bottom = SceneBottom(root, cinematic, out var timelineSplitter);
            var overlay = new SceneOverlay(root, viewport, 1, cinematic ? "Csc" : "Bmd", theme, _layout);
            AccentWorkspace = new Workspace(Card((Grid)root.Parent, root, "AppearanceVisualWorkspace", workspace: true));
            _layout.Set(main, FrameworkElement.MarginProperty, new Thickness(10, 10, 10, 0));
            var vertical = main.Children.OfType<GridSplitter>().Single();
            var horizontal = sidebar.Children.OfType<GridSplitter>().Single();
            var sidebarFrame = Card(main, sidebar, "AppearanceVisualSidebar");
            sidebarFrame.Background = null;
            sidebarFrame.BorderThickness = default;
            sidebarFrame.Margin = new Thickness(0, 0, 0, SceneOverlay.Axis);
            Gutter(main, vertical, false, [], [sidebarFrame]);
            vertical.SetCurrentValue(FrameworkElement.MarginProperty, sidebarFrame.Margin);
            Gutter(sidebar, horizontal, true, [], []);
            var treeCard = Card(sidebar, groups[0], "AppearanceVisualTreeCard");
            var detailsCard = Card(sidebar, groups[1], "AppearanceVisualDetailsCard");
            new SplitterEdge(sidebar, detailsCard, left: true, _layout, horizontal: true, followCard: true).Splitter = horizontal;

            if (cinematic)
                CscLayout(root, main, tree, groups, toolbar);
            else
                BmdLayout(root, main, tree, groups, toolbar, bottom, _details);
            var rail = SceneToolRail(toolbar, cinematic);
            SceneGizmo(rail.ToolBars.Single());
            if (cinematic)
            {
                var camera = rail.ToolBars.Single().Items.OfType<Button>().Single(b => Command(b) == "LookThroughCameraCommand");
                _layout.Bind(camera, FrameworkElement.TagProperty, CscBinding("IsLookingThroughCamera", "Camera"));
            }
            Toolbar(toolbar);
            FloatToolbar(root, main, toolbar, overlay, new Thickness(0));
            var railCard = SceneOverlay.PanelCard("AppearanceSceneRail");
            railCard.Child = rail;
            railCard.HorizontalAlignment = HorizontalAlignment.Left;
            railCard.VerticalAlignment = VerticalAlignment.Top;
            railCard.Margin = new Thickness(0, 46, 0, 54);
            railCard.Padding = new Thickness(0, 0, 0, KitbashPanelHandles.EndInset);
            Grid.SetRowSpan(railCard, 3);
            _layout.Add(main, railCard, main.Children.Count);
            overlay.Handles.Add(KitbashPanel.Rail, railCard);
            void Pane(Border card, bool hide)
            {
                card.Visibility = hide ? Visibility.Hidden : Visibility.Visible;
                horizontal.Visibility = treeCard.Visibility == Visibility.Visible && detailsCard.Visibility == Visibility.Visible
                    ? Visibility.Visible : Visibility.Hidden;
                vertical.Visibility = treeCard.Visibility == Visibility.Visible || detailsCard.Visibility == Visibility.Visible
                    ? Visibility.Visible : Visibility.Hidden;
            }
            _layout.OnRestore(() =>
            {
                horizontal.Visibility = Visibility.Visible;
                vertical.Visibility = Visibility.Visible;
            });
            overlay.Handles.Add(KitbashPanel.Tree, treeCard, hide => Pane(treeCard, hide));
            // The CSC scene root is editable too. Auto-hiding never changes the user's manual fold setting.
            object? SelectionTarget() => cinematic
                ? ((Grid)_details.Content).Children.OfType<StackPanel>().FirstOrDefault(p => p.Visibility == Visibility.Visible)?.DataContext
                : ((ContentControl)_details.Content).Content;
            var selected = SelectionTarget();
            var foldedDetails = false;
            void SelectionChanged(object? sender, EventArgs e)
            {
                var next = SelectionTarget();
                if (ReferenceEquals(selected, next)) return;
                selected = next;
                _details.ScrollToTop();
                Pane(detailsCard, foldedDetails || selected == null);
            }
            view.LayoutUpdated += SelectionChanged;
            _layout.OnRestore(() => view.LayoutUpdated -= SelectionChanged);
            overlay.Handles.Add(KitbashPanel.Details, detailsCard, hide =>
            {
                foldedDetails = hide;
                Pane(detailsCard, hide || selected == null);
            });
            if (cinematic)
            {
                overlay.Handles.Available = part => part is KitbashPanel.Axis or KitbashPanel.Stats ||
                    main.Visibility == Visibility.Visible && (part != KitbashPanel.Details || selected != null);
                CscTimeline(root, main, bottom, timelineSplitter!, overlay);
                return;
            }
            overlay.Handles.Add(KitbashPanel.Status, bottom, hide =>
            {
                if (hide) bottom.Visibility = Visibility.Collapsed;
                else bottom.SetBinding(UIElement.VisibilityProperty, BmdBinding("BmdFile", "Loaded"));
            });
        }

        private void FloatToolbar(Panel source, Grid stage, ToolBar bar, SceneOverlay overlay, Thickness margin)
        {
            var card = SceneOverlay.PanelCard("AppearanceSceneTools");
            card.HorizontalAlignment = HorizontalAlignment.Left;
            card.VerticalAlignment = VerticalAlignment.Top;
            card.MinHeight = 36;
            card.Padding = new Thickness(0, 0, KitbashPanelHandles.EndInset, 0);
            card.Margin = margin;
            Grid.SetRowSpan(card, Math.Max(1, stage.RowDefinitions.Count));
            _layout.Add(stage, card, stage.Children.Count);
            _layout.MoveToChild(source, card, bar);
            overlay.Handles.Add(KitbashPanel.Tools, card);
        }

        private ToolBarTray SceneToolRail(ToolBar toolbar, bool cinematic)
        {
            var rail = new ToolBarTray { Name = "AppearanceVisualToolRail", Orientation = Orientation.Vertical,
                IsLocked = true, Width = 39, Background = Brushes.Transparent };
            var band = new ToolBar();
            rail.ToolBars.Add(band);

            var actions = toolbar.Items.OfType<Button>().ToArray();
            if (!cinematic)
            {
                var saveIndex = toolbar.Items.IndexOf(actions.Single(button => Command(button) == "SaveCommand"));
                _layout.MoveItem(toolbar, toolbar, actions.Single(button => Command(button) == "ExportCommand"), saveIndex + 1);
            }
            Move("GizmoOffCommand", MaterialIconKind.CursorDefaultOutline);
            Move("GizmoTranslateCommand", MaterialIconKind.ArrowAll);
            Move("GizmoRotateCommand", MaterialIconKind.RotateOrbit);
            Move("GizmoScaleCommand", MaterialIconKind.ArrowExpand);
            if (cinematic)
            {
                Move("FocusSelectedCommand", MaterialIconKind.Crosshairs);
                Move("LookThroughCameraCommand", MaterialIconKind.CameraOutline);
                Move("ResetViewCommand", MaterialIconKind.Restore);
            }
            ToolBand(band, vertical: true);
            return rail;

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

        private Border SceneBottom(Grid root, bool cinematic, out GridSplitter? splitter)
        {
            var status = root.Children.OfType<StatusBar>().Single();
            var bottom = SceneOverlay.PanelCard(cinematic ? "AppearanceCscTimeline" : "AppearanceBmdStatus");
            bottom.Margin = new Thickness(10, 0, 10, 10);
            bottom.Padding = new Thickness(KitbashPanelHandles.EndInset, 0, 4, 0);
            bottom.MinHeight = 30;
            SceneOverlay.Round(bottom, _layout);
            Grid.SetRow(bottom, cinematic ? 3 : 2);
            _layout.Add(root, bottom, root.Children.Count);
            splitter = null;
            if (!cinematic)
            {
                _layout.MoveToChild(root, bottom, status);
                return bottom;
            }
            if (_details?.Content is Grid details)
                foreach (var panel in details.Children.OfType<StackPanel>())
                    _layout.RemoveResource(panel.Resources, typeof(TextBox));

            var timeline = root.Children.OfType<Grid>().Single(grid => Grid.GetRow(grid) == 2);
            var newRow = new RowDefinition { Height = new GridLength(7) };
            root.RowDefinitions.Insert(2, newRow);
            _layout.OnRestore(() => root.RowDefinitions.Remove(newRow));
            _layout.Set(root.RowDefinitions[3], RowDefinition.HeightProperty, new GridLength(276));
            _layout.Set(timeline.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
            _layout.Set(timeline.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(146));
            _layout.Set(timeline, FrameworkElement.MarginProperty, new Thickness(3, 0, 3, 0));
            bottom.Padding = new Thickness(6, 1, 6, 7);
            var deck = new DockPanel();
            var transport = new Grid { Margin = new Thickness(3, 2, 3, 0) };
            transport.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(146) });
            transport.ColumnDefinitions.Add(new ColumnDefinition());
            DockPanel.SetDock(transport, Dock.Top);
            deck.Children.Add(transport);
            var plots = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false,
                Template = theme.VisualTemplate("VisualScroll") };
            deck.Children.Add(plots);
            bottom.Child = deck;
            _layout.MoveToContent(root, plots, timeline);
            _layout.Bind(timeline, FrameworkElement.HeightProperty, new Binding("ActualHeight") { Source = plots });
            _layout.Set(timeline, FrameworkElement.MinHeightProperty, 181d);
            CscTransport(status, timeline, transport);
            splitter = new GridSplitter();
            Grid.SetRow(splitter, 2);
            _layout.Add(root, splitter, root.Children.Count);
            Gutter(root, splitter, true, [], [bottom]);
            foreach (var button in Nodes(transport).OfType<Button>())
            {
                if (Command(button) == "PlayPauseCommand")
                    Icon(button, MaterialIconKind.Play, _layout, "IsPlaying");
                else if (Command(button) == "StopCommand")
                    Icon(button, MaterialIconKind.Stop, _layout);
            }
            Selection(timeline.Children.OfType<ListBox>().Single(), _layout);
            return bottom;
        }

        private void Effects(DockPanel root, Grid frame)
        {
            var toolbar = root.Children.OfType<ToolBar>().Single();
            Toolbar(toolbar);
            VfxCaptions(root);
            AccentWorkspace = new Workspace(Card(frame, root, "AppearanceVisualWorkspace", workspace: true));
            var loadArea = root.Children.OfType<Grid>().Single();
            var panels = loadArea.Children.OfType<Grid>().Single();
            var native = panels.Children.OfType<FrameworkElement>().Where(item => item is not GridSplitter).ToArray();
            var previewGrid = (Grid)native[2];
            var error = loadArea.Children.OfType<TextBlock>().Single();
            _layout.Set(error, Panel.ZIndexProperty, 1);
            _layout.Set(error, FrameworkElement.MarginProperty, new Thickness(12, 60, 12, 12));
            _layout.Set(error, UIElement.IsHitTestVisibleProperty, false);
            VfxStart(loadArea, toolbar, error);
            loadArea.RowDefinitions.Add(new RowDefinition());
            loadArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _layout.OnRestore(loadArea.RowDefinitions.Clear);
            _layout.Move(panels, loadArea, previewGrid, 0);
            var overlay = new SceneOverlay(loadArea, previewGrid, 0, "Vfx", theme, _layout);
            var preview = Card(loadArea, previewGrid, "AppearanceVfxPreview");
            preview.BorderThickness = default;
            Panel.SetZIndex(preview, -1);
            FloatToolbar(root, loadArea, toolbar, overlay, new Thickness(10, 10, 10, 0));

            // The original visibility binding still controls the editor's ready/error state.
            _layout.Set(panels, FrameworkElement.MarginProperty, new Thickness(10, 56, 10, SceneOverlay.Axis));
            _layout.Set(panels.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(254));
            _layout.Set(panels.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 150d);
            _layout.Set(panels.ColumnDefinitions[2], ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            _layout.Set(panels.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 80d);
            _layout.Set(panels.ColumnDefinitions[4], ColumnDefinition.WidthProperty, new GridLength(420));
            _layout.Set(panels.ColumnDefinitions[4], ColumnDefinition.MinWidthProperty, 300d);
            var effects = (TreeView)native[0];
            Selection(effects, _layout);
            _layout.Set(effects, ItemsControl.ItemTemplateProperty, theme.VisualDataTemplate("VfxNode"));
            var tree = SceneOverlay.PanelCard("AppearanceVisualTreeCard");
            _layout.Add(panels, tree, 0);
            tree.Padding = new Thickness(6, 0, 6, 5);
            var treeTitle = new TextBlock { Text = VfxDisplay.Text("TreeTitle"), Height = 24, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(26, 4, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            var treeBody = new DockPanel();
            DockPanel.SetDock(treeTitle, Dock.Top);
            treeBody.Children.Add(treeTitle);
            tree.Child = treeBody;
            _layout.Move(panels, treeBody, native[0], 1);

            var inspector = (DockPanel)native[1];
            _details = inspector.Children.OfType<ScrollViewer>().Single();
            _layout.Set(_details, FrameworkElement.NameProperty, "AppearanceVfxInspectorScroll");
            Scroll(_details, _layout, new Thickness(3, 2, 12, 5));
            VfxInspector(inspector, _details, effects);
            var properties = Card(panels, inspector, "AppearanceVfxInspector");
            Grid.SetColumn(properties, 4);
            properties.Padding = new Thickness(6, 4, 6, 4);
            var splitters = panels.Children.OfType<GridSplitter>().OrderBy(Grid.GetColumn).ToArray();
            Gutter(panels, splitters[0], false, [tree], []);
            Gutter(panels, splitters[1], false, [], [properties]);
            overlay.Handles.Add(KitbashPanel.Effects, tree, hide => Pane(tree, splitters[0], hide));
            overlay.Handles.Add(KitbashPanel.Details, properties, hide => VfxDetailsVisibility(properties, splitters[1], hide));
            _layout.OnRestore(() =>
            {
                foreach (var splitter in splitters) splitter.ClearValue(UIElement.VisibilityProperty);
            });
            static void Pane(Border panel, GridSplitter splitter, bool hide) =>
                panel.Visibility = splitter.Visibility = hide ? Visibility.Hidden : Visibility.Visible;

            var deck = PreviewDeck(previewGrid, root, loadArea);
            overlay.Handles.Add(KitbashPanel.Playback, deck, hide =>
                deck.Visibility = hide ? Visibility.Collapsed : Visibility.Visible);
        }

        private Border PreviewDeck(Grid preview, DockPanel root, Grid stage)
        {
            var playback = preview.Children.OfType<DockPanel>().Single();
            var projectile = preview.Children.OfType<WrapPanel>().Single();
            var messages = preview.Children.OfType<ListBox>().Single();
            var status = root.Children.OfType<TextBlock>().Single();
            var deckRows = new StackPanel();
            var deck = SceneOverlay.PanelCard("AppearanceVfxPreviewDeck");
            deck.Margin = new Thickness(10, 0, 10, 10);
            deck.Padding = new Thickness(32, 3, 8, 3);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, BorderThickness = default,
                Padding = default, MaxHeight = 214, Content = deckRows };
            deck.Child = scroll;
            Grid.SetRow(deck, 1);
            _layout.Add(stage, deck, stage.Children.Count);
            _layout.Move(preview, deckRows, playback, 0);
            _layout.Move(preview, deckRows, projectile, 1);
            _layout.Move(preview, deckRows, messages, 2);
            _layout.Move(root, deckRows, status, 3);
            _layout.Set(playback, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
            _layout.Set(projectile, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 0));
            _layout.Set(messages, ItemsControl.ItemTemplateProperty, theme.VisualDataTemplate("VfxDiagnostic"));
            _layout.Set(messages, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 0));
            _layout.Rebind(status, TextBlock.TextProperty, VfxBinding("Status", "Message"));
            _layout.Resource(status, TextBlock.ForegroundProperty, "Appearance.Muted");
            _layout.Set(status, FrameworkElement.MarginProperty, new Thickness(3, 4, 4, 2));
            _layout.Bind(status, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = status });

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
            _layout.Add(playback, top, 0);
            _layout.Add(playback, scrub, 1);
            _layout.Set(slider, FrameworkElement.MinWidthProperty, 92d);
            _layout.Set(slider, FrameworkElement.MinHeightProperty, 26d);
            _layout.Set(slider, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));

            var motion = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 12, 0) };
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
                    _layout.Set(action, FrameworkElement.MarginProperty,
                        new Thickness(command == "OpenRenderSettingsCommand" ? 10 : 2, 0, 0, 0));
                }
                else if (ReferenceEquals(group, actions))
                {
                    var label = (TextBlock)item;
                    _layout.Set(label, FrameworkElement.MaxWidthProperty, 160d);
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
            return deck;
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
                    Text = Loc(titleKey), FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 0, 4),
                });
            edits.Add(parent, section, index);
            return fields;
        }
    }
}
