using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using Material.Icons.WPF;
using Shared.Ui.BaseDialogs;
using Shared.Ui.BaseDialogs.PackFileTree;
using Shared.Ui.Common.Behaviors;
using Editors.KitbasherEditor.Core.MenuSystem;

namespace Test.Appearance.Renderer;

internal static class LayoutAudit
{
    private const double Epsilon = 1;

    public static IEnumerable<string> Scan(Window window, FrameworkElement[] nodes)
    {
        var bounds = new Rect(0, 0, window.ActualWidth, window.ActualHeight);
        foreach (var element in nodes.Where(element => element.IsVisible))
        {
            var size = element.RenderSize;
            if (!double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width < 0 || size.Height < 0)
                yield return $"InvalidSize {Describe(element)} {size}";

            if (element is not ButtonBase { Content: string text } button || string.IsNullOrWhiteSpace(text))
                continue;

            var position = BoundsIn(button, window);
            if (position.IsEmpty || !position.IntersectsWith(bounds))
                continue;
            var viewport = ScrollViewport(button, window, bounds);
            if (!position.IntersectsWith(viewport))
                continue;
            var children = CaptureSurface.Elements(button).ToArray();
            var presenter = children.OfType<ContentPresenter>().FirstOrDefault();
            if (presenter?.Content is MaterialIcon)
                continue;
            var textBlock = children.OfType<TextBlock>().FirstOrDefault();
            var available = presenter?.ActualWidth ?? button.ActualWidth - button.Padding.Left - button.Padding.Right;
            // Use the realized text's typography. Host templates may insert a styled TextBlock or AccessText.
            var formatted = new FormattedText(textBlock?.Text ?? text, CultureInfo.GetCultureInfo("zh-CN"), button.FlowDirection,
                new Typeface(textBlock?.FontFamily ?? button.FontFamily, textBlock?.FontStyle ?? button.FontStyle,
                    textBlock?.FontWeight ?? button.FontWeight, textBlock?.FontStretch ?? button.FontStretch),
                textBlock?.FontSize ?? button.FontSize, Brushes.White, null, TextOptions.GetTextFormattingMode(textBlock ?? (DependencyObject)button),
                VisualTreeHelper.GetDpi(button).PixelsPerDip);
            if (textBlock is { TextWrapping: not TextWrapping.NoWrap } && available > 0)
            {
                formatted.MaxTextWidth = available;
                if (formatted.Height > textBlock.ActualHeight + 1.5)
                    yield return $"ButtonWrappedTextClipped {Describe(button)} '{text}' {formatted.Height:F1}>{textBlock.ActualHeight:F1}";
            }
            else if (formatted.Width > available + 1.5 && textBlock is not { TextTrimming: not TextTrimming.None, ToolTip: not null })
                yield return $"ButtonTextClipped {Describe(button)} '{text}' {formatted.Width:F1}>{available:F1}";
            if (position.Bottom > bounds.Bottom + Epsilon && viewport.Equals(bounds))
                yield return $"ButtonOutsideWindow {Describe(button)} '{text}' bottom={position.Bottom:F1}";
            if (BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path == "ImportWavFilesCommand" &&
                Ancestor<UserControl>(button) is { } explorer && position.Right > BoundsIn(explorer, window).Right + Epsilon)
                yield return $"AudioImportOutsidePanel '{text}'";
        }

        foreach (var keyframe in nodes.OfType<UserControl>().Where(control => control.IsVisible &&
                     control.GetType().FullName == "AnimationEditor.AnimationKeyframeEditor.EditorView"))
        foreach (var action in CaptureSurface.Elements(keyframe).OfType<Button>().Where(action =>
                     action.IsVisible && action.Content is "重新选择上次的骨骼" or "移动" or "旋转"))
        {
            var position = BoundsIn(action, window);
            var viewport = ScrollViewport(action, window, bounds);
            if (position.Bottom > viewport.Bottom + Epsilon)
                yield return $"KeyframeActionClipped '{action.Content}' bottom={position.Bottom:F1}>{viewport.Bottom:F1}";
        }

        foreach (var skeleton in nodes.OfType<UserControl>().Where(control => control.IsVisible &&
                     control.GetType().FullName == "Editor.VisualSkeletonEditor.SkeletonEditor.EditorView"))
        foreach (var field in CaptureSurface.Elements(skeleton).OfType<Label>().Where(field => field.IsVisible && field.Content is string text &&
                     (text.Contains("长度缩放", StringComparison.Ordinal) || text.Contains("长度比例", StringComparison.Ordinal))))
        {
            var position = BoundsIn(field, window);
            var viewport = ScrollViewport(field, window, bounds);
            if (position.Bottom > viewport.Bottom + Epsilon)
                yield return $"SkeletonDetailsClipped '{field.Content}' bottom={position.Bottom:F1}>{viewport.Bottom:F1}";
        }

        foreach (var panel in nodes.OfType<Panel>().Where(panel => panel.IsVisible))
        {
            var buttons = panel.Children.OfType<ButtonBase>()
                .Where(button => button.IsVisible && button.Content is string && button.ActualWidth > 0 && button.ActualHeight > 0)
                .ToArray();
            for (var left = 0; left < buttons.Length; left++)
            for (var right = left + 1; right < buttons.Length; right++)
            {
                var a = buttons[left].TransformToAncestor(panel).TransformBounds(new Rect(buttons[left].RenderSize));
                var b = buttons[right].TransformToAncestor(panel).TransformBounds(new Rect(buttons[right].RenderSize));
                a.Intersect(b);
                if (!a.IsEmpty && a.Width > Epsilon && a.Height > Epsilon)
                    yield return $"SiblingButtonsOverlap {buttons[left].Content} / {buttons[right].Content} {a.Width:F1}×{a.Height:F1}";
            }
        }

        // In Kitbash and the animation host, the rounded frame is a sibling of the actual content.
        foreach (var sidebar in nodes.Where(card => card.IsVisible &&
                     (card.GetType().Name is "SceneExplorerView" or "SceneItemEditorView" ||
                     card.Name is "AppearanceAnimationWorkflow" or "AppearanceVisualTreeCard" or
                     "AppearanceAudioEditorWorkspace" or "AppearanceVfxInspector" or "AppearanceVisualSidebar" or
                     "AppearanceTwuiComponent" or "AppearanceCampaignSections" or "AppearanceAudioDetails" or
                     "AppearanceMusicEvents" or "AppearanceMusicDatCode" or "AppearanceMetadataAttributeCard")))
        {
            var fields = CaptureSurface.Elements(sidebar).Where(node => node.IsVisible).ToArray();
            foreach (var tab in fields.OfType<TabItem>())
                if (tab.FontWeight != FontWeights.Normal)
                    yield return $"InspectorTabWeight '{tab.Header}' selected={tab.IsSelected}";
            foreach (var text in fields.OfType<TextBlock>().Where(t => t.FontWeight != FontWeights.Normal))
            {
                // Primary buttons, warning messages and numeric mesh statistics are not headings.
                if (Ancestor<Button>(text) != null || Equals(text.Foreground, text.TryFindResource("Appearance.Warning")) ||
                    sidebar.GetType().Name == "SceneItemEditorView" &&
                    BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Source is TextBlock metric &&
                    BindingOperations.GetBinding(metric, TextBlock.TextProperty)?.Path.Path is "Mesh.VertexCount" or "Mesh.IndexCount")
                    continue;
                yield return $"InspectorHeadingWeight {sidebar.Name} '{text.Text}' {text.FontWeight}";
            }
        }

        foreach (var finding in InspectChrome(window, nodes))
            yield return finding;
        foreach (var finding in AnimationControls(window, nodes))
            yield return finding;
        foreach (var finding in MetadataFields(window, nodes))
            yield return finding;
        foreach (var finding in InspectorFields(window, nodes, bounds))
            yield return finding;
        foreach (var finding in Kitbash(window, nodes))
            yield return finding;

        foreach (var pack in nodes.OfType<UserControl>().Where(control =>
                     control.IsVisible && control.GetType().FullName == "Editors.AnimationFragmentEditor.AnimationPack.AnimationPackView"))
        foreach (var finding in AnimationPack(pack))
            yield return finding;
    }

