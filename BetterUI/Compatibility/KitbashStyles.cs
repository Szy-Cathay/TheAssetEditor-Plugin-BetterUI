using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Material.Icons;
using Material.Icons.WPF;
using Serilog;
using Shared.CoreLog;
using Shared.Ui.BaseDialogs;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashStyles(ThemeStyles theme, Action requestScan)
{
    public const string ViewName = "Editors.KitbasherEditor.Core.KitbasherView";
    private readonly ILogger _logger = Logging.Create<KitbashStyles>();
    private readonly Dictionary<UserControl, KitbashView> _views = [];
    private readonly HashSet<UserControl> _incompatible = [];

    public void Apply(UserControl root)
    {
        if (_incompatible.Contains(root))
            return;
        try
        {
            if (!_views.TryGetValue(root, out var view))
            {
                view = new KitbashView(root, theme, requestScan, _logger);
                _views.Add(root, view);
                root.Unloaded += Unloaded;
                view.Attach();
            }
            view.Refresh();
        }
        catch (Exception error)
        {
            Detach(root);
            _incompatible.Add(root);
            root.Unloaded += Unloaded;
            _logger.Here().Error(error, "Could not arrange the Kitbash workspace");
        }
    }

    public void Restore()
    {
        foreach (var root in _views.Keys.ToArray())
            Detach(root);
        foreach (var root in _incompatible.ToArray())
            Detach(root);
    }

    private void Unloaded(object sender, RoutedEventArgs args) => Detach((UserControl)sender);

    private void Detach(UserControl root)
    {
        root.Unloaded -= Unloaded;
        _incompatible.Remove(root);
        if (!_views.Remove(root, out var view))
            return;
        view.Restore();
    }

    internal static string Loc(string name) =>
        (string)new LocExtension("Appearance.Kitbash." + name).ProvideValue(null!);

    internal static MaterialIcon Icon(MaterialIconKind kind, double size) =>
        new() { Kind = kind, Width = size, Height = size, IsHitTestVisible = false };

    private sealed class KitbashView(UserControl root, ThemeStyles theme, Action requestScan, ILogger logger)
    {
        private static readonly IReadOnlyDictionary<string, MaterialIconKind> ActionIcons = new Dictionary<string, MaterialIconKind>
        {
            ["SaveCommand"] = MaterialIconKind.ContentSaveOutline,
            ["BrowseForReferenceCommand"] = MaterialIconKind.FolderOpenOutline,
            ["UndoCommand"] = MaterialIconKind.UndoVariant,
            ["DivideSubMeshCommand"] = MaterialIconKind.VectorDifference,
            ["MergeObjectsCommand"] = MaterialIconKind.VectorCombine,
            ["DuplicateObjectCommand"] = MaterialIconKind.ContentCopy,
            ["DeleteObjectCommand"] = MaterialIconKind.DeleteOutline,
            ["CreateStaticMeshCommand"] = MaterialIconKind.Snowflake,
            ["ReduceMeshCommand"] = MaterialIconKind.TriangleOutline,
            ["OpenMeshFitterToolCommand"] = MaterialIconKind.HumanEdit,
            ["OpenReriggingToolCommand"] = MaterialIconKind.Bone,
            ["OpenPinToolCommand"] = MaterialIconKind.PinOutline,
            ["AssignMaterialFromOtherMeshUiCommand"] = MaterialIconKind.SwapHorizontal,
            ["OpenPhotoStudioCommand"] = MaterialIconKind.CameraOutline,
            ["ConvertFaceToVertexCommand"] = MaterialIconKind.VectorPoint,
            ["ExpandFaceSelectionCommand"] = MaterialIconKind.ArrowExpand,
            ["OpenVertexDebuggerCommand"] = MaterialIconKind.MagnifyScan,
            ["SelectGizmoModeCommand"] = MaterialIconKind.CursorDefaultOutline,
            ["MoveGizmoModeCommand"] = MaterialIconKind.ArrowAll,
            ["RotateGizmoModeCommand"] = MaterialIconKind.RotateOrbit,
            ["ScaleGizmoModeCommand"] = MaterialIconKind.ArrowExpand,
            ["ObjectSelectionModeCommand"] = MaterialIconKind.CubeOutline,
            ["FaceSelectionModeCommand"] = MaterialIconKind.VectorTriangle,
            ["VertexSelectionModeCommand"] = MaterialIconKind.ChartScatterPlot,
            ["ToggleViewSelectedCommand"] = MaterialIconKind.EyeOutline,
        };

        private readonly LayoutEdits _frame = new();
        private readonly LayoutEdits _realized = new();
        private readonly HashSet<FrameworkElement> _decorated = [];
        private InspectorTransition? _transition;
        private TreeView? _tree;

        public void Attach()
        {
            if (root.Content is not Grid { ColumnDefinitions.Count: 3, RowDefinitions.Count: 5 } grid ||
                grid.Children.OfType<UserControl>().SingleOrDefault(view => view.GetType().Name == "SceneExplorerView")
                    is not { Content: DockPanel outliner } ||
                outliner.Children.OfType<TreeView>().SingleOrDefault() is not { } tree ||
                grid.Children.OfType<UserControl>().SingleOrDefault(view => view.GetType().Name == "SceneItemEditorView")
                    is not { Content: ScrollViewer { Content: ContentControl node } scroll } nodeEditor)
                throw new InvalidOperationException("The native Kitbash pane layout has changed.");

            _frame.Set(grid.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 268d);
            _frame.Set(grid.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(0.32, GridUnitType.Star));
            _frame.Set(grid.RowDefinitions[4], RowDefinition.HeightProperty, new GridLength(0.68, GridUnitType.Star));
            _frame.Resource(outliner, Panel.BackgroundProperty, "Appearance.Surface.Panel");
            AddSidebarCard(grid);
            _tree = tree;
            SetupOutliner(outliner, tree);

            _frame.Resource(scroll, Control.BackgroundProperty, "Appearance.Surface.Panel");
            _frame.Set(node, FrameworkElement.MarginProperty, new Thickness(12));
            _frame.Set(scroll, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            _frame.Set(scroll, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            var tabs = new KitbashInspectorTabs(theme, nodeEditor, _frame);
            _transition = new InspectorTransition(node, scroll, view =>
            {
                var adapter = new KitbashInspector(theme);
                try
                {
                    adapter.Attach(view, tabs, scroll);
                    return adapter.Restore;
                }
                catch
                {
                    adapter.Restore();
                    throw;
                }
            }, type => KitbashInspector.IsNodeView(type.FullName),
                error => logger.Here().Error(error, "Could not adapt the selected Kitbash node"));
            _transition.Attach();

            SetupToolBands(grid);
            requestScan();
        }

        private void AddSidebarCard(Grid grid)
        {
            var surface = new Border { Name = "AppearanceKitbashSidebarSurface", CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            surface.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
            Grid.SetColumn(surface, 2);
            Grid.SetRowSpan(surface, 5);
            _frame.Add(grid, surface, 0);

            var card = new Border
            {
                Name = "AppearanceKitbashSidebarCard", CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1), IsHitTestVisible = false, SnapsToDevicePixels = true,
            };
            card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
            Grid.SetColumn(card, 2);
            Grid.SetRowSpan(card, 5);
            Panel.SetZIndex(card, 1);
            _frame.Add(grid, card, grid.Children.Count);
            new SplitterEdge(grid, card, left: true, _frame).Splitter =
                grid.Children.OfType<GridSplitter>().First(split => Grid.GetColumn(split) == 1);
        }

        private void SetupOutliner(DockPanel outliner, TreeView tree)
        {
            var title = new TextBlock
            {
                Text = Loc("Outliner"), VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold,
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Text");
            var head = new Border
            {
                Name = "AppearanceKitbashOutlinerHeader", Height = 28, Padding = new Thickness(12, 0, 12, 0),
                BorderThickness = new Thickness(0, 0, 0, 1), Child = title,
            };
            head.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
            DockPanel.SetDock(head, Dock.Top);
            // The native multi-select tree releases its subscriptions when unloaded.
            _frame.Add(outliner, head, 0);
            _frame.Set(tree, FrameworkElement.MarginProperty, new Thickness(6, 4, 6, 4));
            _frame.Set(tree, Control.PaddingProperty, new Thickness(0));
            _frame.Set(tree, Control.BorderThicknessProperty, new Thickness(0));
            _frame.Resource(tree, Control.BackgroundProperty, "Appearance.Surface.Panel");
            _frame.Set(tree, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch);
            _frame.Set(tree, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        }

        private void SetupToolBands(Grid grid)
        {
            var menuView = grid.Children.OfType<UserControl>().SingleOrDefault(view => view.GetType().Name == "MenuBarView");
            if (menuView?.Content is DockPanel menu && menu.Children.OfType<ToolBarTray>().SingleOrDefault() is { } top)
            {
                _frame.Set(menu, DockPanel.LastChildFillProperty, false);
                _frame.Resource(menu, Panel.BackgroundProperty, "Appearance.Surface.Panel");
                if (menu.Children.OfType<Menu>().SingleOrDefault() is { } items)
                {
                    _frame.Set(items, FrameworkElement.MinHeightProperty, 0d);
                    _frame.Set(items, FrameworkElement.HeightProperty, 24d);
                    _frame.Set(items, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
                    _frame.Set(items, Control.PaddingProperty, new Thickness(0));
                }
                PatchBand(top, vertical: false);
                var line = Rule();
                line.Height = 1;
                DockPanel.SetDock(line, Dock.Top);
                _frame.Add(menu, line, menu.Children.Count);
            }

            if (grid.Children.OfType<Grid>().FirstOrDefault(pane => pane.Children.OfType<ToolBarTray>().Any()) is not { } viewport)
                return;
            _frame.Set(viewport.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(39));
            PatchBand(viewport.Children.OfType<ToolBarTray>().Single(), vertical: true);
            var sideRule = Rule();
            sideRule.Width = 1;
            sideRule.HorizontalAlignment = HorizontalAlignment.Right;
            _frame.Add(viewport, sideRule, viewport.Children.Count);

            if (viewport.Children.OfType<UserControl>().FirstOrDefault(view =>
                view.GetType().FullName == "Editors.KitbasherEditor.Core.Animation.AnimationPlayerView") is { } player)
                new KitbashAnimationPlayer(theme, _frame).Attach(player);
        }

        private static Border Rule()
        {
            var line = new Border { Name = "AppearanceKitbashToolRule", IsHitTestVisible = false, SnapsToDevicePixels = true };
            line.SetResourceReference(Border.BackgroundProperty, "Appearance.Divider");
            return line;
        }

        private void PatchBand(ToolBarTray tray, bool vertical)
        {
            _frame.Set(tray, ToolBarTray.IsLockedProperty, true);
            _frame.Resource(tray, ToolBarTray.BackgroundProperty, "Appearance.Surface.Panel");
            foreach (var band in tray.ToolBars)
            {
                _frame.Set(band, Control.TemplateProperty, theme.KitbashTemplate("ToolBand"));
                _frame.Set(band, Control.BackgroundProperty, Brushes.Transparent);
                _frame.Set(band, Control.BorderThicknessProperty, new Thickness(0));
                _frame.Set(band, Control.PaddingProperty, vertical ? new Thickness(4, 5, 4, 0) : new Thickness(6, 2, 4, 2));
                if (!vertical)
                    _frame.Set(band, FrameworkElement.MinHeightProperty, 32d);
            }
        }

        public void Refresh()
        {
            foreach (var element in EditorSurfaceStyles.Descendants(root).ToArray())
            {
                if (element is ButtonBase { Content: Image image, DataContext: { } item } button &&
                    item.GetType().FullName is "Editors.KitbasherEditor.Core.MenuSystem.MenuBarButton" or
                        "Editors.KitbasherEditor.Core.MenuSystem.MenuBarGroupButton" && _decorated.Add(button))
                    PatchButton(button, image, item);
                else if (element is Separator separator && Ancestor<ToolBar>(separator) is { } band &&
                    _decorated.Add(separator))
                    PatchToolSeparator(separator, band.Orientation == Orientation.Vertical);
                else if (element is StackPanel row && row.Children is [OptionalRadioButton radio, Image _, Image typeIcon, TextBlock name] &&
                    _tree != null && IsWithin(row, _tree) && _decorated.Add(row))
                    PatchTreeRow(row, radio, typeIcon, name);
            }

        }

        private void PatchButton(ButtonBase button, Image image, object item)
        {
            var action = item.GetType().GetProperty("Action")?.GetValue(item)?.GetType();
            var name = action is { IsGenericType: true } ? action.GenericTypeArguments.FirstOrDefault()?.Name : action?.Name;
            var isSide = Ancestor<ToolBar>(button)?.Orientation == Orientation.Vertical;
            _realized.Set(button, Control.TemplateProperty, theme.KitbashTemplate(button is ToggleButton ? "ToolSwitch" : "ToolButton"));
            _realized.Set(button, Control.PaddingProperty, new Thickness(0));
            _realized.Set(button, Control.BorderThicknessProperty, new Thickness(0));
            _realized.Set(button, FrameworkElement.WidthProperty, isSide ? 30d : 28d);
            _realized.Set(button, FrameworkElement.HeightProperty, 28d);
            _realized.Set(button, FrameworkElement.MinHeightProperty, 0d);
            _realized.Set(button, FrameworkElement.MarginProperty, isSide ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 1, 0));
            _realized.Set(button, ToolTipService.ShowOnDisabledProperty, true);
            if (name != null && ActionIcons.TryGetValue(name, out var kind))
            {
                var glyph = Icon(kind, 17);
                glyph.SetBinding(Control.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
                _realized.Set(button, ContentControl.ContentProperty, glyph);
            }
            else
            {
                _realized.Set(image, FrameworkElement.WidthProperty, 17d);
                _realized.Set(image, FrameworkElement.HeightProperty, 17d);
                _realized.Set(image, UIElement.OpacityProperty, 1d);
            }
        }

        private void PatchToolSeparator(Separator separator, bool vertical)
        {
            _realized.Set(separator, FrameworkElement.LayoutTransformProperty, Transform.Identity);
            _realized.Set(separator, FrameworkElement.MarginProperty, vertical ? new Thickness(0, 4, 0, 6) : new Thickness(5, 0, 5, 0));
            _realized.Set(separator, Control.TemplateProperty, theme.KitbashTemplate(vertical ? "ToolbarHorizontalRule" : "ToolbarVerticalRule"));
        }

        private void PatchTreeRow(StackPanel row, OptionalRadioButton radio, Image typeIcon, TextBlock name)
        {
            _realized.Set(row, FrameworkElement.HeightProperty, 24d);
            if (radio.Style is { } original)
                _realized.Set(radio, FrameworkElement.StyleProperty, theme.ExtendSceneRadio(original));
            if (name.Style is { } nameStyle)
                _realized.Set(name, FrameworkElement.StyleProperty, theme.ExtendSceneName(nameStyle));
            _realized.Set(name, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            if (Ancestor<TreeViewItem>(row) is { } item && item.Template?.FindName("Bd", item) is Border face)
            {
                _realized.Set(face, Grid.ColumnSpanProperty, 2);
                _realized.Set(face, Border.CornerRadiusProperty, new CornerRadius(4));
                _realized.Set(item, Control.BorderThicknessProperty, new Thickness(0));
                _realized.Set(item, Control.PaddingProperty, new Thickness(3, 0, 2, 0));
            }
            var node = row.DataContext?.GetType().GetProperty("Content")?.GetValue(row.DataContext);
            var kind = node?.GetType().Name switch
            {
                "SkeletonNode" => MaterialIconKind.Bone,
                "Rmv2MeshNode" => MaterialIconKind.VectorTriangle,
                "MainEditableNode" or "Rmv2ModelNode" => MaterialIconKind.CubeOutline,
                _ => MaterialIconKind.FolderOutline,
            };
            var glyph = Icon(kind, 15);
            glyph.Margin = new Thickness(4, 0, 3, 0);
            glyph.VerticalAlignment = VerticalAlignment.Center;
            glyph.SetResourceReference(Control.ForegroundProperty, "Appearance.Muted");
            // The host image converter requires its inherited node even when the old image is hidden.
            _realized.Set(typeIcon, UIElement.VisibilityProperty, Visibility.Collapsed);
            _realized.Add(row, glyph, row.Children.IndexOf(typeIcon) + 1);
        }

        public void Restore()
        {
            _transition?.Restore();
            _realized.Restore();
            _frame.Restore();
        }

        private static bool IsWithin(DependencyObject element, DependencyObject root)
        {
            for (var current = VisualTreeHelper.GetParent(element); current != null; current = VisualTreeHelper.GetParent(current))
                if (ReferenceEquals(current, root))
                    return true;
            return false;
        }

        private static T? Ancestor<T>(DependencyObject element) where T : DependencyObject
        {
            for (var current = VisualTreeHelper.GetParent(element); current != null; current = VisualTreeHelper.GetParent(current))
                if (current is T match)
                    return match;
            return null;
        }
    }
}
