using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Shared.Core.Common.BaseControl;
using Material.Icons.WPF;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.ToolCreation;
using Shared.Ui.Common.Timeline;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static readonly (string Editor, (string Case, int Page, bool Light)[] Views)[] BatchEditors =
    [
        ("SuperView_Editor", [("SuperView-MetaTab", 1, true), ("SuperView-SceneTab", 0, false), ("EditorHost-PlayerExpanded", 1, true)]),
        ("AnimationKeyFrame_Editor", [("Keyframe-PoseTab", 1, true), ("Keyframe-ReuseTab", 2, false), ("Keyframe-SceneTab", 0, false)]),
        ("VisualSkeletonEditor", [("Skeleton-Main", 1, true)]),
        ("MountTool_Editor", [("Rider-WorkTab", 1, true), ("Rider-SceneTab", 0, false)]),
        ("AnimationRetarget_Editor", [("Retarget-SettingsTab", 1, false), ("Retarget-BonesTab", 2, false), ("Retarget-SceneTab", 0, false)]),
    ];

    private void RunAnimationBatch(string theme, EditorInfo[] editors, string? filter, BindingTrace trace)
    {
        var manager = _services.GetRequiredService<IEditorManager>();
        if (theme == "dark")
        {
            CaptureWorkspaceTabs(theme, editors, manager, filter, trace, showcase: true);
            if (filter == null || "Kitbash-MaterialTab".Contains(filter, StringComparison.OrdinalIgnoreCase))
                RenderKitbash(theme, editors.Single(item => item.Id.Value == "Kitbash_Editor"), manager, "Kitbash-MaterialTab", trace);
        }
        foreach (var (id, views) in BatchEditors)
        {
            var info = editors.Single(item => item.Id.Value == id);
            EditorHostBase? model = null;
            NativeLayoutSnapshot? snapshot = null;
            try
            {
                foreach (var (name, page, light) in views)
                {
                    if (theme == "light" && !light && !(id == "AnimationRetarget_Editor" && filter == "Retarget") &&
                        !(id == "SuperView_Editor" && filter == "SuperView"))
                        continue;
                    Capture(theme, name, info.View.FullName!, _ =>
                    {
                        if (model == null)
                        {
                            if (theme == "dark")
                                SetEnabled(false);
                            model = (EditorHostBase)manager.Create(info.Id);
                            CaptureSurface.Pump();
                            if (id == "SuperView_Editor" && filter == "SuperView")
                            {
                                if (theme == "dark") SetEnabled(true);
                                CheckSuperScene(theme, VisibleView("EditorHostView"), model, "cn", empty: true);
                                if (theme == "dark") SetEnabled(false);
                            }
                            _fixtures.LoadBatch(info, model);
                            CaptureSurface.Pump();
                            if (id == "SuperView_Editor")
                                SelectNativeMetadata();
                            if (theme == "dark")
                            {
                                snapshot = new NativeLayoutSnapshot(_main);
                                SetEnabled(true);
                                CheckAnimationEditor(id);
                            }
                        }

                        var host = VisibleView("EditorHostView");
                        if (page >= 0)
                        {
                            var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
                            if (tabs.SelectedIndex != page)
                            {
                                var header = (TabItem)tabs.Items[page];
                                header.BringIntoView();
                                CaptureSurface.Pump();
                                OffscreenInput.MoveTo(header);
                                OffscreenInput.Click(header);
                                CaptureSurface.Pump();
                                if (tabs.SelectedIndex != page &&
                                    new TabItemAutomationPeer(header, new TabControlAutomationPeer(tabs))
                                        .GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider selector)
                                {
                                    // Use the native accessibility path when a hidden HWND loses raw pointer activation.
                                    selector.Select();
                                    CaptureSurface.Pump();
                                }
                                if (tabs.SelectedIndex != page)
                                    throw new InvalidOperationException($"Native tab input did not select {name}.");
                            }
                        }
                        if (name == "SuperView-MetaTab")
                            Named<Expander>(host, "AppearanceSuperViewEffects").SetCurrentValue(Expander.IsExpandedProperty, true);
                        if (name == "Skeleton-Main")
                            SelectRootBone(host);
                        if (filter == "Skeleton" && name == "Skeleton-Main")
                            CheckSkeletonFixture(theme, host, model);
                        if (filter != null && name == "Keyframe-PoseTab")
                            CheckKeyframe(theme, host);
                        if (filter != null && name == "Rider-WorkTab")
                            CheckRider(theme, host);
                        var player = Named<ToggleButton>(host, "AppearanceEditorHostAnimationBar");
                        var expand = name == "EditorHost-PlayerExpanded";
                        if (model.Player.IsEnabled.Value != expand)
                        {
                            player.SetCurrentValue(ToggleButton.IsCheckedProperty, expand);
                            CaptureSurface.Pump();
                            if (model.Player.IsEnabled.Value != expand)
                                throw new InvalidOperationException("The animation toggle lost its native TwoWay binding.");
                        }

                        if (expand)
                        {
                            var deck = Named<DockPanel>(host, "AppearanceAnimationTransport");
                            var next = CaptureSurface.Elements(deck).OfType<Button>().Single(button =>
                                button.Content is MaterialIcon { Kind: Material.Icons.MaterialIconKind.StepForward });
                            var transportOrigin = model.Player.SelectedAnimationCurrentFrame.Value;
                            next.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                            CaptureSurface.Pump();
                            if (model.Player.SelectedAnimationCurrentFrame.Value == transportOrigin ||
                                !CaptureSurface.Elements(host).OfType<TimelineControl>().Any(item => item.IsVisible) ||
                                Named<Border>(host, "AppearanceAnimationSlots").ActualHeight <= 10)
                                throw new InvalidOperationException("The original animation click binding, timeline or slots are missing.");
                            model.Player.SetAnimationTime(0.4);
                        }
                        return _main;
                    }, filter, trace, expectedView: info.View);
                }
                if (model != null && snapshot != null)
                {
                    var page = CaptureSurface.Elements(VisibleView("EditorHostView")).OfType<TabControl>()
                        .SingleOrDefault(item => item.Name == "AppearanceAnimationTabs")?.SelectedIndex;
                    model.Player.IsEnabled.Value = false;
                    SetEnabled(false);
                    CheckBoneRendererScope(VisibleView("EditorHostView"), false);
                    if (id == "AnimationRetarget_Editor") CheckRetargetRestored(VisibleView("EditorHostView"));
                    _nativeChecks.Add(new NativeLayoutResult(theme, id, snapshot.Check(_main)));
                    SetEnabled(true);
                    if (page is int expected && Named<TabControl>(VisibleView("EditorHostView"), "AppearanceAnimationTabs").SelectedIndex != expected)
                        _runtimeChecks.Add(new NativeLayoutResult(theme, id, ["The workflow tab was not remembered for the same editor."]));
                    if (id == "VisualSkeletonEditor" && filter == "Skeleton")
                        CheckSkeletonDrawing(VisibleView("EditorHostView"), model);
                    if (theme == "dark" && filter == null && id != "VisualSkeletonEditor")
                    {
                        if (id == "AnimationKeyFrame_Editor")
                        {
                            model.GetType().GetMethod("EnterSelectMode")!.Invoke(model, null);
                            CaptureSurface.Pump();
                        }
                        CheckSharedSkeleton(VisibleView("EditorHostView"), id);
                    }
                }
                if (model != null && id == "SuperView_Editor" && filter == "SuperView")
                    CheckSuperView(theme, VisibleView("EditorHostView"), model);
                if (model != null && id == "AnimationRetarget_Editor" && filter == "Retarget")
                    CheckRetarget(theme, VisibleView("EditorHostView"), model);
            }
            finally
            {
                if (model != null)
                {
                    if (model is ISaveableEditor saveable)
                        saveable.HasUnsavedChanges = false;
                    manager.CloseTool(model);
                    CaptureSurface.Pump();
                }
            }
            if (theme == "dark" && ((id == "MountTool_Editor" && filter == "Rider") ||
                                    (id == "VisualSkeletonEditor" && filter == "Skeleton") ||
                                    (id == "SuperView_Editor" && filter == "SuperView") ||
                                    (id == "AnimationRetarget_Editor" && filter == "Retarget")))
            {
                // AE resolves XAML labels on creation. Reopen the isolated editor in each language.
                foreach (var language in new[] { "en", "fr" })
                {
                    _language.LoadLanguage(language);
                    var localized = (EditorHostBase)manager.Create(info.Id);
                    try
                    {
                        CaptureSurface.Pump();
                        var localizedHost = VisibleView("EditorHostView");
                        if (id == "SuperView_Editor")
                        {
                            _fixtures.LoadBatch(info, localized);
                            CaptureSurface.Pump();
                            SelectNativeMetadata();
                            CheckSuperView(theme, localizedHost, localized, language);
                        }
                        else if (id == "AnimationRetarget_Editor")
                        {
                            _fixtures.LoadBatch(info, localized);
                            CaptureSurface.Pump();
                            CheckRetarget(theme, localizedHost, localized, language);
                        }
                        else if (id == "VisualSkeletonEditor")
                        {
                            _fixtures.LoadBatch(info, localized);
                            CaptureSurface.Pump();
                            SelectRootBone(localizedHost);
                            CheckSkeletonFixture(theme, localizedHost, localized, language);
                        }
                        else
                            CheckRider(theme, localizedHost, language);
                    }
                    finally
                    {
                        manager.CloseTool(localized);
                        _language.LoadLanguage("cn");
                        CaptureSurface.Pump();
                    }
                }
            }
        }
    }

    private void SelectNativeMetadata()
    {
        var entries = CaptureSurface.Elements(VisibleView("EditorHostView")).OfType<ListView>().Single(list =>
            list.IsVisible && BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "Tags");
        if (entries.Items.Count < 2)
            throw new InvalidOperationException("Super View did not decode the fixture's native META tags.");
        entries.SetCurrentValue(Selector.SelectedIndexProperty, 0);
        CaptureSurface.Pump();
    }

    private static void SelectRootBone(UserControl host)
    {
        var tree = CaptureSurface.Elements(host).OfType<TreeView>().Single(item => item.IsVisible);
        if (tree.ItemContainerGenerator.ContainerFromIndex(0) is not TreeViewItem root)
            throw new InvalidOperationException("The loaded skeleton did not realize its root bone.");
        root.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
        CaptureSurface.Pump();
        if (!ReferenceEquals(tree.SelectedItem, root.DataContext))
            throw new InvalidOperationException("The native skeleton tree did not select the root.");
    }

    private void CheckAnimationEditor(string id)
    {
        var host = VisibleView("EditorHostView");
        CheckBoneRendererScope(host, true);
        var grid = (Grid)host.Content;
        var splitter = grid.Children.OfType<GridSplitter>().Single(item => Grid.GetColumn(item) == 1);
        var frame = Named<Border>(_main, "AppearanceWorkspaceSurfaceBounds");
        var sidebar = Named<Border>(host, "AppearanceEditorHostSidebarCard");
        var issues = new List<string>();
        if (Math.Abs(splitter.ActualWidth - 7) > 0.5 || frame.BorderThickness != default ||
            Math.Abs(BoundsInMain(frame).Right - BoundsInMain(sidebar).Right - 10) > 1 ||
            Math.Abs(BoundsInMain(sidebar).Left - BoundsInMain(splitter).Right) > 1 ||
            sidebar.CornerRadius != new CornerRadius(8) || splitter.Template.FindName("DividerLine", splitter) != null ||
            grid.Children.OfType<Menu>().Single().ActualHeight != 24 ||
            BindingOperations.GetBinding(grid.ColumnDefinitions[2], ColumnDefinition.WidthProperty)?.Mode != BindingMode.TwoWay ||
            host.InputBindings.Count < 3)
            issues.Add("EditorHostView shell geometry, resize binding or shortcuts changed.");

        var nativeNodes = CaptureSurface.Elements(host).ToArray();
        var expectedTabs = id switch
        {
            "VisualSkeletonEditor" => 3,
            "AnimationKeyFrame_Editor" or "AnimationRetarget_Editor" or "MountTool_Editor" => 3,
            _ => 2,
        };
        var workflows = nativeNodes.OfType<TabControl>().SingleOrDefault(item => item.Name == "AppearanceAnimationTabs");
        if ((workflows?.Items.Count ?? 0) != expectedTabs || workflows is { SelectedIndex: not 1 })
            issues.Add("The editor workflow does not open on its working tab.");
        if (workflows != null && !SingleRow(workflows))
            issues.Add("The workflow tabs wrap or overlap.");
        var footer = nativeNodes.SingleOrDefault(item => item.Name == "AppearanceAnimationFooter");
        if (id is ("VisualSkeletonEditor" or "AnimationKeyFrame_Editor" or "AnimationRetarget_Editor") && footer is not { IsVisible: true })
            issues.Add("The action footer is not visible.");
        if (id == "VisualSkeletonEditor" &&
            (Named<Expander>(host, "AppearanceSelectedBone").IsExpanded != true ||
             nativeNodes.Any(node => node.Name == "AppearanceSkeletonSettings" && node.IsVisible) ||
             nativeNodes.OfType<ListView>().Any(list => list.IsVisible &&
                 BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "SceneObjects")))
            issues.Add("Skeleton default expansion or empty scene state is wrong.");
        if (id == "AnimationKeyFrame_Editor" && !Named<Border>(host, "AppearanceKeyframeStatus").IsVisible)
            issues.Add("The current frame strip is not persistent.");
        if (id == "MountTool_Editor")
        {
            var modes = nativeNodes.OfType<TabControl>().Single(item => item != workflows && item.Items.Count == 3);
            var nativeMode = modes.GetBindingExpression(Selector.SelectedIndexProperty);
            if (nativeMode?.ParentBinding.Mode != BindingMode.TwoWay || !SingleRow(modes))
                issues.Add("The native rider modes lost their TwoWay selection or single-row tabs.");
            foreach (var (index, view) in new[] { (1, "AttachedMountChangeView"), (2, "AttachedRiderConversionView") })
            {
                modes.SetCurrentValue(Selector.SelectedIndexProperty, index);
                CaptureSurface.Pump();
                if (!CaptureSurface.Elements(modes).OfType<UserControl>().Any(item =>
                        item.IsVisible && item.GetType().Name == view) ||
                    !ReferenceEquals(nativeMode, modes.GetBindingExpression(Selector.SelectedIndexProperty)))
                    issues.Add($"The native rider mode {view} did not open through its existing selection.");
            }
            modes.SetCurrentValue(Selector.SelectedIndexProperty, 0);
            CaptureSurface.Pump();
        }

        _runtimeChecks.Add(new NativeLayoutResult("dark", $"Animation workflow {id}", issues.ToArray()));

        bool SingleRow(TabControl tabs)
        {
            var headers = tabs.Items.OfType<TabItem>().Select(BoundsInMain).ToArray();
            return headers.All(header => Math.Abs(header.Top - headers[0].Top) < 1) &&
                headers.Zip(headers.Skip(1)).All(pair => pair.First.Right <= pair.Second.Left + 1);
        }
    }

    private void CaptureBatchCloseups(string theme, string name)
    {
        if (name == "SuperView-MetaTab")
            CaptureMetadataAttributes(theme);
        if (name == "Skeleton-Main")
            CaptureSkeletonPolish(theme);
        if (name == "Rider-WorkTab")
            CaptureRiderReset(theme);
        if (theme != "dark")
            return;
        switch (name)
        {
            case "SuperView-MetaTab":
                var host = VisibleView("EditorHostView");
                var sidebar = Named<Border>(host, "AppearanceEditorHostSidebarCard");
                var grid = (Grid)host.Content;
                var splitter = grid.Children.OfType<GridSplitter>().Single(item => Grid.GetColumn(item) == 1);
                OffscreenInput.MoveTo(splitter);
                _main.UpdateLayout();
                var edges = CaptureSurface.Elements(_main).Where(item => item.IsVisible &&
                    item.Name is "AppearanceSplitterLeftEdge" or "AppearanceSplitterRightEdge").ToArray();
                var hover = edges.SelectMany(SplitterFills).ToArray();
                var issues = new List<string>();
                if (!splitter.IsMouseOver || hover.Length != 1 ||
                    hover.Any(stroke => stroke.Geometry.Bounds.Width is < 6 or > 9 ||
                        !UsesSplitterColor(stroke, _main.FindResource("Appearance.SplitterEdgeHover"))))
                    issues.Add($"The floating sidebar rendered {hover.Length} hover fills instead of one.");
                var bounds = BoundsInMain(sidebar);
                Save("EditorHostSplitterHover", new Rect(bounds.X - 58, bounds.Y - 3, 175, bounds.Height + 6));
                var draggingKey = (DependencyPropertyKey)typeof(Thumb)
                    .GetField("IsDraggingPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
                splitter.SetValue(draggingKey, true);
                _main.UpdateLayout();
                if (edges.SelectMany(SplitterFills).Count(stroke => UsesSplitterColor(stroke, _main.FindResource("Appearance.Focus"))) != 1)
                    issues.Add("The floating sidebar edge must use the drag brush.");
                splitter.SetValue(draggingKey, false);
                OffscreenInput.MoveTo((TabControl)_main.FindName("EditorsTabControl"));
                _main.UpdateLayout();
                _runtimeChecks.Add(new NativeLayoutResult(theme, "Animation rounded gutter hover and drag", issues.ToArray()));
                Save("SuperViewMeta", new Rect(bounds.X, bounds.Y, bounds.Width, Math.Min(340, bounds.Height)));
                break;

            case "Keyframe-PoseTab":
                var sidebarBounds = BoundsInMain(Named<Border>(_main, "AppearanceEditorHostSidebarCard"));
                Save("KeyframePose", new Rect(sidebarBounds.X, sidebarBounds.Y, sidebarBounds.Width, Math.Min(515, sidebarBounds.Height)));
                break;
            case "Skeleton-Main":
                var selected = BoundsInMain(Named<Expander>(_main, "AppearanceSelectedBone"));
                selected.Inflate(5, 3);
                Save("SkeletonSelectedBone", selected);
                break;
            case "EditorHost-PlayerExpanded":
                var player = BoundsInMain(Named<Grid>(_main, "AppearanceEditorHostPlayer"));
                player.Inflate(5, 29);
                Save("EditorHostPlayer", player);
                break;
        }
    }

    private void CaptureMetadataAttributes(string theme)
    {
        var host = VisibleView("EditorHostView");
        var entries = Named<ListView>(host, "AppearanceMetadataEntries");
        var attributes = Named<ListView>(host, "AppearanceMetadataAttributes");
        var effects = Named<Expander>(host, "AppearanceSuperViewEffects");
        var entry = entries.ItemContainerGenerator.ContainerFromItem(entries.SelectedItem) as ListViewItem;
        var issues = new List<string>();
        if (entry?.Template.FindName("AppearanceMetadataSelection", entry) is not Border
                { BorderThickness: var stroke, CornerRadius.TopLeft: 4 } selection || stroke != default ||
            !Equals(selection.Background, host.FindResource("Appearance.Selected")) ||
            !Equals(entry.Foreground, host.FindResource("Appearance.Text")) ||
            entry.Template.FindName("AppearanceMetadataSelectionPill", entry) != null || selection.Margin.Top < 1 ||
            selection.Margin.Bottom < 1 ||
            BindingOperations.GetBinding(entry, ListViewItem.IsSelectedProperty)?.Mode != BindingMode.TwoWay ||
            entry.DataContext?.GetType().GetProperty("DisplayName")?.GetValue(entry.DataContext)?.ToString()?.StartsWith("EFFECT_12") != true)
            issues.Add("The native EFFECT_12 selection lost its binding, spacing or borderless selection.");

        var visibleList = LayoutAudit.VisibleBounds(entries, _main);
        if (visibleList.Height < 75 || entry == null || LayoutAudit.VisibleBounds(entry, _main).Height < 24)
            issues.Add($"Metadata selection is clipped with preview expanded ({visibleList.Height:0} high).");
        var outer = Named<Border>(host, "AppearanceEditorHostSidebarCard");
        var nativeScroll = CaptureSurface.Elements(attributes).OfType<ScrollViewer>().First();
        var invalidField = CaptureSurface.Elements(attributes).OfType<TextBox>().FirstOrDefault(item =>
            !item.IsReadOnly && BindingOperations.GetBinding(item, TextBox.TextProperty)?.Path.Path == "ValueAsString" &&
            item.DataContext?.GetType().GetProperty("FieldName")?.GetValue(item.DataContext)?.ToString() == "Start Time");
        if (invalidField == null)
            issues.Add("The native scalar field needed for the validation check is absent.");
        else
        {
            var original = invalidField.Text;
            invalidField.SetCurrentValue(TextBox.TextProperty, "invalid");
            CaptureSurface.Pump();
            if (invalidField.Parent is not Border { BorderBrush: { } brush, BorderThickness: var border,
                    Parent: DockPanel { Children: [ContentControl { IsVisible: true } warning, _, _] } } ||
                border != new Thickness(1) || !Equals(brush, host.FindResource("Appearance.Danger")) ||
                !Equals(warning.Foreground, brush))
                issues.Add("The invalid native scalar did not reveal one danger frame and visible exclamation.");
            invalidField.SetCurrentValue(TextBox.TextProperty, original);
            CaptureSurface.Pump();
        }

        effects.SetCurrentValue(Expander.IsExpandedProperty, false);
        CaptureSurface.Pump();
        nativeScroll.ScrollToBottom();
        CaptureSurface.Pump();
        if (CaptureSurface.Elements(attributes).OfType<UserControl>().Count(item => item.IsVisible &&
            item.GetType().Name == "Vector3View" && !LayoutAudit.VisibleBounds(item, _main).IsEmpty) < 2)
            issues.Add("The populated position and orientation groups did not both fit the closeup.");
        issues.AddRange(LayoutAudit.MetadataFields(_main, CaptureSurface.Elements(attributes).ToArray()));
        var sidebar = BoundsInMain(outer);
        Save("SuperViewMetaAttributes", new Rect(sidebar.X, sidebar.Y, sidebar.Width, sidebar.Height), theme);
        nativeScroll.ScrollToTop();
        effects.SetCurrentValue(Expander.IsExpandedProperty, true);
        CaptureSurface.Pump();
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Native META entry selection, attributes and validation", issues.ToArray()));
    }

    private void CaptureSkeletonPolish(string theme)
    {
        var host = VisibleView("EditorHostView");
        var scroll = Named<ScrollViewer>(host, "AppearanceSkeletonBody");
        var card = Named<Border>(host, "AppearanceSkeletonTree");
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        var selected = Named<Expander>(host, "AppearanceSelectedBone");
        var root = CaptureSurface.Elements(card).OfType<TreeViewItem>().FirstOrDefault(item => item.IsSelected);
        var checks = new List<string>();
        if (root?.Template.FindName("AppearanceSkeletonBoneSelection", root) is not Border
                { CornerRadius.TopLeft: 4, BorderThickness: var edge } selection ||
            edge != default || !Equals(selection.Background, host.FindResource("Appearance.Selected")))
            checks.Add("The selected native root bone is missing the themed selection.");

        var bounds = BoundsInMain(Named<Border>(host, "AppearanceEditorHostSidebarCard"));
        var collapsed = scroll.ComputedVerticalScrollBarVisibility;
        var widths = new[] { card.ActualWidth, selected.ActualWidth };
        if (root == null || card.ActualHeight < 260 || SelectionWidth(root) < card.ActualWidth - 48)
            checks.Add("Skeleton tree is too small or the selected row does not fill the tree.");
        if (theme == "dark")
            Save("SkeletonSelectedBoneTree", BoundsInMain(card));

        scroll.MaxHeight = 240;
        CaptureSurface.Pump();
        var delta = Math.Max(Math.Abs(widths[0] - card.ActualWidth), Math.Abs(widths[1] - selected.ActualWidth));
        _skeletonWidthDeltas.Add(theme, delta);
        checks.AddRange(LayoutAudit.SkeletonScrollWidth(collapsed, scroll.ComputedVerticalScrollBarVisibility, delta));
        scroll.ClearValue(FrameworkElement.MaxHeightProperty);
        CaptureSurface.Pump();
        foreach (var page in new[] { 0, 2, 1 })
        {
            tabs.SelectedIndex = page;
            CaptureSurface.Pump();
            if (page == 0 && Named<Border>(host, "AppearanceSkeletonAssets").ActualWidth != widths[0])
                checks.Add("Scene and editing cards have different widths.");
            if (page == 2 && CaptureSurface.Elements(Named<ScrollViewer>(host, "AppearanceSkeletonSettings"))
                    .OfType<CheckBox>().Count(c => c.IsVisible) != 3)
                checks.Add("Skeleton settings lost a native option.");
            if (theme == "dark" && page != 1)
                Save(page == 0 ? "SkeletonScene" : "SkeletonSettings", bounds);
        }

        static double SelectionWidth(TreeViewItem root) =>
            (root.Template.FindName("AppearanceSkeletonBoneSelection", root) as Border)?.ActualWidth ?? 0;

        _runtimeChecks.Add(new NativeLayoutResult(theme, "Skeleton settings fixed-width and themed bone selection", checks.ToArray()));
    }

    private void CaptureRiderReset(string theme)
    {
        var host = VisibleView("EditorHostView");
        var workflow = Named<TabControl>(host, "AppearanceAnimationTabs");
        workflow.SelectedIndex = 2;
        CaptureSurface.Pump();
        var reset = Named<Button>(host, "AppearanceRiderReset");
        var preview = VisibleView("VisualisationHelperSubView");
        var outputView = VisibleView("OutputSettingsView");
        var copy = CaptureSurface.Elements(preview).OfType<Button>().Single(button => button.IsVisible);
        var valid = reset.ActualHeight == 28 && copy.ActualHeight == 28 && reset.Padding == copy.Padding &&
            reset.FontSize == copy.FontSize && Equals(reset.FontFamily, copy.FontFamily) && ReferenceEquals(reset.Template, copy.Template) &&
            !CaptureSurface.Elements(reset).OfType<AccessText>().Any();
        var bounds = BoundsInMain(outputView);
        bounds.Union(BoundsInMain(reset));
        bounds.Inflate(5, 5);
        Save("RiderResetButton", bounds, theme);
        workflow.SelectedIndex = 1;
        CaptureSurface.Pump();
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Rider reset and preview action metrics",
            valid ? [] : [$"Reset {reset.ActualHeight:F1} DIP and preview {copy.ActualHeight:F1} DIP do not match."]));
    }

    private void Save(string name, Rect bounds, string theme = "dark", int magnification = 1)
    {
        var suffix = theme == "light" ? "Light" : "Dark";
        var relative = Path.Combine("closeups", $"Closeup-{name}-{suffix}.png");
        Directory.CreateDirectory(Path.Combine(output, "closeups"));
        CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), bounds, Path.Combine(output, relative),
            magnification: magnification);
        _closeups.Add(relative);
    }

    private static T Named<T>(DependencyObject root, string name) where T : FrameworkElement =>
        CaptureSurface.Elements(root).OfType<T>().Single(item => item.Name == name && item.IsVisible);
}