    private static IEnumerable<string> InspectChrome(Window window, FrameworkElement[] nodes)
    {
        var isMain = window.GetType().FullName == "AssetEditor.Views.MainWindow";
        if (!isMain && window.Content is FrameworkElement client &&
            new[] { client.Margin.Left, client.Margin.Top, client.Margin.Right, client.Margin.Bottom }.Any(edge => edge < 7.9))
            yield return $"ClientTouchesWindowEdge {window.GetType().Name} {client.Margin}";

        foreach (var caption in nodes.OfType<FrameworkElement>().Where(node => node.IsVisible && node.Name == "titlebar"))
        {
            if (Math.Abs(caption.ActualHeight - 32) > Epsilon)
                yield return $"CaptionHeight {window.GetType().Name} {caption.ActualHeight}";
            var expected = isMain ? Brushes.Transparent : window.TryFindResource("TitleBar.Static.Background") as SolidColorBrush;
            if (isMain && (window.FindName("rootGrid") is not Grid canvas ||
                !Equals(canvas.Background, window.TryFindResource("Appearance.Surface.Canvas"))))
                yield return "MainCaptionCanvasMismatch";
            var actual = caption switch { Border border => border.Background, Panel panel => panel.Background, _ => null };
            if (actual is not SolidColorBrush title || expected == null || title.Color != expected.Color)
                yield return $"CaptionBackgroundMismatch {window.GetType().Name} {actual}/{expected}";
            foreach (var button in CaptureSurface.Elements(caption).OfType<Button>().Where(button => button.IsVisible &&
                         button.Parent == caption && !button.IsMouseOver))
            {
                if (button.Template?.FindName("CaptionFace", button) is not Border face ||
                    face.Background is not SolidColorBrush fill || fill.Color.A != 0 &&
                    (actual is not SolidColorBrush background || fill.Color != background.Color))
                    yield return $"CaptionButtonPatch {window.GetType().Name} {button.Name}";
            }
        }

        foreach (var splitter in nodes.OfType<GridSplitter>().Where(splitter => splitter.IsVisible && splitter.ActualWidth > 0 && splitter.ActualHeight > 0))
        {
            var rows = splitter.ResizeDirection == GridResizeDirection.Rows;
            var hit = rows ? splitter.ActualHeight : splitter.ActualWidth;
            if (splitter.Name is "AppearanceVisualGutter" or "AppearanceDocumentGutter" ||
                !rows && Grid.GetColumn(splitter) == 1 && VisualTreeHelper.GetParent(splitter) is Grid splitGrid &&
                (IsFloatingEditor(splitGrid.Parent) ||
                 splitGrid.Children.OfType<TabControl>().Any(tabs => tabs.Name == "EditorsTabControl")))
            {
                if (Math.Abs(hit - 7) > 0.5 || splitter.Template?.FindName("DividerLine", splitter) != null ||
                    VisualTreeHelper.GetChild(splitter, 0) is not Border { Background: SolidColorBrush { Color.A: 0 } })
                    yield return $"WorkspaceGutter {Describe(splitter)}";
                if (splitter.Name == "AppearanceDocumentGutter" && VisualTreeHelper.GetParent(splitter) is Grid tracks &&
                    Math.Abs((rows ? tracks.RowDefinitions[Grid.GetRow(splitter)].ActualHeight :
                        tracks.ColumnDefinitions[Grid.GetColumn(splitter)].ActualWidth) - 7) > 0.5)
                    yield return $"DocumentGutterTrack {Describe(splitter)}";
                continue;
            }
            if (splitter.Template?.FindName("DividerLine", splitter) is not Border line ||
                Math.Abs((rows ? line.ActualHeight : line.ActualWidth) - 1) > 0.4 || hit < 5 ||
                CaptureSurface.Elements(splitter).OfType<Button>().Any(button => button.Content is "⁞" or "⋯"))
                yield return $"SplitterWidthOrGrip {Describe(splitter)} {hit:F1}";
            else if (!splitter.IsMouseOver && !splitter.IsDragging &&
                     !Equals(line.Background, splitter.TryFindResource("Appearance.Divider")))
                yield return $"SplitterColor {Describe(splitter)}";
        }

        foreach (var toggle in nodes.OfType<ToggleButton>().Where(control => control.IsVisible && control.IsChecked == true &&
                     control.Name is not ("AppearanceKitbashAnimationBar" or "AppearanceEditorHostAnimationBar") &&
                     (control is not (CheckBox or RadioButton) || control.Content is Image)))
            if (toggle.Template?.FindName("Chrome", toggle) is Border face && face.BorderThickness != default)
                yield return $"CheckedToggleOutline {Describe(toggle)} {face.BorderThickness}";

        if (isMain && window.FindName("EditorsTabControl") is TabControl tabs &&
            tabs.Template.FindName("Border", tabs) is Border workspace)
        {
            if (tabs.Margin != new Thickness(0, 0, 7, 7) || workspace.BorderThickness != new Thickness(0))
                yield return "WorkspaceOuterMargin";
            var shellCard = nodes.OfType<Border>().SingleOrDefault(node => node.Name == "AppearanceWorkspaceCard");
            if (shellCard == null || !shellCard.IsVisible || shellCard.BorderThickness != new Thickness(1) ||
                shellCard.CornerRadius != new CornerRadius(8) || shellCard.Clip != null || Grid.GetRowSpan(shellCard) != 2 ||
                !Equals(shellCard.BorderBrush, window.TryFindResource("Appearance.Border")) ||
                !Equals(shellCard.Background, window.TryFindResource("Appearance.Surface.Panel")) ||
                !BoundsIn(shellCard, window).Contains(BoundsIn(workspace, window)))
                yield return "WorkspaceCard";
            var rule = nodes.OfType<Border>().SingleOrDefault(node => node.Name == "AppearanceWorkspaceSurfaceBounds");
            if (rule == null || rule.BorderThickness != default || rule.BorderBrush != null || rule.IsHitTestVisible ||
                nodes.Any(node => node.Name is "AppearanceWorkspaceTabConnector" or "AppearanceWorkspaceAccentFrame"))
                yield return "UnexpectedWorkspaceOutline";
            var visualWorkspace = nodes.OfType<Border>().SingleOrDefault(node => node.IsVisible &&
                node.Name is "AppearanceVisualWorkspace" or "AppearanceDocumentWorkspace" or "AppearanceMetadataEntryCard" or "AppearanceAudioHierarchy");
            var expectedRight = BoundsIn(workspace, window).Right;
            if (nodes.OfType<UserControl>().FirstOrDefault(view => view.IsVisible && IsFloatingEditor(view))?.Content is Grid editor &&
                editor.Children.OfType<GridSplitter>().FirstOrDefault(splitter => Grid.GetColumn(splitter) == 1) is { } vertical)
            {
                var gutter = BoundsIn(vertical, window);
                var card = nodes.OfType<Border>().SingleOrDefault(node => node.IsVisible &&
                    node.Name is "AppearanceKitbashSidebarCard" or "AppearanceEditorHostSidebarCard");
                if (card == null || card.CornerRadius != new CornerRadius(8) || card.BorderThickness != new Thickness(1) ||
                    Math.Abs(BoundsIn(card, window).Left - gutter.Right) > Epsilon || gutter.Width is < 6 or > 8)
                    yield return "WorkspaceGutterOrSidebarCard";
            }
            if (visualWorkspace != null)
            {
                var surface = BoundsIn(visualWorkspace, window);
                var frame = rule != null ? BoundsIn(rule, window) : Rect.Empty;
                if (visualWorkspace.CornerRadius != new CornerRadius(8) || visualWorkspace.BorderThickness != default ||
                    Math.Abs(frame.Left - surface.Left) > Epsilon || Math.Abs(frame.Top - surface.Top) > Epsilon ||
                    Math.Abs(frame.Right - surface.Right) > Epsilon || Math.Abs(frame.Bottom - surface.Bottom) > Epsilon)
                    yield return "VisualEditorWorkspaceBounds";
            }
            else if (tabs.HasItems && rule != null &&
                (Math.Abs(rule.ActualHeight - workspace.ActualHeight) > Epsilon ||
                 Math.Abs(BoundsIn(rule, window).Right - expectedRight) * VisualTreeHelper.GetDpi(window).DpiScaleX > 1.01))
                yield return "WorkspaceSurfaceBounds";
            foreach (var tab in nodes.OfType<TabItem>().Where(tab => tab.IsVisible &&
                         ItemsControl.ItemsControlFromItemContainer(tab) == tabs))
            {
                if (tab.Template?.FindName("WorkspaceTabFace", tab) is not Border face ||
                    face.CornerRadius != new CornerRadius(8) || face.BorderThickness != default ||
                    !Equals(tab.Foreground, window.TryFindResource(tab.IsSelected ? "Appearance.Text" : "Appearance.Muted")) ||
                    (tab.IsSelected || tab.IsMouseOver
                        ? !Equals(face.Background, window.TryFindResource("Appearance.WorkspaceTabFill"))
                        : face.Background is not SolidColorBrush { Color.A: 0 }) ||
                    shellCard == null || !BoundsIn(shellCard, window).Contains(BoundsIn(face, window)) ||
                    BoundsIn(face, window).Bottom > BoundsIn(workspace, window).Top - 3)
                    yield return "WorkspaceTabInsideCard";
            }
        }
        if (!isMain)
            yield break;

        var browser = nodes.OfType<PackFileBrowserView>().FirstOrDefault(control => control.IsVisible);
        if (browser?.Content is Grid pane)
        {
            var tree = pane.Children.OfType<TreeView>().Single();
            var search = pane.Children.OfType<Grid>().Single(child => Grid.GetRow(child) == 1);
            if (browser.Background is not SolidColorBrush { Color.A: 0 } || browser.BorderThickness != default ||
                browser.Parent is Control { BorderThickness: var outline } && outline != default ||
                Math.Abs(BoundsIn(tree, window).Left - BoundsIn(search, window).Left) > Epsilon ||
                Math.Abs(BoundsIn(tree, window).Right - BoundsIn(search, window).Right) > Epsilon)
                yield return "PackBrowserColumnEdges";
        }
        if (nodes.OfType<Menu>().FirstOrDefault(m => m.Name == "MainMenuBar") is { } menu)
            foreach (var item in menu.Items.OfType<MenuItem>().Where(i => i.IsVisible))
                if (item.Template?.FindName("Chrome", item) is not Border face ||
                    face.CornerRadius != new CornerRadius(5) || face.Padding.Left != 11 || face.Padding.Right != 11)
                    yield return $"MainMenuFace {item.Header}";
        if (window.FindName("rootGrid") is Grid root && root.Children.OfType<StatusBar>().FirstOrDefault() is { } status)
        {
            if (Math.Abs(status.ActualHeight - 24) > Epsilon || status.Padding != new Thickness(10, 0, 10, 0) ||
                status.BorderThickness != default || status.Background is not SolidColorBrush { Color.A: 0 })
                yield return $"MainStatusBarMetrics {status.ActualHeight:F1} {status.Padding}";
            var bar = BoundsIn(status, window);
            foreach (var label in CaptureSurface.Elements(status).OfType<TextBlock>().Where(label => label.IsVisible))
            {
                var text = BoundsIn(label, window);
                if (text.Left < bar.Left + 10 - Epsilon || text.Right > bar.Right - 10 + Epsilon ||
                    Math.Abs(text.Top + text.Height / 2 - bar.Top - bar.Height / 2) > Epsilon)
                    yield return $"MainStatusBarLabelAlignment '{label.Text}'";
            }
        }
    }

