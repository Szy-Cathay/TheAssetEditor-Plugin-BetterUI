using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Shapes;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed class AnimationEditorStyles(ThemeStyles theme)
{
    internal const string HostView = "Editors.Shared.Core.Common.BaseControl.EditorHostView";
    internal const string SceneView = "Editors.Shared.Core.Common.ReferenceModel.SceneObjectView";
    internal const string SuperView = "Editors.SuperView.EditorView";
    internal const string KeyframeView = "AnimationEditor.AnimationKeyframeEditor.EditorView";
    internal const string SkeletonView = "Editor.VisualSkeletonEditor.SkeletonEditor.EditorView";
    internal const string RiderView = "AnimationEditor.MountAnimationCreator.EditorView";
    internal const string RetargetView = "Editors.AnimatioReTarget.Editor.EditorView";

    private readonly ILogger _logger = Logging.Create<AnimationEditorStyles>();
    private readonly Dictionary<UserControl, HostLayout?> _hosts = [];
    private static readonly ConditionalWeakTable<object, Selection> Selections = new();

    public bool Apply(UserControl host)
    {
        if (_hosts.TryGetValue(host, out var existing))
        {
            existing?.Refresh();
            return existing != null;
        }

        if (EditorSurfaceStyles.Descendants(host).OfType<UserControl>().FirstOrDefault(view => view.GetType().FullName is
                SuperView or KeyframeView or SkeletonView or RiderView or RetargetView) is not { } editor)
            return false;

        var layout = new HostLayout(host, editor, theme, Selections.GetOrCreateValue(host.DataContext ?? host));
        host.Unloaded += OnUnloaded;
        try
        {
            layout.Attach();
            layout.Refresh();
            _hosts.Add(host, layout);
            return true;
        }
        catch (Exception error)
        {
            layout.Restore();
            _hosts.Add(host, null);
            _logger.Here().Error(error, "Could not arrange the animation workspace {Editor}", editor.GetType().FullName);
            return false;
        }
    }

    public void Restore()
    {
        foreach (var host in _hosts.Keys.ToArray())
            Detach(host);
    }

    private void OnUnloaded(object sender, RoutedEventArgs args) => Detach((UserControl)sender);

    private void Detach(UserControl host)
    {
        host.Unloaded -= OnUnloaded;
        if (_hosts.Remove(host, out var layout))
            layout?.Restore();
    }

    internal static string Loc(string key) => (string)new LocExtension("Appearance.AnimationEditors." + key).ProvideValue(null!);

    internal static GridSplitter? Gutter(Grid grid) => grid.Children.OfType<GridSplitter>()
        .SingleOrDefault(splitter => Grid.GetColumn(splitter) == 1);

    private sealed class Selection
    {
        public int Index { get; set; } = 1;
    }

    private sealed class HostLayout(UserControl host, UserControl editor, ThemeStyles theme, Selection selection)
    {
        private readonly LayoutEdits _layout = new();
        private readonly LayoutEdits _realized = new();
        private readonly HashSet<FrameworkElement> _formatted = [];
        private AnimationEditorForms Forms => new(theme, _layout);
        private Grid _sidebar = null!;
        private Expander _scene = null!;
        private Panel _native = null!;
        private Grid _workflow = null!;
        private readonly List<FrameworkElement> _pages = [];

        public void Attach()
        {
            if (host.Content is not Grid { ColumnDefinitions.Count: 3 } grid ||
                Gutter(grid) is not { } gutter ||
                grid.Children is not [Menu camera, ContentControl _, GridSplitter _, Grid sidebar, UserControl player] ||
                sidebar.Children is not [Expander { Content: ListView list } scene, Rectangle divider, ScrollViewer scroll] ||
                editor.Content is not Panel native)
                throw new InvalidOperationException("The native EditorHostView layout has changed.");

            _sidebar = sidebar;
            _scene = scene;
            _native = native;
            PolishShell(grid, camera, gutter, scroll);
            _layout.Collapse(divider);
            _layout.Set(scene, Control.TemplateProperty, theme.KitbashTemplate("OpenFieldSection"));
            _layout.Set(list, Control.TemplateProperty, theme.AnimationTemplate("SceneItems"));
            _layout.Set(list, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            new AnimationEditorPlayer(theme, _layout).Apply(player);

            _workflow = new Grid { Name = "AppearanceAnimationWorkflow" };
            _workflow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _workflow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _workflow.RowDefinitions.Add(new RowDefinition());
            _workflow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _layout.WrapContent(editor, _workflow);
            _layout.Set(_native, Grid.RowProperty, 2);
            switch (editor.GetType().FullName)
            {
                case SuperView: Super(); break;
                case KeyframeView: Keyframe(); break;
                case SkeletonView: Skeleton(); break;
                case RiderView: Rider(); break;
                case RetargetView: Retarget(); break;
            }
        }

        public void Refresh()
        {
            var forms = new AnimationEditorForms(theme, _realized);
            foreach (var view in EditorSurfaceStyles.Descendants(host).OfType<UserControl>().ToArray())
            {
                if (!_formatted.Add(view))
                    continue;
                if (view.GetType().FullName == SceneView)
                    forms.Scene(view);
                else if (view.GetType().FullName == "Shared.Ui.BaseDialogs.MathViews.Vector3View" &&
                         view.DataContext?.GetType().Name is not ("VectorAttributeViewModel" or "OrientationAttributeViewModel"))
                    forms.Vector(view);
                else if (editor.GetType().FullName == RiderView && view != editor &&
                    (view.GetType().Namespace?.StartsWith("AnimationEditor.MountAnimationCreator", StringComparison.Ordinal) ?? false))
                    forms.RiderSubview(view);
            }
        }

        public void Restore()
        {
            _realized.Restore();
            _layout.Restore();
        }

        private void PolishShell(Grid grid, Menu camera, GridSplitter gutter, ScrollViewer scroll)
        {
            _layout.Set(grid.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 268d);
            _layout.Set(camera, FrameworkElement.HeightProperty, 24d);
            _layout.Set(camera, FrameworkElement.MinHeightProperty, 0d);
            _layout.Set(camera, Control.PaddingProperty, new Thickness(6, 0, 0, 0));
            _layout.Resource(camera, Control.BackgroundProperty, "Appearance.Surface.Panel");
            var rule = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            rule.SetResourceReference(Border.BackgroundProperty, "Appearance.Divider");
            Grid.SetRow(rule, Grid.GetRow(camera));
            _layout.Add(grid, rule, grid.Children.Count);

            var surface = new Border { Name = "AppearanceEditorHostSidebarSurface", CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            surface.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
            var card = new Border
            {
                Name = "AppearanceEditorHostSidebarCard", CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1), IsHitTestVisible = false, SnapsToDevicePixels = true,
            };
            card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
            foreach (var border in new[] { surface, card })
            {
                Grid.SetColumn(border, Grid.GetColumn(_sidebar));
                Grid.SetRow(border, Grid.GetRow(_sidebar));
                Grid.SetRowSpan(border, Grid.GetRowSpan(_sidebar));
            }
            _layout.Add(grid, surface, 0);
            _layout.Add(grid, card, grid.Children.Count);
            Panel.SetZIndex(card, 1);
            new SplitterEdge(grid, card, left: true, _layout).Splitter = gutter;
            _layout.Set(scroll, Grid.RowProperty, 0);
            _layout.Set(scroll, Grid.RowSpanProperty, _sidebar.RowDefinitions.Count);
            _layout.Set(scroll, FrameworkElement.MarginProperty, new Thickness(1));
            _layout.Set(scroll, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            _layout.Set(scroll, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            _layout.Set(scroll, Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch);
            if (scroll.Content is DockPanel { Children: [ContentControl presenter] })
                _layout.Set(presenter, Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch);
        }

        private void Super()
        {
            if (_native is not DockPanel { Children: [Border toolbar, Expander effects, Expander problems, TabControl metadata] })
                throw new InvalidOperationException("The Super View inspector has changed.");
            Forms.Super(toolbar, effects, problems, metadata);
            _layout.Set(effects, FrameworkElement.NameProperty, "AppearanceSuperViewEffects");
            AddScenePage();
            var page = new Border { Margin = new Thickness(8) };
            Grid.SetRow(page, 2);
            _layout.Add(_workflow, page, _workflow.Children.Count);
            _layout.MoveToChild(_workflow, page, _native);
            _pages.Add(page);
            Tabs("Scene", "Metadata");
        }

        private void Keyframe()
        {
            if (_native is not StackPanel
                {
                    Children: [TextBlock title, WrapPanel mode, TextBlock mount, StackPanel frame,
                        TextBlock dirty, TextBlock noAnimation, Expander options, Expander frames, Expander bones,
                        Expander copy, Expander clipboard, Expander interpolation, Separator separator, UniformGrid save]
                })
                throw new InvalidOperationException("The keyframe inspector has changed.");

            _layout.Collapse(title);
            _layout.Collapse(separator);
            var status = new StackPanel();
            AddStrip(status, 0, "AppearanceKeyframeStatus");
            var statusRow = new DockPanel();
            var modeLabel = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(8, 0, 0, 0),
            };
            var modeStyle = new Style(typeof(TextBlock));
            modeStyle.Setters.Add(new Setter(TextBlock.TextProperty, Loc("SingleModel")));
            var riding = new DataTrigger { Binding = new Binding("WithMount"), Value = true };
            riding.Setters.Add(new Setter(TextBlock.TextProperty, Loc("RiderAndMount")));
            modeStyle.Triggers.Add(riding);
            modeLabel.Style = modeStyle;
            modeLabel.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            DockPanel.SetDock(modeLabel, Dock.Right);
            statusRow.Children.Add(modeLabel);
            status.Children.Add(statusRow);
            Move(frame, statusRow);
            foreach (var message in new[] { dirty, noAnimation })
            {
                Move(message, status);
                _layout.Resource(message, TextBlock.ForegroundProperty, "Appearance.Warning");
            }
            _layout.Set(frame, Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
            _layout.Set(frame, FrameworkElement.NameProperty, "AppearanceKeyframeFrame");
            // Keep the mode switch and its native bindings together with the scene cards.
            AddScenePage(mode, mount);
            AddFormPage("AppearancePosePage", bones, frames, options);
            AddFormPage("AppearanceReusePage", copy, clipboard, interpolation);
            Footer(save);
            Forms.Fields(_workflow);
            Tabs("Scene", "Pose", "Reuse");
        }

        private void Skeleton()
        {
            if (_native is not DockPanel
                {
                    Children: [Label title, Grid assets, TreeView tree, Grid actions,
                        GroupBox settings, GroupBox bone, UniformGrid history, Button save]
                })
                throw new InvalidOperationException("The skeleton inspector has changed.");

            _layout.Collapse(_scene);
            _layout.Collapse(title);
            var panel = new StackPanel();
            var scroller = AddScroll(panel, "AppearanceSkeletonBody");
            var assetsCard = Forms.Card("AppearanceSkeletonAssets");
            assetsCard.Child = new Grid();
            _layout.Add(panel, assetsCard, panel.Children.Count);
            Move(assets, (Grid)assetsCard.Child);
            Forms.SpaceVisibilityChecks(assets);
            _layout.Set(assets.ColumnDefinitions[4], ColumnDefinition.MinWidthProperty, 64d);
            foreach (var originalPath in assets.Children.OfType<TextBlock>().ToArray())
            {
                var fileName = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                };
                var fullPath = new Binding(nameof(TextBlock.Text)) { Source = originalPath };
                fileName.SetBinding(TextBlock.TextProperty, new Binding(nameof(TextBlock.Text))
                {
                    Source = originalPath, Converter = new FileNameConverter(),
                });
                fileName.SetBinding(FrameworkElement.ToolTipProperty, fullPath);
                Grid.SetRow(fileName, Grid.GetRow(originalPath));
                Grid.SetColumn(fileName, Grid.GetColumn(originalPath));
                _layout.Collapse(originalPath);
                _layout.Add(assets, fileName, assets.Children.Count);
            }

            var boneList = new StackPanel();
            var treeCard = Forms.Card("AppearanceSkeletonTree");
            treeCard.Child = boneList;
            _layout.Add(panel, treeCard, panel.Children.Count);
            Move(tree, boneList);
            Move(actions, boneList);
            Forms.Tree(tree, 180, skeletonSelection: true);
            _layout.Bind(tree, FrameworkElement.HeightProperty, new System.Windows.Data.Binding(nameof(ScrollViewer.ViewportHeight))
            {
                Source = scroller, Converter = new TreeHeight(),
            });
            _layout.Set(actions, FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));

            Forms.Group(_native, bone, panel, expanded: true, "AppearanceSelectedBone");
            Forms.Group(_native, settings, panel, expanded: false, "AppearanceSkeletonSettings");
            Forms.Fields(panel);

            var footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            AddStrip(footer, 3, "AppearanceAnimationFooter");
            Move(history, footer);
            Move(save, footer);
            _layout.Set(save, Grid.ColumnProperty, 1);
            _layout.Set(save, FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));
            Forms.Primary(save);
        }

        private void Rider()
        {
            if (_native is not StackPanel { Children: [TextBlock title, Expander intro, TabControl modes, UserControl _, UserControl _, Button reset] })
                throw new InvalidOperationException("The rider inspector has changed.");

            _layout.Collapse(title);
            _layout.Set(intro, Expander.IsExpandedProperty, false);
            Forms.Section(intro);
            Forms.NativeTabs(modes, ["MountChange", "AttachedMountChange", "AttachConversion"]);
            Forms.RiderAction(reset);
            _layout.Set(reset, ContentControl.ContentTemplateProperty, theme.AnimationDataTemplate("ResetLabel"));
            _layout.Set(reset, FrameworkElement.HeightProperty, 28d);
            _layout.Set(reset, FrameworkElement.MarginProperty, new Thickness(2, 3, 2, 8));
            _layout.Set(reset, FrameworkElement.NameProperty, "AppearanceRiderReset");
            // Move the complete native stack once, retaining its resource and namescope owners.
            var scroll = NewScroll("AppearanceRiderBody");
            _layout.Add(_workflow, scroll, _workflow.Children.Count);
            _layout.MoveToContent(_workflow, scroll, _native);
            AddScenePage();
            _pages.Add(scroll);
            Tabs("Scene", "RiderWork");
        }

        private void Retarget()
        {
            if (_native is not DockPanel { Children: [UserControl settings, Button apply, Button save, Button mapping, UserControl bones] } ||
                bones.Content is not Expander { Content: Grid boneGrid } boneSection ||
                boneGrid.Children is not [TreeView tree, UserControl selected])
                throw new InvalidOperationException("The retarget inspector has changed.");

            AddScenePage();
            AddFormPage("AppearanceRetargetSettings", settings);
            var bonePage = new Grid { Margin = new Thickness(8) };
            Grid.SetRow(bonePage, 2);
            _layout.Add(_workflow, bonePage, _workflow.Children.Count);
            _pages.Add(bonePage);
            Move(bones, bonePage);
            _layout.Set(boneSection, Control.TemplateProperty, theme.KitbashTemplate("OpenFieldSection"));
            _layout.Set(boneGrid, FrameworkElement.MarginProperty, new Thickness(0));
            _layout.Set(boneGrid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            _layout.Set(boneGrid.ColumnDefinitions[1], ColumnDefinition.WidthProperty, new GridLength(0));
            _layout.Set(boneGrid.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
            var secondRow = new RowDefinition { Height = GridLength.Auto };
            boneGrid.RowDefinitions.Add(secondRow);
            _layout.OnRestore(() => boneGrid.RowDefinitions.Remove(secondRow));
            Forms.Tree(tree, minimumHeight: 100);
            var treeCard = _layout.Gate(boneGrid, tree);
            Forms.StyleCard(treeCard);
            _layout.Set(treeCard, FrameworkElement.MarginProperty, new Thickness(0));
            _layout.Set(selected, Grid.ColumnProperty, 0);
            _layout.Set(selected, Grid.RowProperty, 1);
            _layout.Set(selected, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
            Forms.SelectedBone(selected);
            Forms.Fields(settings);
            Forms.Fields(selected);

            var footer = new UniformGrid { Rows = 1 };
            AddStrip(footer, 3, "AppearanceAnimationFooter");
            foreach (var button in new[] { mapping, apply, save })
            {
                Move(button, footer);
                _layout.Set(button, ContentControl.ContentTemplateProperty, theme.AnimationDataTemplate("ActionLabel"));
                _layout.Set(button, FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0));
            }
            Forms.Primary(save);
            Tabs("Scene", "Transfer", "Bones");
        }

        private void AddScenePage(params FrameworkElement[] leading)
        {
            var content = new StackPanel();
            _pages.Add(AddScroll(content, "AppearanceScenePage"));
            foreach (var item in leading)
                Move(item, content);
            _layout.Move(_sidebar, content, _scene, content.Children.Count);
        }

        private void AddFormPage(string name, params FrameworkElement[] fields)
        {
            var content = new StackPanel();
            _pages.Add(AddScroll(content, name));
            foreach (var field in fields)
                Move(field, content);
        }

        private void Footer(UniformGrid buttons)
        {
            var container = new Grid();
            AddStrip(container, 3, "AppearanceAnimationFooter");
            Move(buttons, container);
            Forms.Primary((Button)buttons.Children[0]);
        }

        private void AddStrip(Panel content, int row, string name)
        {
            var border = new Border
            {
                Name = name, Child = content, Padding = new Thickness(8, 5, 8, 5),
                BorderThickness = row == 0 ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0),
            };
            border.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
            Grid.SetRow(border, row);
            _layout.Add(_workflow, border, _workflow.Children.Count);
        }

        private ScrollViewer AddScroll(Panel content, string name)
        {
            var scroll = NewScroll(name);
            scroll.Content = content;
            _layout.Add(_workflow, scroll, _workflow.Children.Count);
            return scroll;
        }

        private ScrollViewer NewScroll(string name)
        {
            var scroll = new ScrollViewer
            {
                Name = name, Template = theme.AnimationTemplate("SidebarScrollViewer"),
                Padding = new Thickness(8, 8, 12, 8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            Grid.SetRow(scroll, 2);
            return scroll;
        }

        private void Move(FrameworkElement item, Panel destination) =>
            _layout.Move(_native, destination, item, destination.Children.Count);

        private void Tabs(params string[] keys)
        {
            var tabs = new TabControl { Name = "AppearanceAnimationTabs", Template = theme.KitbashTemplate("InspectorTabs"), Focusable = false };
            foreach (var key in keys)
                tabs.Items.Add(new TabItem { Header = Loc(key), Tag = key, Style = theme.KitbashTabStyle });
            Grid.SetRow(tabs, 1);
            tabs.SelectedIndex = Math.Clamp(selection.Index, 0, _pages.Count - 1);
            Select();
            _layout.Add(_workflow, tabs, _workflow.Children.Count);
            tabs.SelectionChanged += Changed;
            _layout.OnRestore(() => tabs.SelectionChanged -= Changed);

            void Changed(object sender, SelectionChangedEventArgs args)
            {
                if (ReferenceEquals(args.Source, tabs) && tabs.SelectedIndex >= 0)
                    Select();
            }

            void Select()
            {
                selection.Index = tabs.SelectedIndex;
                for (var index = 0; index < _pages.Count; index++)
                {
                    var page = _pages[index];
                    var visibility = index == selection.Index ? Visibility.Visible : Visibility.Collapsed;
                    page.SetCurrentValue(UIElement.VisibilityProperty, visibility);
                }
                if (tabs.SelectedItem is TabItem selected)
                    selected.BringIntoView();
            }
        }

        // Reserve the asset, bone (including v0.80 viewport tools) and collapsed settings rows.
        private sealed class TreeHeight : System.Windows.Data.IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                value is double height && double.IsFinite(height) ? Math.Clamp(height - 394, 145, 400) : 240d;

            public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                System.Windows.Data.Binding.DoNothing;
        }
    }
}
