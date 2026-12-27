using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationEditorStyles(ThemeStyles theme)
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

    private sealed partial class HostLayout(UserControl host, UserControl editor, ThemeStyles theme, Selection selection)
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
                grid.Children is not [Menu camera, ContentControl viewport, GridSplitter _, Grid sidebar, UserControl player] ||
                sidebar.Children is not [Expander { Content: ListView list } scene, Rectangle divider, ScrollViewer scroll] ||
                editor.Content is not Panel native)
                throw new InvalidOperationException("The native EditorHostView layout has changed.");

            _sidebar = sidebar;
            _scene = scene;
            _native = native;
            var overlay = new SceneOverlay(grid, viewport, 2, editor.GetType().FullName!, theme, _layout);
            PolishShell(grid, camera, gutter, scroll, overlay);
            _layout.Collapse(divider);
            _layout.Set(scene, Control.TemplateProperty, theme.KitbashTemplate("OpenFieldSection"));
            _layout.Set(list, Control.TemplateProperty, theme.AnimationTemplate("SceneItems"));
            _layout.Set(list, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            if (editor.GetType().FullName == SuperView)
                _layout.Set(player, KeyframeDisplay.IsInspectorProperty, true);
            new AnimationEditorPlayer(theme, _layout).Apply(player);
            overlay.Player(grid, player, _layout);

            _workflow = new Grid { Name = "AppearanceAnimationWorkflow" };
            _workflow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _workflow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _workflow.RowDefinitions.Add(new RowDefinition());
            _workflow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _layout.WrapContent(editor, _workflow);
            _layout.Set(_native, Grid.RowProperty, 2);
            switch (editor.GetType().FullName)
            {
                case SuperView: Super(grid, overlay); break;
                case KeyframeView: Keyframe(); break;
                case SkeletonView: Skeleton(); break;
                case RiderView: Rider(); break;
                case RetargetView: Retarget(grid, viewport); break;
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
                    forms.Scene(view, editor.GetType().FullName);
                else if (view.GetType().FullName == "Shared.Ui.BaseDialogs.MathViews.Vector3View" &&
                         view.DataContext?.GetType().Name is not ("VectorAttributeViewModel" or "OrientationAttributeViewModel"))
                    forms.Vector(view);
            }
        }

        public void Restore()
        {
            _realized.Restore();
            _layout.Restore();
        }

        private void PolishShell(Grid grid, Menu camera, GridSplitter gutter, ScrollViewer scroll, SceneOverlay overlay)
        {
            _layout.Set(grid.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, editor.GetType().FullName switch { SuperView => 368d, RetargetView => 352d, _ => 268d });
            _layout.Set(camera, FrameworkElement.HeightProperty, 24d);
            _layout.Set(camera, FrameworkElement.MinHeightProperty, 0d);
            _layout.Set(camera, Grid.ColumnSpanProperty, 3);
            _layout.Set(camera, FrameworkElement.MarginProperty, new Thickness(4, 2, 0, 4));
            _layout.Set(camera, Control.PaddingProperty, new Thickness(0));
            _layout.Set(camera, Control.BackgroundProperty, Brushes.Transparent);
            foreach (var item in new FrameworkElement[] { _sidebar, gutter })
            {
                _layout.Set(item, Grid.RowProperty, 2);
                _layout.Set(item, Grid.RowSpanProperty, 1);
            }
            var inset = new Thickness(0, SceneOverlay.Inset, SceneOverlay.Inset, SceneOverlay.Axis);
            _layout.Set(_sidebar, FrameworkElement.MarginProperty, inset);
            SceneOverlay.Round(_sidebar, _layout);

            var surface = new Border { Name = "AppearanceEditorHostSidebarSurface", CornerRadius = new CornerRadius(8) };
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
                border.Margin = inset;
            }
            _layout.Add(grid, surface, 0);
            _layout.Add(grid, card, grid.Children.Count);
            Panel.SetZIndex(card, 1);
            new SplitterEdge(grid, card, left: true, _layout, followCard: true).Splitter = gutter;
            var hidden = new LayoutEdits();
            _layout.OnRestore(hidden.Restore);
            overlay.Handles.Add(Settings.KitbashPanel.Sidebar, card, hide =>
            {
                hidden.Restore();
                if (hide)
                    foreach (var layer in new FrameworkElement[] { surface, card, _sidebar, gutter })
                        hidden.Set(layer, UIElement.VisibilityProperty, Visibility.Hidden);
            });
            _layout.Set(scroll, Grid.RowProperty, 0);
            _layout.Set(scroll, Grid.RowSpanProperty, _sidebar.RowDefinitions.Count);
            _layout.Set(scroll, FrameworkElement.MarginProperty, new Thickness(1));
            _layout.Set(scroll, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            _layout.Set(scroll, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            _layout.Set(scroll, Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch);
            if (scroll.Content is DockPanel { Children: [ContentControl presenter] })
                _layout.Set(presenter, Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch);
        }

        private void Super(Grid grid, SceneOverlay overlay)
        {
            if (_native is not DockPanel { Children: [Border toolbar, Expander effects, Expander problems, TabControl metadata] })
                throw new InvalidOperationException("The Super View inspector has changed.");
            KeyframeDisplay.SetIsInspector(_workflow, true);
            EditorCaption("Super view", Loc("SuperTitle"));
            var footer = new Grid { Name = "AppearanceSuperSave", Margin = new Thickness(8, 0, 8, 6) };
            Forms.Super(toolbar, effects, problems, metadata, footer);
            _layout.Set(toolbar, FrameworkElement.NameProperty, "AppearanceSceneTools");
            _layout.Move(_native, grid, toolbar, grid.Children.Count);
            _layout.Bind(toolbar, FrameworkElement.DataContextProperty, new Binding("DataContext") { Source = _native });
            _layout.Set(toolbar, Grid.RowProperty, 2);
            _layout.Set(toolbar, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            _layout.Set(toolbar, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
            var hidden = new LayoutEdits();
            _layout.OnRestore(hidden.Restore);
            overlay.Handles.Add(Settings.KitbashPanel.Tools, toolbar, hide =>
            {
                hidden.Restore();
                if (hide) hidden.Set(toolbar, UIElement.VisibilityProperty, Visibility.Hidden);
            });
            _layout.Set(effects, FrameworkElement.NameProperty, "AppearanceSuperViewEffects");
            AddScenePage();
            var page = new DockPanel();
            Grid.SetRow(page, 2);
            _layout.Add(_workflow, page, _workflow.Children.Count);
            DockPanel.SetDock(footer, Dock.Bottom);
            page.Children.Add(footer);
            var scroll = NewScroll("AppearanceSuperScroll");
            page.Children.Add(scroll);
            _layout.MoveToContent(_workflow, scroll, _native);
            _pages.Add(page);
            Tabs("Scene", "Metadata");

            // Keep normal list scrolling independent. Only scroll the whole page
            // when both lists plus the preview and diagnostics cannot fit.
            var body = _layout.Gate(_native, metadata);
            void Fit(object? sender, SizeChangedEventArgs? args)
            {
                var height = Math.Max(304, scroll.ActualHeight - scroll.Padding.Top - scroll.Padding.Bottom
                    - effects.ActualHeight - effects.Margin.Bottom
                    - (problems.IsVisible ? problems.ActualHeight + problems.Margin.Bottom : 0));
                body.Height = height;
            }
            foreach (var section in new FrameworkElement[] { scroll, effects, problems })
            {
                section.SizeChanged += Fit;
                _layout.OnRestore(() => section.SizeChanged -= Fit);
            }
            void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs args) => Fit(null, null);
            problems.IsVisibleChanged += VisibilityChanged;
            _layout.OnRestore(() => problems.IsVisibleChanged -= VisibilityChanged);
            Fit(null, null);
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
            KeyframeDisplay.SetIsInspector(_workflow, true);
            var status = new StackPanel();
            AddStrip(status, 0, "AppearanceKeyframeStatus");
            var statusRow = new DockPanel();
            statusRow.Margin = new Thickness(0, 0, KitbashPanelHandles.EndInset, 0);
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
            _layout.RegularHeadings(AnimationEditorForms.Nodes(frame));
            _layout.RegularHeadings(AnimationEditorForms.Nodes(bones));
            foreach (var message in new[] { dirty, noAnimation })
            {
                Move(message, status);
                _layout.Set(message, TextBlock.FontWeightProperty, FontWeights.Normal);
                _layout.Resource(message, TextBlock.ForegroundProperty, "Appearance.Warning");
            }
            _layout.Set(frame, Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
            _layout.Set(frame, FrameworkElement.NameProperty, "AppearanceKeyframeFrame");
            // Keep the mode switch and its native bindings together with the scene cards.
            AddScenePage(mode, mount);
            AddFormPage("AppearancePosePage", bones, frames, options);
            AddFormPage("AppearanceReusePage", copy, clipboard, interpolation);
            KeyframeFields(frame, bones, frames, copy, clipboard, interpolation);
            Footer(save);
            Forms.Fields(_workflow);
            Tabs("Scene", "Pose", "Reuse");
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
            Forms.Primary((Button)buttons.Children[0], weight: FontWeights.Normal);
            foreach (var button in buttons.Children.OfType<Button>())
            {
                _layout.Set(button, FrameworkElement.HeightProperty, 28d);
                _layout.Set(button, Control.FontWeightProperty, FontWeights.Normal);
            }
        }

        private void AddStrip(Panel content, int row, string name)
        {
            var border = new Border
            {
                Name = name, Child = content, Padding = new Thickness(8, 5, 8, 5),
                BorderThickness = editor.GetType().FullName is KeyframeView or SkeletonView or RetargetView ? new Thickness(0) :
                    row == 0 ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0),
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
            var tabs = new TabControl { Name = "AppearanceAnimationTabs", Template = theme.KitbashTemplate("InspectorTabs"),
                Margin = new Thickness(0, 0, KitbashPanelHandles.EndInset, 0), Focusable = false };
            foreach (var key in keys)
                tabs.Items.Add(new TabItem { Header = Loc(key), Tag = key, Style = theme.KitbashTabStyle, FontWeight = FontWeights.Normal });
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
    }
}