    private static IEnumerable<string> AnimationControls(Window window, FrameworkElement[] nodes)
    {
        foreach (var button in nodes.OfType<Button>().Where(button => button.IsVisible && button.IsEnabled))
        {
            if (button.Template?.FindName("AppearancePrimaryActionFace", button) is not Border face)
                continue;
            if (face.BorderThickness != default || button.BorderThickness != default ||
                !Equals(face.Background, button.TryFindResource("Appearance.Focus")) ||
                !Equals(button.FocusVisualStyle, button.TryFindResource("AppearanceKeyboardFocusVisual")))
                yield return $"AnimationPrimaryButtonChrome {Describe(button)}";
            if (CaptureSurface.Elements(face).OfType<TextBlock>().FirstOrDefault() is not { } caption ||
                !Equals(caption.Foreground, button.TryFindResource("Appearance.CheckMark")))
                yield return $"AnimationPrimaryButtonInk {Describe(button)}";
        }

        foreach (var toggle in nodes.OfType<CheckBox>().Where(toggle => toggle.IsVisible && Grid.GetColumn(toggle) == 0))
        {
            if (Ancestor<UserControl>(toggle)?.GetType().FullName is not
                    ("Editor.VisualSkeletonEditor.SkeletonEditor.EditorView" or "Editors.Shared.Core.Common.ReferenceModel.SceneObjectView") ||
                BindingOperations.GetBinding(toggle, ToggleButton.IsCheckedProperty)?.Path.Path is not
                    ("ShowSkeleton" or "ShowRefMesh" or "Data.ShowMesh.Value" or "Data.ShowSkeleton.Value") ||
                toggle.Parent is not Grid grid)
                continue;
            var label = grid.Children.OfType<Label>().FirstOrDefault(item => Grid.GetColumn(item) == 1 &&
                Grid.GetRow(item) == Grid.GetRow(toggle));
            if (toggle.Template?.FindName("Indicator", toggle) is not Border indicator || label == null ||
                Math.Abs(BoundsIn(label, window).Left - BoundsIn(indicator, window).Right - 6) > Epsilon)
                yield return $"AnimationVisibilityLabelGap {Describe(toggle)}";
        }
    }

