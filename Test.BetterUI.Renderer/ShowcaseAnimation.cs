using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Shared.Ui.BaseDialogs.FilterDialog;
using Material.Icons.WPF;
using Editors.Shared.Core.Editors.BoneMapping;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private delegate void SaveDetail(string file, Rect area, FrameworkElement? popup = null, Point origin = default);

    private void CaptureGutter(bool left, bool empty, SaveDetail save)
    {
        var tabs = (TabControl)_main.FindName("EditorsTabControl");
        var grid = left ? (Grid)VisualTreeHelper.GetParent(tabs) : (Grid)VisibleView("KitbasherView").Content;
        var splitter = grid.Children.OfType<GridSplitter>().Single(split => Grid.GetColumn(split) == 1);
        var edges = CaptureSurface.Elements(_main).Where(item => item.IsVisible &&
            (item.Name == "AppearanceSplitterLeftEdge" || item.Name == "AppearanceSplitterRightEdge")).ToArray();
        var expected = left ? 1 : 2;
        var bar = BoundsInMain(splitter);
        if (Math.Abs(bar.Width - 7) > 0.5 || splitter.Template.FindName("DividerLine", splitter) != null)
            throw new InvalidOperationException("The vertical gutter has an unexpected visible divider.");

        OffscreenInput.MoveTo(splitter);
        _main.UpdateLayout();
        var hover = edges.SelectMany(SplitterFills).ToArray();
        if (!splitter.IsMouseOver || hover.Length != expected ||
            hover.Any(item => item.Geometry.Bounds.Width is < 6 or > 9 ||
                !UsesSplitterColor(item, _main.FindResource("Appearance.SplitterEdgeHover"))))
            throw new InvalidOperationException($"The {(left ? "left" : "right")} gutter did not trace {expected} curved facing edges ({hover.Length}).");

        if (empty || !left)
        {
            var card = CaptureSurface.Elements(_main).OfType<Border>().Single(border => border.IsVisible &&
                border.Name == (empty ? "AppearanceEmptyWorkspaceCard" : "AppearanceWorkspaceAccentFrame"));
            var cardArea = BoundsInMain(card);
            var area = new Rect(bar.Left - 50, cardArea.Top - 6, bar.Width + (left ? 100 : 228), empty ? cardArea.Height + 12 : 230);
            save(left ? "LeftSplitterHover" : "RightSplitterHover", area);
        }

        var draggingKey = (DependencyPropertyKey)typeof(Thumb)
            .GetField("IsDraggingPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        try
        {
            splitter.SetValue(draggingKey, true);
            _main.UpdateLayout();
            if (edges.SelectMany(SplitterFills).Count(item => UsesSplitterColor(item, _main.FindResource("Appearance.Focus"))) != expected)
                throw new InvalidOperationException("The edge highlight did not switch to its drag brush.");
        }
        finally
        {
            splitter.SetValue(draggingKey, false);
            OffscreenInput.MoveTo(tabs);
            _main.UpdateLayout();
        }
        if (edges.SelectMany(SplitterFills).Any())
            throw new InvalidOperationException("An edge highlight remains active after leaving the gutter.");
        _runtimeChecks.Add(new NativeLayoutResult("dark", "Rounded gutter edges on hover and drag", []));
    }

    private static IEnumerable<GeometryDrawing> SplitterFills(FrameworkElement edge) =>
        VisualTreeHelper.GetDrawing(edge)?.Children.OfType<GeometryDrawing>()
            .Where(drawing => drawing is { Pen: null, Brush: not null }) ?? [];

    private static bool UsesSplitterColor(GeometryDrawing drawing, object resource) =>
        resource is SolidColorBrush expected && (drawing.Brush switch
        {
            SolidColorBrush solid => solid.Color == expected.Color,
            LinearGradientBrush gradient => gradient.GradientStops.Count(stop => stop.Color == expected.Color) == 2 &&
                gradient.GradientStops.Any(stop => stop.Color.A == 0),
            _ => false,
        });

    private void CaptureAnimation(string theme, SaveDetail save)
    {
        var view = VisibleView("AnimationView");
        var combo = CaptureSurface.Elements(view).OfType<ComboBox>().Single(item => item.IsEditable);
        var editBinding = combo.GetBindingExpression(ComboBox.TextProperty);
        var selection = combo.GetBindingExpression(Selector.SelectedItemProperty);
        if (combo.Template.FindName("PART_EditableTextBox", combo) is not TextBox editing ||
            combo.Template.FindName("PART_Popup", combo) is not Popup popup || popup.VerticalOffset != 4 ||
            editBinding?.ParentBinding.Path.Path != "Animation.AttachableBones.Filter" || selection == null)
            throw new InvalidOperationException("The attachment ComboBox lost its native editing or binding parts.");

        var originalText = combo.Text;
        var originalSelection = combo.SelectedItem;
        var maximum = combo.MaxDropDownHeight;
        var placement = popup.Placement;
        var offset = popup.VerticalOffset;
        var animation = popup.PopupAnimation;
        try
        {
            editing.SetCurrentValue(TextBox.TextProperty, "head");
            CaptureSurface.Pump();
            if (combo.Text != "head" || editBinding.ResolvedSource is not { } filter ||
                filter.GetType().GetProperty("Filter")?.GetValue(filter) is not string typed || typed != "head")
                throw new InvalidOperationException("Typing did not reach the native attachment filter.");
            editing.SetCurrentValue(TextBox.TextProperty, "");
            CaptureSurface.Pump();
            var bones = combo.Items.OfType<AnimatedBone>().Where(item => item.BoneIndex.Value >= 0).ToArray();
            var bone = bones.OrderByDescending(candidate => bones.Count(item =>
                    item.Name.Value.Contains(candidate.Name.Value, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault() ?? throw new InvalidOperationException("The checked-out skeleton did not populate the attachment list.");

            combo.SetCurrentValue(Selector.SelectedItemProperty, bone);
            if (!ReferenceEquals(selection.ResolvedSource?.GetType().GetProperty("SelectedItem")?.GetValue(selection.ResolvedSource), bone))
                throw new InvalidOperationException("Selecting an attachment did not reach the native view model.");
            combo.SetCurrentValue(ComboBox.MaxDropDownHeightProperty, 156d);
            popup.Placement = PlacementMode.Top;
            popup.VerticalOffset = -4;
            popup.PopupAnimation = PopupAnimation.None;
            combo.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);
            CaptureSurface.Pump();
            if (!popup.IsOpen || popup.Child is not FrameworkElement flyout ||
                !CaptureSurface.Elements(flyout).OfType<ComboBoxItem>().Any(item => item.IsSelected &&
                    item.Template.FindName("SelectedPill", item) is Rectangle { Width: 3, IsVisible: true }))
                throw new InvalidOperationException("The real editable dropdown did not render a selected bone pill.");
            var trigger = BoundsInMain(combo);
            var origin = new Point(trigger.Left + popup.HorizontalOffset, trigger.Top + popup.VerticalOffset - flyout.ActualHeight);
            var area = trigger;
            area.Union(new Rect(origin, flyout.RenderSize));
            if (combo.Parent is FrameworkElement row)
                area.Union(BoundsInMain(row));
            area.Inflate(12, 7);
            save("AttachToEditableCombo", area, flyout, origin);
        }
        finally
        {
            combo.SetCurrentValue(ComboBox.IsDropDownOpenProperty, false);
            combo.SetCurrentValue(ComboBox.MaxDropDownHeightProperty, maximum);
            combo.SetCurrentValue(Selector.SelectedItemProperty, originalSelection);
            editing.SetCurrentValue(TextBox.TextProperty, originalText);
            popup.Placement = placement;
            popup.VerticalOffset = offset;
            popup.PopupAnimation = animation;
            CaptureSurface.Pump();
        }

        CaptureAnimationPlayer(theme, save);
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Editable attachment and native animation transport and browser", []));
    }

    private void CaptureAnimationPlayer(string theme, SaveDetail save)
    {
        var player = VisibleView("AnimationPlayerView");
        var bar = CaptureSurface.Elements(player).OfType<ToggleButton>().Single(item => item.Name == "AppearanceKitbashAnimationBar");
        var barBounds = BoundsInMain(bar);
        var title = (FrameworkElement)bar.Template.FindName("AnimationTitle", bar);
        var titleBounds = BoundsInMain(title);
        if (Math.Abs(titleBounds.Left + titleBounds.Width / 2 - barBounds.Left - barBounds.Width / 2) > 0.5 ||
            CaptureSurface.Elements(bar).OfType<MaterialIcon>().Any(icon => icon.Kind.ToString() == "PlayPause"))
            throw new InvalidOperationException("The collapsed animation title is not centered or still contains a play icon.");
        if (theme == "dark")
        {
            barBounds.Inflate(5, 24);
            save("AnimationBarCentered", barBounds);
        }

        var selector = NativeLayoutSnapshot.Logical(player).OfType<Expander>().Single();
        var toggle = NativeLayoutSnapshot.Logical(player).OfType<ToggleButton>().Single(item => item.Name == "AppearanceKitbashSelectorToggle");
        var wasChecked = bar.IsChecked;
        var oldExpanded = selector.IsExpanded;
        FilterUserControl? browser = null;
        Button? browse = null;
        var pickers = NativeLayoutSnapshot.Logical(player).OfType<CollapsableFilterControl>().ToArray();
        var picker = pickers.Single(item => item.Name == "AppearanceKitbashSkeletonPicker");
        var animationPicker = pickers.Single(item => item.Name == "AppearanceKitbashAnimationPicker");
        var oldSkeleton = picker.SelectedItem;
        var oldAnimation = animationPicker.SelectedItem;
        try
        {
            bar.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            CaptureSurface.Pump();
            var controls = CaptureSurface.Elements(player).ToArray();
            var transport = controls.OfType<StackPanel>().Single(item => item.Name == "AppearanceKitbashTransport");
            var buttons = transport.Children.OfType<ButtonBase>().ToArray();
            var expected = new[] { "FirstFrameCommand", "PrivFrameCommand", "PausePlayCommand", "NextFrameCommand", "LastFrameCommand" };
            if (!selector.IsExpanded || !buttons.Select(button => button.GetBindingExpression(ButtonBase.CommandProperty)?.ParentBinding.Path.Path).SequenceEqual(expected) ||
                buttons.Any(button => button.Command == null || button.Content is not MaterialIcon ||
                    Math.Abs(button.TranslatePoint(new Point(), transport).Y) > 0.5))
                throw new InvalidOperationException("The animation transport lost a native command or its single-row layout.");
            var progress = controls.OfType<ProgressBar>().Single(item => item.Name == "AppearanceKitbashPlaybackProgress");
            if (progress.GetBindingExpression(RangeBase.ValueProperty)?.ParentBinding.Path.Path != "CurrentFrame" ||
                progress.GetBindingExpression(RangeBase.MaximumProperty)?.ParentBinding.Path.Path != "MaxFrames" || progress.ActualHeight != 4)
                throw new InvalidOperationException("The animation progress did not bind to the native frame state.");

            browser = (FilterUserControl)picker.FindName("FilterBox");
            browse = (Button)picker.FindName("BrowseButton");
            var list = (ListView)browser.FindName("ResultList");
            var text = (TextBox)browser.FindName("SearchTextBox");
            browse.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CaptureSurface.Pump();
            if (!list.IsVisible || list.Items.Count == 0 || browser.OnSearch == null ||
                !BindingOperations.IsDataBound(list, Selector.SelectedItemProperty) || text.ActualHeight != 26)
                throw new InvalidOperationException("The native skeleton browser did not open with its search and selection.");
            var initialCount = list.Items.Count;
            text.SetCurrentValue(TextBox.TextProperty, "^UNMATCHABLE_APPEARANCE_TEST$");
            CaptureSurface.Pump();
            if (list.Items.Count != 0)
                throw new InvalidOperationException("The animation browser no longer passes typed search text to the host.");
            text.SetCurrentValue(TextBox.TextProperty, "");
            CaptureSurface.Pump();
            if (list.Items.Count != initialCount)
                throw new InvalidOperationException("Clearing the filter did not restore the host result list.");
            var skeleton = list.Items.Cast<string>().FirstOrDefault(path =>
                path.EndsWith("humanoid01.anim", StringComparison.OrdinalIgnoreCase)) ??
                throw new InvalidOperationException("The fixture skeleton was missing from the real result list.");
            if (!Equals(list.SelectedItem, skeleton))
                list.SetCurrentValue(Selector.SelectedItemProperty, skeleton);
            CaptureSurface.Pump();
            if (!Equals(picker.SelectedItem, skeleton))
                throw new InvalidOperationException("Selecting the skeleton did not reach the native picker.");
            var idle = animationPicker.SearchItems.Cast<object>().FirstOrDefault(item =>
                item.GetType().GetProperty("AnimationFile")?.GetValue(item) is string file &&
                file.Contains("stand_idle", StringComparison.OrdinalIgnoreCase));
            if (idle == null)
                throw new InvalidOperationException("The real fixture idle animation was unavailable.");
            animationPicker.SetCurrentValue(CollapsableFilterControl.SelectedItemProperty, idle);
            CaptureSurface.Pump();
            var next = buttons[3].Command!;
            for (var i = 0; i < Math.Min(40, progress.Maximum / 3); i++)
                next.Execute(null);
            CaptureSurface.Pump();
            var shortNames = CaptureSurface.Elements(player).OfType<TextBlock>().Where(item =>
                item.GetBindingExpression(TextBlock.TextProperty)?.ParentBinding.Path.Path == "SelectedAnimation.AnimationFile").ToArray();
            if (shortNames.Length != 2 || shortNames.Any(item => item.Text != "hu1_2hh_stand_idle_01.anim"))
                throw new InvalidOperationException("The player summary did not display the real short animation filename.");
            if (progress.Maximum <= 0 || progress.Value <= 0 || !ReferenceEquals(animationPicker.SelectedItem, idle))
                throw new InvalidOperationException("The real idle animation did not update the frame counter and playback progress.");
            if (theme == "dark")
                SavePlayer("AnimationBrowserOpen");
            browse.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CaptureSurface.Pump();
            SavePlayer("AnimationPlayerExpanded");

            void SavePlayer(string file)
            {
                var nodes = CaptureSurface.Elements(_main).ToArray();
                var problems = LayoutAudit.Scan(_main, nodes).Concat(PaletteAudit.Scan(_main, nodes, theme == "dark")).ToArray();
                if (problems.Length != 0)
                    throw new InvalidOperationException(string.Join(" | ", problems));
                var area = BoundsInMain(player);
                area.Inflate(5, 8);
                save(file, area);
            }
        }
        finally
        {
            if (browser?.IsVisible == true)
                browse?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if (!Equals(picker.SelectedItem, oldSkeleton))
                picker.SetCurrentValue(CollapsableFilterControl.SelectedItemProperty, oldSkeleton);
            if (!ReferenceEquals(animationPicker.SelectedItem, oldAnimation))
                animationPicker.SetCurrentValue(CollapsableFilterControl.SelectedItemProperty, oldAnimation);
            selector.SetCurrentValue(Expander.IsExpandedProperty, oldExpanded);
            bar.SetCurrentValue(ToggleButton.IsCheckedProperty, wasChecked);
            CaptureSurface.Pump();
        }
    }

    private Rect BoundsInMain(FrameworkElement element) => element.TransformToAncestor(_main)
        .TransformBounds(new Rect(new Point(), element.RenderSize));

}