    internal static IEnumerable<string> MetadataFields(Window window, FrameworkElement[] nodes)
    {
        foreach (var row in nodes.OfType<DockPanel>().Where(panel => panel.Name == "AppearanceMetadataField" &&
                     panel.IsVisible && !VisibleBounds(panel, window).IsEmpty))
        {
            var frame = row.Children.Count == 3 ? row.Children[2] : null;
            if (frame is Grid { Name: "AppearanceMetadataSlot", Children: [Border inner] })
                frame = inner;
            if (row.Children is not [ContentControl warning, Label label, _] ||
                frame is not Border { Name: "AppearanceMetadataInputFrame", Child: FrameworkElement field } ||
                row.Margin.Bottom != 6 || label.Width != 108 || label.Margin.Right != 8 ||
                label.FontWeight != FontWeights.Normal ||
                !HasFieldNameBinding(label) ||
                BindingOperations.GetBinding(warning, UIElement.VisibilityProperty)?.Path.Path != "IsValid")
            {
                yield return "Metadata field alignment, original label binding or divider removal failed.";
                continue;
            }

            if (field is Grid { Name: "AppearanceSuperBoolean", Children: [TextBox native, CheckBox check] })
            {
                if (BindingOperations.GetBinding(native, TextBox.TextProperty)?.Path.Path != "ValueAsString" ||
                    BindingOperations.GetBinding(check, ToggleButton.IsCheckedProperty) is not { Mode: BindingMode.TwoWay, Path.Path: "ValueAsString" } ||
                    check.IsVisible == native.IsVisible || check.IsEnabled == native.IsReadOnly)
                    yield return "Boolean field lost its validation editor, read-only state or binding.";
            }
            else if (field is TextBox text)
            {
                if (text.MinHeight != 24 || BindingOperations.GetBinding(text, TextBox.TextProperty)?.Mode != BindingMode.TwoWay ||
                    BindingOperations.GetBinding(text, TextBox.IsReadOnlyProperty)?.Path.Path != "IsReadOnly" ||
                    text.IsReadOnly && !Equals(text.Foreground, text.TryFindResource("Appearance.Muted")))
                    yield return $"Metadata scalar style or binding for {label.Content}.";
            }
            else if (field is not UserControl { MinWidth: 0, MaxWidth: double.PositiveInfinity } vector ||
                     CaptureSurface.Elements(vector).OfType<TextBox>().Select(box => box.Tag).ToArray() is not ["X", "Y", "Z"])
                yield return $"Metadata axes are missing or fixed-width for {label.Content}.";
        }

        static bool HasFieldNameBinding(Label label) => label.Content is TextBlock caption
            ? caption.TextWrapping == TextWrapping.Wrap &&
              BindingOperations.GetBinding(caption, TextBlock.TextProperty)?.Path.Path == "FieldName"
            : BindingOperations.GetBinding(label, ContentControl.ContentProperty)?.Path.Path == "FieldName";
    }

    internal static IEnumerable<string> SkeletonScrollWidth(Visibility collapsed, Visibility expanded, double delta)
    {
        if (collapsed != Visibility.Collapsed || expanded != Visibility.Visible)
            yield return $"Skeleton settings did not exercise a scrollbar transition ({collapsed} → {expanded}).";
        if (delta != 0)
            yield return $"Skeleton settings changed the sidebar cards by {delta:F1} DIP.";
    }

    private static bool IsFloatingEditor(DependencyObject? view) => view?.GetType().FullName is
        "Editors.KitbasherEditor.Core.KitbasherView" or "Editors.Shared.Core.Common.BaseControl.EditorHostView";

    internal static IEnumerable<string> CheckKitbashViewport(Window window, FrameworkElement[] visual)
    {
        var scene = visual.OfType<GameWorld.Core.WpfWindow.D3D11Host>().Single();
        var bounds = BoundsIn(scene, window);
        var viewport = visual.OfType<Grid>().SingleOrDefault(grid =>
            grid.Clip is RectangleGeometry { RadiusX: 8, RadiusY: 8 } && scene.IsDescendantOf(grid));
        var frame = viewport == null ? Rect.Empty : BoundsIn(viewport, window);
        if (Math.Abs(frame.Left - bounds.Left) > Epsilon || Math.Abs(frame.Top - bounds.Top) > Epsilon ||
            Math.Abs(frame.Right - bounds.Right) > Epsilon || Math.Abs(frame.Bottom - bounds.Bottom) > Epsilon)
            yield return $"KitbashViewportClip {frame} vs {bounds}";
        Border Card(string name) => visual.OfType<Border>().Single(item => item.Name == "AppearanceKitbash" + name);
        var tools = BoundsIn(Card("Tools"), window);
        var rail = BoundsIn(Card("Rail"), window);
        var panel = BoundsIn(Card("SidebarCard"), window);
        var options = visual.OfType<Border>().SingleOrDefault(item => item.Name == "AppearanceKitbashViewportOptions");
        var player = BoundsIn(Card("Player"), window);
        var axis = BoundsIn(visual.Single(item => item.Name == "AppearanceKitbashAxis"), window);
        var stats = visual.OfType<TextBlock>().Single(item => item.Name == "AppearanceKitbashStats");
        var readout = BoundsIn(stats, window);
        if (Math.Abs(bounds.Right - panel.Right - 10) > Epsilon || Math.Abs(bounds.Top + 10 - panel.Top) > Epsilon ||
            panel.Bottom > axis.Top + Epsilon || !bounds.Contains(panel))
            yield return $"KitbashFloatingInspector {panel} in {bounds}";
        if (!bounds.Contains(tools) || !bounds.Contains(rail) || tools.Bottom >= rail.Top ||
            Math.Abs(rail.Left - tools.Left) > Epsilon || Math.Abs(tools.Top - panel.Top) > Epsilon ||
            Card("Rail").Clip is not RectangleGeometry { RadiusX: 8 } || Card("Tools").CornerRadius != new CornerRadius(8))
            yield return $"KitbashFloatingTools {tools} {rail}";
        if (options != null)
        {
            var area = BoundsIn(options, window);
            if (!bounds.Contains(area) || area.IntersectsWith(tools) || area.IntersectsWith(panel) || Math.Abs(area.Top - panel.Top) > Epsilon ||
                options.CornerRadius != new CornerRadius(8) || options.Child is not ContentControl { Content: FrameworkElement })
                yield return $"KitbashViewportOptions {area} overlaps tools or inspector";
        }
        else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BETTERUI_QA_BLENDER_CONTROLS")))
            yield return "MissingBlenderViewportOptions";
        var menu = visual.OfType<Menu>().First();
        if (BoundsIn(menu, window).Bottom > bounds.Top + Epsilon || !bounds.Contains(player) ||
            Math.Abs(bounds.Bottom - player.Bottom - 10) > Epsilon || Math.Abs(player.Left - bounds.Left - 10) > Epsilon ||
            Math.Abs(bounds.Right - player.Right - 10) > Epsilon || Card("Player").CornerRadius != new CornerRadius(8))
            yield return $"KitbashAnimationPlacement {player} in {bounds}";
        if (Math.Abs(axis.Right - bounds.Right) > Epsilon || Math.Abs(axis.Bottom - player.Top) > Epsilon ||
            Math.Abs(readout.Left - bounds.Left - 12) > Epsilon || Math.Abs(readout.Bottom - player.Top + 10) > Epsilon ||
            readout.IntersectsWith(rail) || stats.IsHitTestVisible || !stats.Text.StartsWith("FPS: ") || !stats.Text.Contains('\n'))
            yield return $"KitbashHud {axis} {readout} '{stats.Text}'";
        // Verify the real WPF input route without activating a window or generating mouse events.
        var openPoints = new[] { new Point(readout.Left + 8, readout.Top + 8),
            new Point(rail.Left + 14, rail.Bottom + 4), new Point(tools.Left + 12, tools.Top - 5) };
        foreach (var point in openPoints.Where(bounds.Contains))
            if (window.InputHitTest(point) != scene)
                yield return $"KitbashSceneInputBlocked {point} by {window.InputHitTest(point)?.GetType().Name}";
    }

    private static IEnumerable<string> Kitbash(Window window, FrameworkElement[] nodes)
    {
        if (nodes.OfType<UserControl>().FirstOrDefault(view => view.IsVisible &&
            view.GetType().FullName == "Editors.KitbasherEditor.Core.KitbasherView") is not { } kitbash)
            yield break;
        var visual = CaptureSurface.Elements(kitbash).Where(element => element.IsVisible).ToArray();
        foreach (var issue in CheckKitbashViewport(window, visual))
            yield return issue;
        if (visual.SingleOrDefault(element => element.Name == "AppearanceKitbashOutlinerHeader") is not { ActualHeight: 28 })
            yield return "MissingKitbashOutlinerHeader";
        var animationBar = visual.OfType<ToggleButton>().SingleOrDefault(button => button.Name == "AppearanceKitbashAnimationBar");
        if (animationBar == null || Math.Abs(animationBar.ActualHeight - 26) > Epsilon)
            yield return $"KitbashAnimationBarHeight {animationBar?.ActualHeight}";
        foreach (var action in visual.OfType<ButtonBase>().Where(button => button.DataContext is MenuBarButton { Action: not null }))
        {
            if (action.Content is not MaterialIcon { Width: >= 16 and <= 18, Height: >= 16 and <= 18 } ||
                action.ActualHeight != 28 || action.Template.FindName("Chrome", action) is not Border { BorderThickness: var border } ||
                border != default)
                yield return $"KitbashToolChrome {((MenuBarButton)action.DataContext).Action!.GetType().Name}";
            if (!action.IsEnabled && action.Template.FindName("Glyph", action) is not ContentPresenter { Opacity: 0.32 })
                yield return "KitbashDisabledGlyphOpacity";
        }

        var inspector = visual.OfType<UserControl>().SingleOrDefault(view => view.GetType().Name == "SceneItemEditorView");
        if (inspector == null)
            yield break;
        var fields = CaptureSurface.Elements(inspector).Where(element => element.IsVisible).ToArray();
        if (fields.Any(item => item is Label { Content: ":" } || item is TextBlock text && text.Text.Trim() == ":"))
            yield return "KitbashInspectorColon";
        var strips = visual.OfType<TabControl>().Where(tab => tab.Name == "AppearanceKitbashTabs").ToArray();
        if (strips.Length > 1)
            yield return "DuplicateKitbashInspectorTabs";
        if (strips is [var tabs])
        {
            var headers = tabs.Items.OfType<TabItem>().Where(item => item.IsVisible).ToArray();
            var headerBounds = BoundsIn(tabs, window);
            var bodyBounds = BoundsIn((ScrollViewer)inspector.Content, window);
            if (inspector.Template.FindName("AppearanceKitbashInspectorLayout", inspector) is not Grid { RowDefinitions.Count: 2 } ||
                kitbash.Content is not Grid { RowDefinitions.Count: 7 } || Grid.GetRow(inspector) != 4 ||
                Math.Abs(headerBounds.Bottom - bodyBounds.Top) > Epsilon ||
                headers.Length == 0 || headers.Select(header => BoundsIn(header, window).Top).Max() -
                headers.Select(header => BoundsIn(header, window).Top).Min() > Epsilon)
                yield return "KitbashInspectorTabBand";
            foreach (var problem in Overlap(headers, window, "KitbashInspectorTabs"))
                yield return problem;
        }
        foreach (var row in fields.OfType<Grid>().Where(grid => grid.Name == "AppearanceKitbashField"))
        {
            if (row.ColumnDefinitions.Count != 2 || Math.Abs(row.ColumnDefinitions[0].ActualWidth - 88) > Epsilon)
                yield return "KitbashInspectorColumns";
            foreach (var input in row.Children.OfType<Control>().Where(control => control.IsVisible && control is TextBox or ComboBox))
                if (Math.Abs(input.ActualHeight - 24) > Epsilon || Math.Abs(BoundsIn(input, window).Right - BoundsIn(row, window).Right) > Epsilon)
                    yield return $"KitbashInspectorInputAlignment {Describe(input)}";
        }
        foreach (var form in fields.OfType<UserControl>().Where(view => view.GetType().Name is "MeshView" or "MetalRoughView"))
        {
            var controls = CaptureSurface.Elements(form).Where(control => control.IsVisible).ToArray();
            var checks = controls.OfType<CheckBox>().ToArray();
            var indicators = new List<double>();
            foreach (var check in checks)
            {
                if (check.Template?.FindName("Indicator", check) is not Border indicator ||
                    indicator.ActualWidth != 16 || indicator.ActualHeight != 16 || indicator.CornerRadius != new CornerRadius(4) ||
                    indicator.BorderThickness != new Thickness(check.IsChecked == false ? 1 : 0) ||
                    !Equals(indicator.BorderBrush, window.TryFindResource("Appearance.StrongBorder")) ||
                    (check.IsChecked != false && !Equals(indicator.Background, window.TryFindResource("Appearance.Focus")) &&
                     !Equals(indicator.Background, window.TryFindResource("Appearance.FocusHover"))))
                    yield return $"KitbashCheckboxChrome {form.GetType().Name}";
                else
                    indicators.Add(BoundsIn(indicator, window).Left);
            }
            if (indicators.Count > 1 && indicators.Max() - indicators.Min() > 0.5)
                yield return $"KitbashCheckboxAlignment {form.GetType().Name}: {string.Join(", ", indicators.Select(x => x.ToString("F2")))}";
            if (form.GetType().Name == "MeshView" && controls.OfType<ComboBox>().FirstOrDefault() is { } combo &&
                combo.Template?.FindName("SelectionSite", combo) is FrameworkElement display &&
                controls.OfType<TextBox>().FirstOrDefault(box => box.Text.Length > 0) is { } field &&
                field.GetRectFromCharacterIndex(0) is { IsEmpty: false } caret)
            {
                var inputX = field.TranslatePoint(caret.TopLeft, window).X;
                var comboX = display.TranslatePoint(new Point(), window).X;
                if (Math.Abs(inputX - comboX) > 1.5)
                    yield return $"KitbashInputTextAlignment TextBox={inputX:F2} ComboBox={comboX:F2}";
            }
        }
        foreach (var section in fields.OfType<Expander>().Where(section =>
                     section.Template?.FindName("HeaderSite", section) is ToggleButton && section.Header is Panel))
        {
            var header = (Panel)section.Header;
            if (header.Background is SolidColorBrush { Color.A: > 0 } || CaptureSurface.Elements(header)
                    .OfType<Label>().Any(label => label.Background is SolidColorBrush { Color.A: > 0 }))
                yield return $"KitbashNestedExpanderBackground {section.DataContext?.GetType().Name}";
        }
        foreach (var input in fields.OfType<TextBox>().Where(Validation.GetHasError))
        {
            if (input.Template?.FindName("Chrome", input) is Border chrome &&
                Equals(chrome.BorderBrush, window.TryFindResource("Appearance.Danger")) &&
                (chrome.BorderThickness != new Thickness(1) || Validation.GetErrorTemplate(input) != null ||
                 nodes.OfType<Adorner>().Any(adorner => adorner.IsVisible && ReferenceEquals(adorner.AdornedElement, input) &&
                     adorner.GetType().Name == "TemplatedAdorner")))
                yield return "DoubleValidationBorder";
        }
        foreach (var slot in fields.OfType<DockPanel>().Where(panel => panel.Name == "AppearanceKitbashTextureSlot"))
        {
            if (slot.Children.OfType<Button>().Count(button => button.ActualHeight == 24 && button.ActualWidth == 24 &&
                    button.Content is MaterialIcon) != 3 ||
                slot.Children.OfType<CheckBox>().SingleOrDefault() is not { ActualWidth: >= 16 } ||
                slot.Children.OfType<TextBox>().SingleOrDefault() is not { ActualWidth: >= 32 })
                yield return "KitbashTextureActions";
            foreach (var problem in Overlap(slot.Children.OfType<FrameworkElement>(), window, "KitbashTextureOverlap"))
                yield return problem;
        }
        foreach (var view in fields.OfType<UserControl>().Where(view => view.GetType().Name is "ModelMaterialView" or "WeightedMaterialView"))
        {
            foreach (var problem in MaterialAttributeCaptions(view))
                yield return problem;
            foreach (var problem in MaterialValues.Check(view))
                yield return problem;
            foreach (var combo in CaptureSurface.Elements(view).OfType<ComboBox>().Where(combo => combo.IsVisible))
            {
                if (combo.SelectedItem?.ToString() is not { Length: > 0 } selection)
                    continue;
                var display = CaptureSurface.Elements(combo).OfType<ContentPresenter>().FirstOrDefault();
                if (display == null)
                    continue;
                var text = new FormattedText(selection, CultureInfo.CurrentCulture, combo.FlowDirection,
                    new Typeface(combo.FontFamily, combo.FontStyle, combo.FontWeight, combo.FontStretch),
                    combo.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(combo).PixelsPerDip);
                if (text.Width > display.ActualWidth + Epsilon)
                    yield return $"MaterialShaderClipped {selection}: {text.Width:F1}>{display.ActualWidth:F1}";
            }
            foreach (var panel in CaptureSurface.Elements(view).OfType<Panel>().Where(panel => panel.IsVisible &&
                         panel is DockPanel or StackPanel && panel.Children.Count > 1 &&
                         panel.Children.OfType<FrameworkElement>().All(child => child.IsVisible == false || child.ActualWidth > 0)))
            foreach (var problem in Overlap(panel.Children.OfType<FrameworkElement>().Where(child => child.IsVisible),
                         window, "KitbashMaterialRows"))
                yield return problem;
        }
        var axes = fields.OfType<TextBox>().Where(box =>
            BindingOperations.GetBinding(box, TextBox.TextProperty)?.Path.Path is
                "Vector3.X.TextValue" or "Vector3.Y.TextValue" or "Vector3.Z.TextValue")
            .Where(box => (box.Parent as Grid)?.ColumnDefinitions.Count == 5).ToArray();
        if (axes.Length > 0 && (axes.Length != 3 || axes.Min(box => box.ActualWidth) < 24 ||
                               axes.Max(box => box.ActualWidth) - axes.Min(box => box.ActualWidth) > Epsilon))
            yield return $"KitbashAxisWidths {string.Join(", ", axes.Select(box => box.ActualWidth))}";
    }

    internal static IEnumerable<string> MaterialAttributeCaptions(FrameworkElement view)
    {
        foreach (var attribute in CaptureSurface.Elements(view).OfType<AeAttribute>().Where(field => field.IsVisible))
        {
            if (attribute.FindName("Text") is not TextBlock { HorizontalAlignment: HorizontalAlignment.Left, TextAlignment: TextAlignment.Left })
                yield return $"KitbashMaterialCaptionAlignment '{attribute.LabelText}'";
        }
    }

    private static IEnumerable<string> InspectorFields(Window window, FrameworkElement[] nodes, Rect bounds)
    {
        foreach (var count in nodes.OfType<TextBlock>().Where(text => text.IsVisible &&
                     BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path is "Mesh.VertexCount" or "Mesh.IndexCount"))
        {
            var area = BoundsIn(count, window);
            var viewport = ScrollViewport(count, window, bounds);
            if (area.Bottom >= viewport.Top && area.Top <= viewport.Bottom && area.Right > viewport.Right + Epsilon)
                yield return $"KitbashMeshCountClipped '{count.Text}'";
        }
        foreach (var label in nodes.OfType<Label>().Where(label => label.IsVisible && label.Content is string { Length: > 0 }))
        {
            if (!HasInspectorSection(label) || !BoundsIn(label, window).IntersectsWith(ScrollViewport(label, window, bounds)))
                continue;
            var text = (string)label.Content;
            var visuals = CaptureSurface.Elements(label).ToArray();
            var presenter = visuals.OfType<ContentPresenter>().FirstOrDefault();
            var painted = visuals.OfType<TextBlock>().FirstOrDefault();
            var available = presenter?.ActualWidth ?? label.ActualWidth - label.Padding.Left - label.Padding.Right;
            var formatted = new FormattedText(painted?.Text ?? text, CultureInfo.GetCultureInfo("zh-CN"), label.FlowDirection,
                new Typeface(painted?.FontFamily ?? label.FontFamily, painted?.FontStyle ?? label.FontStyle,
                    painted?.FontWeight ?? label.FontWeight, painted?.FontStretch ?? label.FontStretch),
                painted?.FontSize ?? label.FontSize, Brushes.White, null, TextOptions.GetTextFormattingMode(painted ?? (DependencyObject)label),
                VisualTreeHelper.GetDpi(label).PixelsPerDip);
            if (painted is { TextWrapping: not TextWrapping.NoWrap } && available > 0)
            {
                formatted.MaxTextWidth = available;
                if (formatted.Height > painted.ActualHeight + 2)
                    yield return $"InspectorLabelClipped '{text}' {formatted.Height:F1}>{painted.ActualHeight:F1}";
            }
            else if (formatted.Width > available + 2)
                yield return $"InspectorLabelClipped '{text}' {formatted.Width:F1}>{available:F1}";
        }
    }

    private static IEnumerable<string> Overlap(IEnumerable<FrameworkElement> elements, Window window, string issue)
    {
        var bounds = elements.Select(element => (Element: element, Rect: BoundsIn(element, window))).ToArray();
        for (var left = 0; left < bounds.Length; left++)
        for (var right = left + 1; right < bounds.Length; right++)
        {
            var intersection = Rect.Intersect(bounds[left].Rect, bounds[right].Rect);
            if (!intersection.IsEmpty && intersection.Width > Epsilon && intersection.Height > Epsilon)
                yield return $"{issue} {Describe(bounds[left].Element)} / {Describe(bounds[right].Element)} {intersection.Width:F1}x{intersection.Height:F1}";
        }
    }

    private static bool HasInspectorSection(DependencyObject element)
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is UserControl view && view.GetType().Name == "SceneItemEditorView")
                return true;
        return false;
    }

    private static T? Ancestor<T>(DependencyObject child) where T : DependencyObject
    {
        for (var parent = VisualTreeHelper.GetParent(child); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is T match)
                return match;
        return null;
    }

    private static IEnumerable<string> AnimationPack(UserControl pack)
    {
        var nodes = CaptureSurface.Elements(pack).ToArray();
        var filter = nodes.OfType<TextBox>().Single(box =>
            BindingOperations.GetBinding(box, TextBox.TextProperty)?.Path.Path == "AnimationPackItems.Filter");
        if (string.IsNullOrEmpty(filter.Text) && !filter.IsKeyboardFocusWithin)
        {
            var hint = filter.Template.FindName("Watermark", filter) as TextBlock;
            if (hint is not { IsVisible: true, Text.Length: > 0 })
                yield return $"MissingAnimationPackWatermark '{TextBoxExtensions.GetWatermark(filter)}' " +
                    $"(caption='{hint?.Text}', visibility={hint?.Visibility})";
        }
        if (filter.Text == "[" && (filter.Template.FindName("Chrome", filter) is not Border chrome ||
            chrome.BorderBrush != filter.TryFindResource("Appearance.Danger")))
            yield return "MissingAnimationPackRegexWarning";

        var list = nodes.OfType<ListView>().Single(view =>
            BindingOperations.GetBinding(view, ItemsControl.ItemsSourceProperty)?.Path.Path == "AnimationPackItems.Values");
        if (list.Items.Count > 0 && !CaptureSurface.Elements(list).OfType<TextBlock>().Any(label =>
                label.IsVisible && BindingOperations.GetBinding(label, TextBlock.TextProperty)?.Path.Path == "FileName"))
            yield return "MissingAnimationPackFileName";
    }

    internal static Rect VisibleBounds(FrameworkElement element, FrameworkElement root)
    {
        var bounds = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        if (ReferenceEquals(element, root))
            return bounds;
        var visible = BoundsIn(element, root);
        visible.Intersect(ScrollViewport(element, root, bounds));
        return visible;
    }

    public static IEnumerable<PackContrast> PackSuffixes(FrameworkElement[] nodes)
    {
        foreach (var label in nodes.OfType<TextBlock>().Where(label =>
                     label.IsVisible && (label.Name == "AppearancePackCurrent" || label.Text.Trim() is "[只读]" or "[活动]" or "[当前]")))
        {
            var selected = false;
            var selectionActive = false;
            for (var parent = VisualTreeHelper.GetParent(label); parent != null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (parent is not TreeViewItem item)
                    continue;
                selected = item.IsSelected;
                selectionActive = (bool)item.GetValue(Selector.IsSelectionActiveProperty);
                break;
            }
            // The AE template paints the selected row via a border separate from the label.
            var background = label.Name == "AppearancePackCurrent" ? Background(label) : selected
                ? label.TryFindResource(selectionActive ? "TreeViewItem.Selected.Background" :
                    "TreeViewItem.Selected.Inactive.Background") as Brush ?? Background(label)
                : Background(label);
            yield return new PackContrast(label.Text.Trim(), selected, selectionActive, label.Foreground.ToString(),
                background?.ToString(), Contrast(label.Foreground, background));
        }
    }

    private static Rect BoundsIn(FrameworkElement element, Visual ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));

    private static Rect ScrollViewport(FrameworkElement element, FrameworkElement root, Rect bounds)
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent != null && parent != root; parent = VisualTreeHelper.GetParent(parent))
            if (parent is ScrollContentPresenter presenter)
                bounds.Intersect(BoundsIn(presenter, root));
        return bounds;
    }

    private static Brush? Background(DependencyObject element)
    {
        for (var current = VisualTreeHelper.GetParent(element); current != null; current = VisualTreeHelper.GetParent(current))
        {
            var brush = current switch
            {
                Border border => border.Background,
                Panel panel => panel.Background,
                Control control => control.Background,
                _ => null,
            };
            if (brush is SolidColorBrush { Color.A: 255 })
                return brush;
        }
        return null;
    }

    private static double? Contrast(Brush foreground, Brush? background)
    {
        if (foreground is not SolidColorBrush text || background is not SolidColorBrush surface)
            return null;
        return PaletteAudit.Contrast(text, surface.Color, 1);
    }

    private static string Describe(FrameworkElement element) =>
        string.IsNullOrEmpty(element.Name) ? element.GetType().Name : $"{element.GetType().Name}.{element.Name}";
}

internal sealed record PackContrast(string Label, bool Selected, bool SelectionActive, string Foreground,
    string? Background, double? Ratio);

internal sealed class BindingTrace : TraceListener
{
    private readonly TraceSource _source = PresentationTraceSources.DataBindingSource;
    private readonly SourceLevels _originalLevel;
    public List<string> Errors { get; } = [];

    public BindingTrace()
    {
        _originalLevel = _source.Switch.Level;
        _source.Switch.Level = SourceLevels.Error;
        _source.Listeners.Add(this);
    }

    public void Clear() => Errors.Clear();
    public override void Write(string? message) { }
    public override void WriteLine(string? message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            Errors.Add($"Binding: {message}");
    }

    protected override void Dispose(bool disposing)
    {
        _source.Listeners.Remove(this);
        _source.Switch.Level = _originalLevel;
        base.Dispose(disposing);
    }
}
