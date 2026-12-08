using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Material.Icons;
using Material.Icons.WPF;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.ToolCreation;
using Shared.Ui.BaseDialogs;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static readonly (string Id, string Case, string View)[] VisualEditors =
    [
        ("BMD_Editor", "BmdEditor", "BmdEditorView"),
        ("Csc_Editor", "CscEditor", "CscEditorView"),
        ("Vfx_Editor", "VfxEditor", "VfxEditorView"),
        ("Texture_Editor", "TexturePreview", "TexturePreviewView"),
        ("Twui_Editor", "TwuiEditor", "TwuiMainView"),
    ];

    private void RunVisualBatch(string themeName, EditorInfo[] editors, string? filter, BindingTrace trace)
    {
        var manager = _services.GetRequiredService<IEditorManager>();
        foreach (var (id, name, viewName) in VisualEditors)
        {
            var info = editors.Single(item => item.Id.Value == id);
            IEditorInterface? editor = null;
            UserControl? root = null;
            Panel? original = null;
            ToolBar? nativeBand = null;
            object[] nativeItems = [];
            (ButtonBase Button, object Content, ControlTemplate Template, string Name, object ToolTip)[] nativeButtons = [];
            MenuItem? nativeAdd = null;
            Style? nativeMenuStyle = null;
            Capture(themeName, name, info.View.FullName!, _ =>
            {
                DemandActiveTheme();
                SetEnabled(false);
                editor = name == "TexturePreview" ? manager.CreateFromFile(_fixtures.TextureSample) : manager.Create(info.Id);
                CaptureSurface.Pump();
                root = VisibleView(viewName);
                original = (Panel)root.Content;
                nativeBand = original.Children.OfType<ToolBar>().SingleOrDefault();
                if (nativeBand != null)
                {
                    nativeItems = nativeBand.Items.Cast<object>().ToArray();
                    nativeButtons = nativeBand.Items.OfType<ButtonBase>().Select(button =>
                        (button, button.Content, button.Template, AutomationProperties.GetName(button), button.ToolTip)).ToArray();
                    nativeAdd = nativeBand.Items.OfType<Menu>().SelectMany(menu => menu.Items.OfType<MenuItem>()).SingleOrDefault();
                    nativeMenuStyle = nativeAdd?.Resources[typeof(MenuItem)] as Style;
                }
                SetEnabled(true);
                if (!ReferenceEquals(OriginalPanel(root, name), original))
                    throw new InvalidOperationException("Appearance replaced the native panel instance.");
                if (name == "VfxEditor")
                {
                    if (CaptureSurface.Elements(root).OfType<Border>().Count(item => item.IsVisible &&
                        item.Name is "AppearanceVfxPreview" or "AppearanceVfxInspector" or "AppearanceVisualTreeCard") != 3)
                        throw new InvalidOperationException("The empty VFX editor lost its three bounded cards.");
                }
                if (name != "TexturePreview")
                    _fixtures.Load(info, editor);
                PopulateVisualEditor(editor, root, name);
                CaptureSurface.Pump();
                var overlay = name == "CscEditor" ? Porthole(root) : null;
                var overlayParent = overlay?.Parent;
                CheckVisualEditor(themeName, name, editor, root, overlay, overlayParent);
                return _main;
            }, filter, trace, expectedView: info.View, after: () =>
            {
                if (editor == null)
                    return;
                try
                {
                    if (root != null && original != null)
                    {
                        SetEnabled(false);
                        var issues = CheckNativeVisual(root, original).ToList();
                        if (nativeBand != null)
                        {
                            if (!original.Children.Contains(nativeBand) || !nativeItems.SequenceEqual(nativeBand.Items.Cast<object>()))
                                issues.Add("Native toolbar items did not return to their original indices and toolbar instance.");
                            if (nativeButtons.Any(item => !ReferenceEquals(item.Content, item.Button.Content) ||
                                !ReferenceEquals(item.Template, item.Button.Template) || item.Name != AutomationProperties.GetName(item.Button) ||
                                !ReferenceEquals(item.ToolTip, item.Button.ToolTip)))
                                issues.Add("Native button content, template, accessible name or tooltip changed after disable.");
                            if (nativeAdd != null && (!ReferenceEquals(nativeMenuStyle, nativeAdd.Resources[typeof(MenuItem)]) ||
                                !DependencyPropertyHelper.GetValueSource(nativeAdd, Control.BackgroundProperty).IsExpression ||
                                !DependencyPropertyHelper.GetValueSource(nativeAdd, Control.ForegroundProperty).IsExpression))
                                issues.Add("The native Add menu style or resource references were not restored.");
                            if (name == "CscEditor")
                                CheckCscHistory(editor, nativeBand, issues);
                        }
                        var snapshot = new NativeLayoutSnapshot(_main);
                        var styles = NativeLayoutSnapshot.Logical(root).OfType<ItemsControl>().Select(list => (List: list, list.ItemContainerStyle)).ToArray();
                        SetEnabled(true);
                        SetEnabled(false);
                        issues.AddRange(snapshot.Check(_main));
                        if (styles.Any(entry => !ReferenceEquals(entry.List.ItemContainerStyle, entry.ItemContainerStyle)))
                            issues.Add("The native item container style was not restored.");
                        _nativeChecks.Add(new NativeLayoutResult(themeName, name, issues.ToArray()));
                    }
                }
                finally
                {
                    if (editor is ISaveableEditor saveable)
                        saveable.HasUnsavedChanges = false;
                    manager.CloseTool(editor);
                    CaptureSurface.Pump();
                    SetEnabled(true);
                }
            });
        }
    }

    private static Panel OriginalPanel(UserControl view, string name)
    {
        if (view.Content is not Grid { Name: "AppearanceVisualEditorFrame" } frame)
            throw new InvalidOperationException($"{name} opened with Appearance already enabled and remained native.");
        return name switch
        {
            "TexturePreview" => frame.Children.OfType<DockPanel>().Single(),
            "VfxEditor" => (DockPanel)frame.Children.OfType<Border>().Single().Child,
            _ => frame.Children.OfType<Grid>().Single(),
        };
    }

    private static string[] CheckNativeVisual(UserControl view, Panel original)
    {
        var issues = new List<string>();
        if (!ReferenceEquals(view.Content, original))
            issues.Add("The original editor panel was not restored.");
        if (NativeLayoutSnapshot.Logical(view).Any(item => item.Name.StartsWith("Appearance", StringComparison.Ordinal)))
            issues.Add("A Batch 2 card, toolbar or gutter remains on the native editor.");
        if (view.GetType().Name == "TexturePreviewView")
        {
            var native = NativeLayoutSnapshot.Logical(view).ToArray();
            if (native.OfType<RadioButton>().Count() != 5 || !native.OfType<Label>().Any(item => Equals(item.Content, ":")) ||
                native.OfType<Image>().Count(item => item.Width == 120 && item.Height == 120) != 5)
                issues.Add("The native colon labels or channel rows were not restored.");
        }
        if (view.GetType().Name is "BmdEditorView" or "CscEditorView" or "VfxEditorView" &&
            original.Children.OfType<ToolBar>().Count() != 1)
            issues.Add("The original toolbar parent was not restored.");
        return issues.ToArray();
    }

    private void VerifyLiveVisualTabs(EditorInfo[] editorInfos)
    {
        var manager = _services.GetRequiredService<IEditorManager>();
        var opened = new List<(IEditorInterface Editor, UserControl View, Panel Native, FrameworkElement Frame)>();
        try
        {
            DemandActiveTheme();
            Add(manager.CreateFromFile(_fixtures.TextureSample), "TexturePreviewView", "TexturePreview");
            foreach (var (id, name, viewName) in VisualEditors.Take(3))
            {
                var info = editorInfos.Single(candidate => candidate.Id.Value == id);
                var editor = manager.Create(info.Id);
                Add(editor, viewName, name);
                _fixtures.Load(info, editor);
                CaptureSurface.Pump();
            }
            Add(manager.CreateFromFile(_fixtures.PngSample), "TexturePreviewView", "TexturePreview");
            Add(manager.CreateFromFile(_fixtures.JpegSample), "TexturePreviewView", "TexturePreview");
            foreach (var (editor, view, _, frame) in opened)
            {
                manager.SetEditorAsCurrent(editor);
                CaptureSurface.Pump();
                DemandActiveTheme();
                var issues = new List<string>();
                if (VisibleView(view.GetType().Name) != view || !ReferenceEquals(frame, view.Content))
                    issues.Add("Switching tabs did not reuse the adapted native view.");
                if (editor is IFileEditor { CurrentFile: { } file } && view.GetType().Name == "TexturePreviewView")
                {
                    var channels = CaptureSurface.Elements(view).OfType<RadioButton>().Where(item => item.Name == "AppearanceTextureChannel").ToArray();
                    if (channels.Length != 5 || channels.Any(item => !item.IsVisible ||
                        !CaptureSurface.Elements(item).OfType<Image>().Any(image => image.Source != null && image.ActualWidth <= 80)))
                        issues.Add($"Opening {file.Name} did not materialize five compact native texture channels.");
                    CheckToolBand(Named<Border>(view, "AppearanceVisualWorkspace"), "TexturePreview", issues);
                }
                _runtimeChecks.Add(new NativeLayoutResult("dark", editor.DisplayName, issues.ToArray()));
            }

            SetEnabled(false);
            foreach (var (editor, view, original, _) in opened)
                _nativeChecks.Add(new NativeLayoutResult("dark", editor.DisplayName, CheckNativeVisual(view, original)));
            SetEnabled(true);
            for (var index = opened.Count - 1; index >= 0; index--)
            {
                var (editor, view, original, _) = opened[index];
                manager.SetEditorAsCurrent(editor);
                CaptureSurface.Pump();
                Close(editor);
                opened.RemoveAt(index);
                CaptureSurface.Pump();
                var check = _runtimeChecks[index];
                var issues = CheckNativeVisual(view, original);
                if (issues.Length != 0)
                    _runtimeChecks[index] = check with { Issues = [.. check.Issues, .. issues] };
            }
        }
        finally
        {
            foreach (var entry in opened)
                Close(entry.Editor);
        }

        void Add(IEditorInterface editor, string viewName, string name)
        {
            CaptureSurface.Pump();
            var view = VisibleView(viewName);
            opened.Add((editor, view, OriginalPanel(view, name), (FrameworkElement)view.Content));
        }

        void Close(IEditorInterface editor)
        {
            if (editor is ISaveableEditor saveable)
                saveable.HasUnsavedChanges = false;
            manager.CloseTool(editor);
        }
    }

    private static void PopulateVisualEditor(IEditorInterface editor, UserControl root, string name)
    {
        switch (name)
        {
            case "BmdEditor":
                EditorFixtures.Execute(editor, "AddPropCommand");
                EditorFixtures.Execute(editor, "AddSpotLightCommand");
                SelectTreeRow(root, item => item.DataContext?.GetType().Name == "PointLightInfoViewModel");
                break;
            case "CscEditor":
                EditorFixtures.Execute(editor, "AddModelCommand");
                EditorFixtures.Execute(editor, "AddCameraCommand");
                SelectTreeRow(root, item => Property(item.DataContext, "IsCamera") is true);
                break;
            case "VfxEditor":
                EditorFixtures.Execute(editor, "LoadModelCommand");
                SelectTreeRow(root, item => Property(item.DataContext, "Kind")?.ToString() == "Emitter");
                var keys = CaptureSurface.Elements(root).OfType<ListBox>().Single(list =>
                    BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "Keys");
                keys.SetCurrentValue(Selector.SelectedIndexProperty, 0);
                var playback = CaptureSurface.Elements(root).OfType<ToggleButton>().Single(item =>
                    BindingOperations.GetBinding(item, ToggleButton.IsCheckedProperty)?.Path.Path == "IsPlaying");
                playback.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
                break;
            case "TwuiEditor":
                SelectTreeRow(root, item => Equals(Property(item.DataContext, "Name"), "button_info"));
                var componentManager = Property(editor, "ComponentManager")!;
                var component = Property(componentManager, "SelectedComponent")!;
                var property = componentManager.GetType().GetProperty("SelectedComponentViewModel")!;
                // This host revision declares prototype field values without creating the component form model.
                var fields = Activator.CreateInstance(property.PropertyType, component)!;
                fields.GetType().GetProperty("TestString")!.SetValue(fields, "button_info");
                property.SetValue(componentManager, fields);
                break;
        }
    }

    private static object? Property(object? target, string name) => target?.GetType().GetProperty(name)?.GetValue(target);

    private static void SelectTreeRow(UserControl root, Func<TreeViewItem, bool> match)
    {
        CaptureSurface.Pump();
        var tree = CaptureSurface.Elements(root).OfType<TreeView>().First(control => control.IsVisible);
        var item = CaptureSurface.Elements(tree).OfType<TreeViewItem>().First(row => row.IsVisible && match(row));
        item.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
        CaptureSurface.Pump();
    }

    private static Canvas Porthole(UserControl root) =>
        CaptureSurface.Elements(root).OfType<Canvas>().Single(canvas => canvas.Width == 242 && canvas.Height == 258);

    private void CheckVisualEditor(string themeName, string name, IEditorInterface editor, UserControl root,
        Canvas? porthole, DependencyObject? overlayParent)
    {
        var problems = new List<string>();
        if (name == "BmdEditor")
            SelectTreeRow(root, item => item.DataContext?.GetType().Name == "PointLightInfoViewModel");
        if (name == "VfxEditor")
        {
            var keyList = CaptureSurface.Elements(root).OfType<ListBox>().FirstOrDefault(list =>
                BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "Keys");
            keyList?.SetCurrentValue(Selector.SelectedIndexProperty, 0);
            CaptureSurface.Pump();
        }
        var workspace = Named<Border>(root, "AppearanceVisualWorkspace");
        var accent = Named<Border>(_main, "AppearanceWorkspaceAccentFrame");
        var nodes = CaptureSurface.Elements(root).ToArray();
        var splitters = nodes.OfType<GridSplitter>().Where(split => split.Name == "AppearanceVisualGutter").ToArray();
        var requiredGutters = name == "TexturePreview" ? 1 : name == "CscEditor" ? 3 : 2;
        if (splitters.Length != requiredGutters || splitters.Any(split =>
            Math.Abs((split.ResizeDirection == GridResizeDirection.Rows ? split.ActualHeight : split.ActualWidth) - 7) > 0.5 ||
            split.Template.FindName("DividerLine", split) != null))
            problems.Add("The editor must keep 7 DIP invisible horizontal and vertical gutters.");
        if (workspace.CornerRadius != new CornerRadius(8) || workspace.BorderThickness != new Thickness(0) ||
            accent.BorderThickness != new Thickness(1) || !Equals(accent.BorderBrush, root.FindResource("Appearance.Focus")))
            problems.Add("The workspace is missing its 8 DIP corners or 1 DIP accent frame.");
        var accentBounds = BoundsInMain(accent);
        var tab = SelectedVisualTab();
        var tabBounds = BoundsInMain(tab);
        var pixel = 1 / VisualTreeHelper.GetDpi(accent).DpiScaleY;
        // The selected tab's native negative bottom margin overlaps the 1 DIP frame.
        if (tabBounds.Bottom < accentBounds.Top - pixel || tabBounds.Bottom > accentBounds.Top + 1 + pixel ||
            (tabBounds.Left < accentBounds.Right && tabBounds.Right > accentBounds.Left
                ? accent.Clip is not GeometryGroup cutout || cutout.Children[1].Bounds.IsEmpty
                : !CaptureSurface.Elements(_main).Any(item => item.Name == "AppearanceWorkspaceTabConnector" && item.IsVisible)))
            problems.Add($"The active tab does not open into the workspace accent frame (tab {tabBounds}, frame {accentBounds}, clip {accent.Clip}).");
        if (name != "VfxEditor")
        {
            var right = splitters.Where(item => item.ResizeDirection == GridResizeDirection.Columns).Last();
            if (Math.Abs(accentBounds.Right - BoundsInMain(right).Left) > 1)
                problems.Add("The accent frame did not stop at the right gutter.");
        }
        if (name == "CscEditor" && splitters.Single(item => item.ResizeDirection == GridResizeDirection.Rows &&
            BoundsInMain(item).Width > workspace.ActualWidth) is { } bottom &&
            Math.Abs(accentBounds.Bottom - BoundsInMain(bottom).Top) > 1)
            problems.Add("The CSC workspace accent extends past the timeline gutter.");
        if (name is "BmdEditor" or "CscEditor" or "VfxEditor")
        {
            var sidebar = nodes.OfType<Border>().SingleOrDefault(item => item.Name == "AppearanceVisualSidebar");
            if (name != "VfxEditor" && (sidebar == null || sidebar.CornerRadius != new CornerRadius(8) ||
                !Equals(sidebar.BorderBrush, root.FindResource("Appearance.Border")) ||
                CaptureSurface.Elements(sidebar).Count(item => item.Name == "AppearanceVisualSectionHeader" && item.ActualHeight == 28) != 2))
                problems.Add("The tree and details do not share one rounded sidebar with two 28 DIP headers.");
        }
        if (name != "TwuiEditor")
            CheckToolBand(workspace, name, problems);
        if (name is "BmdEditor" or "CscEditor")
            CheckSceneRail(workspace, name == "CscEditor", problems);
        if (nodes.OfType<Button>().Where(button => BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path
                .StartsWith("Gizmo", StringComparison.Ordinal) == true).Any(button => button.Content is not MaterialIcon))
            problems.Add("A legacy bitmap gizmo remains.");
        if (name != "TexturePreview")
        {
            var tree = nodes.OfType<TreeView>().First(item => item.IsVisible);
            if (tree.ItemContainerStyle?.BasedOn == null || !CaptureSurface.Elements(tree).OfType<Border>().Any(border =>
                    border.Name == "SelectionPill" && border.IsVisible && border.BorderThickness == new Thickness(0)))
                problems.Add($"The selected native tree item has no rounded themed selection and accent pill (selected: {tree.SelectedItem?.GetType().Name}).");
            var toggle = CaptureSurface.Elements(tree).OfType<ToggleButton>().FirstOrDefault(item => item.Name == "VisualTreeToggle");
            if (toggle == null || (VisualTreeHelper.GetParent(toggle) as Grid)?.ColumnDefinitions[0].Width != new GridLength(19))
                problems.Add("The tree does not use the shared 19 DIP expansion column.");
        }
        switch (name)
        {
            case "BmdEditor":
                if (!nodes.OfType<TextBox>().Any(input => Equals(input.Tag, "R")) || !nodes.OfType<TextBox>().Any(input => Equals(input.Tag, "Z")))
                    problems.Add("The point light's RGB and XYZ editors did not materialize.");
                CheckFixedGutter(Named<ScrollViewer>(root, "AppearanceVisualDetailsScroll"), _main, problems);
                break;
            case "CscEditor":
                EditorFixtures.Execute(editor, "LookThroughCameraCommand");
                CaptureSurface.Pump();
                var viewport = BoundsInMain((FrameworkElement)((FrameworkElement)overlayParent!).Parent);
                var portholeBounds = BoundsInMain(porthole!);
                if (porthole == null || !ReferenceEquals(Porthole(root), porthole) || !ReferenceEquals(porthole.Parent, overlayParent) ||
                    !porthole.IsVisible || porthole.ActualWidth != 242 || porthole.ActualHeight != 258 ||
                    Math.Abs((portholeBounds.Left + portholeBounds.Right) / 2 - (viewport.Left + viewport.Right) / 2) > 0.5 ||
                    Math.Abs((portholeBounds.Top + portholeBounds.Bottom) / 2 - (viewport.Top + viewport.Bottom) / 2) > 0.5 ||
                    porthole.HorizontalAlignment != HorizontalAlignment.Center || porthole.VerticalAlignment != VerticalAlignment.Center ||
                    porthole.IsHitTestVisible || porthole.Children.OfType<Image>().ElementAt(1).Clip is not EllipseGeometry { RadiusX: 90, RadiusY: 90 })
                    problems.Add("Camera look-through did not preserve the centered native 242 × 258 Porthole and live clip.");
                EditorFixtures.Execute(editor, "ResetViewCommand");
                CaptureSurface.Pump();
                if (porthole?.IsVisible != false)
                    problems.Add("The native reset command did not close the Porthole.");
                CheckCscHistory(editor, Named<ToolBar>(workspace, "AppearanceVisualToolBand"), problems);
                SelectTreeRow(root, item => Property(item.DataContext, "IsCamera") is true);
                var transport = Named<Border>(root, "AppearanceCscTimeline");
                if (CaptureSurface.Elements(transport).OfType<Button>().Count(button => button.Content is MaterialIcon) != 2)
                    problems.Add("The CSC timeline transport still uses native text buttons.");
                break;
            case "VfxEditor":
                foreach (var nameOfCard in new[] { "AppearanceVisualTreeCard", "AppearanceVfxInspector", "AppearanceVfxPreview" })
                {
                    var card = Named<Border>(root, nameOfCard);
                    if (!Equals(card.BorderBrush, root.FindResource("Appearance.Border")) ||
                        nameOfCard != "AppearanceVfxPreview" && card.Padding.Left < 5)
                        problems.Add($"{nameOfCard} needs a neutral border and inset content.");
                }
                var deck = Named<Border>(root, "AppearanceVfxPreviewDeck");
                var deckNodes = CaptureSurface.Elements(deck).ToArray();
                var curve = nodes.OfType<ListBox>().SingleOrDefault(list =>
                    BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "Keys");
                if (curve == null || curve.Items.Count < 2 || curve.ItemContainerStyle?.BasedOn == null ||
                    !CaptureSurface.Elements(curve).OfType<Border>().Any(item => item.Name == "AppearanceVisualListSelectionPill" && item.IsVisible))
                    problems.Add($"The populated native curve key rows are missing their themed selected state (keys: {curve?.Items.Count}, selected: {curve?.SelectedIndex}).");
                if (deckNodes.OfType<Slider>().Count() != 1 || deckNodes.OfType<Button>().Count(button =>
                    button.Content is MaterialIcon && button.ActualHeight is >= 26 and <= 28) != 4 ||
                    deckNodes.OfType<ToggleButton>().Count(item => item.Content is MaterialIcon) != 1)
                    problems.Add("The VFX deck must retain its scrubber, four scene actions and playback toggle.");
                break;
            case "TexturePreview":
                var scroll = Named<ScrollViewer>(root, "AppearanceTextureScroll");
                var channels = nodes.OfType<RadioButton>().Where(item => item.Name == "AppearanceTextureChannel").ToArray();
                var oldChannel = channels.FirstOrDefault(item => item.IsChecked == true);
                var originalImage = nodes.OfType<Image>().FirstOrDefault(item =>
                    BindingOperations.GetBinding(item, Image.SourceProperty)?.Path.Path == "ViewModel.ActiveImage.Value");
                var before = originalImage?.Source;
                if (channels.Length != 5 || channels.Any(item => !CaptureSurface.Elements(item).OfType<Image>().Any(thumbnail => thumbnail.Source != null)))
                    problems.Add("The five native texture channel images did not load.");
                else
                {
                    channels[4].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                    CaptureSurface.Pump();
                    if (originalImage?.Source == null || ReferenceEquals(before, originalImage.Source) ||
                        !CaptureSurface.Elements(channels[4]).Any(node => node.Name == "ChannelPill" && node.IsVisible))
                        problems.Add("The alpha channel selection did not update the original preview.");
                    oldChannel?.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                }
                CheckFixedGutter(scroll, _main, problems);
                break;
            case "TwuiEditor":
                var hierarchy = Named<Border>(root, "AppearanceTwuiHierarchy");
                var component = Named<Border>(root, "AppearanceTwuiComponent");
                var attributes = CaptureSurface.Elements(component).OfType<AutoAeAttribute>().ToArray();
                if (hierarchy.ActualWidth < 220 || component.ActualWidth < 280 || attributes.Length != 4 ||
                    attributes.Any(field => BoundsInMain(field).Right > BoundsInMain(component).Right - 7) ||
                    CaptureSurface.Elements(component).OfType<TextBox>().Count(input => input.IsVisible && input.ActualWidth >= 28) != 4)
                    problems.Add("The native TWUI field controls did not fit in the component card.");
                if (!CaptureSurface.Elements(hierarchy).OfType<CheckBox>().Any(check => check.Content == null && check.Margin.Right == 6))
                    problems.Add("The TWUI hierarchy checkbox and node name do not have a 6 DIP gap.");
                break;
        }
        _runtimeChecks.Add(new NativeLayoutResult(themeName, name, problems.ToArray()));
    }

    private static string? CommandPath(ButtonBase button) =>
        BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path;

    private static void CheckCscHistory(IEditorInterface editor, ToolBar band, List<string> problems)
    {
        Button Find(string enabled) => band.Items.OfType<Button>().Single(button =>
            CommandPath(button) == null && BindingOperations.GetBinding(button, UIElement.IsEnabledProperty)?.Path.Path == enabled);
        var undo = Find("CanUndo");
        var redo = Find("CanRedo");
        var before = CountElements();
        undo.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, undo));
        CaptureSurface.Pump();
        var undone = CountElements();
        redo.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, redo));
        CaptureSurface.Pump();
        if (undone != before - 1 || CountElements() != before)
            problems.Add("CSC's Click-bound Undo and Redo failed to remove and restore the most recent element.");

        int CountElements() => Count(Property(editor, "RootElements"));
        static int Count(object? items) => items is System.Collections.IEnumerable elements
            ? elements.Cast<object>().Sum(item => 1 + Count(Property(item, "Children"))) : 0;
    }

    private void CheckToolBand(Border workspace, string name, List<string> problems)
    {
        var band = Named<ToolBar>(workspace, "AppearanceVisualToolBand");
        var line = Named<Border>(workspace, "AppearanceVisualToolDivider");
        var slot = band.Template.FindName("OverflowSlot", band) as FrameworkElement;
        if (band.BorderThickness != new Thickness(0) || band.Padding != new Thickness(6, 2, 4, 2) ||
            band.Template.FindName("OverflowButton", band) != null || slot == null ||
            slot.IsVisible != band.HasOverflowItems || line.Height != 1 ||
            !Equals(line.Background, workspace.FindResource("Appearance.Divider")))
            problems.Add("The workspace toolbar does not use the borderless Kitbasher ToolBand and divider.");
        MaterialIconKind[] expected = name switch
        {
            "BmdEditor" => [MaterialIconKind.FilePlusOutline, MaterialIconKind.FolderOpenOutline, MaterialIconKind.Refresh,
                MaterialIconKind.ContentSaveOutline, MaterialIconKind.FileExportOutline, MaterialIconKind.UndoVariant,
                MaterialIconKind.RedoVariant, MaterialIconKind.DeleteOutline],
            "CscEditor" => [MaterialIconKind.FilePlusOutline, MaterialIconKind.FolderOpenOutline, MaterialIconKind.ContentSaveOutline,
                MaterialIconKind.UndoVariant, MaterialIconKind.RedoVariant, MaterialIconKind.DeleteOutline],
            "VfxEditor" => [MaterialIconKind.FilePlusOutline, MaterialIconKind.FolderOpenOutline, MaterialIconKind.ContentSaveOutline,
                MaterialIconKind.ContentSaveEditOutline, MaterialIconKind.UndoVariant, MaterialIconKind.RedoVariant],
            _ => [MaterialIconKind.FolderOpenOutline],
        };
        CheckToolButtons(band, 28, expected, problems);
        if (name is "BmdEditor" or "CscEditor")
        {
            var menu = band.Items.OfType<Menu>().Single();
            var add = menu.Items.OfType<MenuItem>().Single();
            if (add is not { Header: "添加", Role: MenuItemRole.TopLevelHeader, Background: SolidColorBrush { Color.A: 0 } } ||
                add.Resources.Contains(typeof(MenuItem)) || add.Items.Count == 0 ||
                add.Items.OfType<MenuItem>().Any(item => !BindingOperations.IsDataBound(item, MenuItem.CommandProperty)))
                problems.Add("The Add menu header or implicit submenu style is not themed.");
            // Native menu capture closes immediately on this non-activating test window.
            // Inspect the actual popup instance and its opening binding without taking desktop focus.
            var expectedFlyout = ((SolidColorBrush)workspace.FindResource("Appearance.Surface.Flyout")).Color;
            if (add.Template.FindName("PART_Popup", add) is not Popup
                {
                    Placement: PlacementMode.Bottom,
                    Child: Border { Name: "SubMenuBorder", Background: SolidColorBrush fill },
                } popup || fill.Color != expectedFlyout ||
                BindingOperations.GetBinding(popup, Popup.IsOpenProperty)?.Path.Path != nameof(MenuItem.IsSubmenuOpen))
                problems.Add("The Add dropdown lost its native menu opening binding.");
            var open = OpenOffscreenMenu(add);
            try
            {
                var actions = add.Items.OfType<MenuItem>().ToArray();
                var realized = CaptureSurface.Elements(open.Child).OfType<MenuItem>().ToArray();
                foreach (var action in actions)
                {
                    if (!realized.Contains(action) || !action.IsVisible ||
                        action.Template.FindName("AppearanceMenuRow", action) is not Border { Padding: { Left: 8, Right: 8 } })
                        problems.Add($"The Add dropdown did not realize the shared compact template for {action.Header}.");
                }
            }
            finally
            {
                CloseOffscreenMenu(open);
            }
        }
        if (name == "VfxEditor" && band.Items.Cast<object>().TakeLast(4).ToArray() is not
            [Separator, TextBlock { Text: "画质", VerticalAlignment: VerticalAlignment.Center },
            ComboBox { VerticalAlignment: VerticalAlignment.Center }, CheckBox { VerticalAlignment: VerticalAlignment.Center }])
            problems.Add("VFX quality controls are missing the separator or centered native controls.");
    }

    private void CheckSceneRail(Border workspace, bool cinematic, List<string> problems)
    {
        var rail = Named<ToolBarTray>(workspace, "AppearanceVisualToolRail");
        var divider = Named<Border>(workspace, "AppearanceVisualToolRailDivider");
        var band = rail.ToolBars.Single();
        var stage = (Grid)rail.Parent;
        var viewport = stage.Children.OfType<FrameworkElement>().Single(item => Grid.GetColumn(item) == 1);
        if (rail.ActualWidth != 39 || !rail.IsLocked || band.Orientation != Orientation.Vertical || divider.ActualWidth != 1 ||
            Math.Abs(BoundsInMain(divider).Right - BoundsInMain(viewport).Left) > 0.1 ||
            !Equals(divider.Background, workspace.FindResource("Appearance.Divider")))
            problems.Add("The 39 DIP vertical rail and divider are not flush with the viewport.");
        MaterialIconKind[] expected = [MaterialIconKind.CursorDefaultOutline, MaterialIconKind.ArrowAll,
            MaterialIconKind.RotateOrbit, MaterialIconKind.ArrowExpand];
        if (cinematic)
        {
            expected = [.. expected, MaterialIconKind.Crosshairs, MaterialIconKind.CameraOutline, MaterialIconKind.Restore];
            if (band.Items[4] is not Separator separator || separator.Template.LoadContent() is not Border { Width: 18, Height: 1 })
                problems.Add("The CSC camera actions need a horizontal divider after the four gizmos.");
        }
        CheckToolButtons(band, 30, expected, problems);
    }

    private static void CheckToolButtons(ToolBar band, double width, MaterialIconKind[] expected, List<string> problems)
    {
        var buttons = band.Items.OfType<Button>().ToArray();
        if (!buttons.Select(button => (button.Content as MaterialIcon)?.Kind).SequenceEqual(expected.Cast<MaterialIconKind?>()) ||
            buttons.Any(button => button.Width != width || button.Height != 28 || button.BorderThickness != new Thickness(0) ||
                button.Content is not MaterialIcon { Width: 17, Height: 17 } || string.IsNullOrEmpty(AutomationProperties.GetName(button)) ||
                button.ToolTip is not string { Length: > 0 } || button.Template.FindName("Chrome", button) is not Border ||
                button.Background is not SolidColorBrush { Color.A: 0 }))
            problems.Add($"{band.Name} does not have the ordered, accessible ghost buttons.");
        var disabled = buttons.FirstOrDefault(button => !button.IsEnabled);
        if (disabled != null && disabled.Template.FindName("Glyph", disabled) is not FrameworkElement { Opacity: 0.32 })
            problems.Add("A disabled toolbar glyph lacks the 0.32 opacity treatment.");
    }

    private Border SelectedVisualTab()
    {
        var tabs = (TabControl)_main.FindName("EditorsTabControl");
        var selected = (TabItem)tabs.ItemContainerGenerator.ContainerFromItem(tabs.SelectedItem);
        return (Border)selected.Template.FindName("WorkspaceTabFace", selected);
    }

    private static void CheckFixedGutter(ScrollViewer viewer, Window window, List<string> problems)
    {
        var width = viewer.ViewportWidth;
        var previous = window.Height;
        try
        {
            window.Height = 540;
            CaptureSurface.Pump();
            viewer.ScrollToEnd();
            CaptureSurface.Pump();
            if (viewer.ScrollableHeight <= 0 || viewer.VerticalOffset <= 0 || Math.Abs(viewer.ViewportWidth - width) > 0.1)
                problems.Add($"The fixed-gutter sidebar failed at 540 DIP height (width {width:0.0} to {viewer.ViewportWidth:0.0}).");
        }
        finally
        {
            window.Height = previous;
            viewer.ScrollToTop();
            CaptureSurface.Pump();
        }
    }

    private void CaptureVisualCloseups(string themeName, string name)
    {
        if (name == "TwuiEditor")
            return;
        var root = VisibleView(VisualEditors.Single(item => item.Case == name).View);
        var workspace = BoundsInMain(Named<Border>(root, "AppearanceVisualWorkspace"));
        var (label, width, height) = name switch
        {
            "BmdEditor" => ("BmdLeftRailAndToolbar", 470d, 275d),
            "CscEditor" => ("CscLeftRailAndToolbar", 470d, 310d),
            "VfxEditor" => ("VfxToolbarAndPanes", workspace.Width, 300d),
            _ => ("TextureToolbarAndSidebar", BoundsInMain(Named<Border>(root, "AppearanceVisualSidebar")).Right - workspace.Left, 365d),
        };
        var bounds = new Rect(workspace.Left, workspace.Top - 23, width, height);
        bounds.Inflate(2, 2);
        Save(label, bounds, themeName);

        if (name is not ("BmdEditor" or "VfxEditor"))
            return;
        var problem = new List<string>();
        var splitter = CaptureSurface.Elements(root).OfType<GridSplitter>().Single(item => item.Name == "AppearanceVisualGutter" &&
            item.ResizeDirection == GridResizeDirection.Columns && Grid.GetColumn(item) == 1);
        var edges = CaptureSurface.Elements(_main).Where(item => item.IsVisible &&
            item.Name is "AppearanceSplitterLeftEdge" or "AppearanceSplitterRightEdge").ToArray();
        OffscreenInput.MoveTo(splitter);
        _main.UpdateLayout();
        var gutter = BoundsInMain(splitter);
        var corner = new Rect(gutter.Right - 12, gutter.Top - 8, 39, 41);
        CheckHighlight("Appearance.SplitterEdgeHover");
        if (name == "VfxEditor" && themeName == "dark")
            Save("SplitterCornerTaper-Hover", corner, themeName, magnification: 4);
        var draggingKey = (DependencyPropertyKey)typeof(Thumb)
            .GetField("IsDraggingPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        try
        {
            splitter.SetValue(draggingKey, true);
            _main.UpdateLayout();
            CheckHighlight("Appearance.Focus");
            if (name == "VfxEditor")
                Save("SplitterCornerTaper-Drag", corner, themeName, magnification: 4);
        }
        finally
        {
            splitter.SetValue(draggingKey, false);
            OffscreenInput.MoveTo((TabControl)_main.FindName("EditorsTabControl"));
        }
        _runtimeChecks.Add(new NativeLayoutResult(themeName, $"{name} tapered splitter edges", problem.ToArray()));

        void CheckHighlight(string token)
        {
            var fills = edges.SelectMany(edge => SplitterFills(edge).Select(drawing => (Edge: edge, Drawing: drawing))).ToArray();
            if (fills.Length != 2 || fills.Any(fill =>
                !UsesSplitterColor(fill.Drawing, root.FindResource(token)) ||
                PathGeometry.CreateFromGeometry(fill.Drawing.Geometry).Figures.Single() is not { IsClosed: true, IsFilled: true } figure ||
                figure.Segments.OfType<ArcSegment>().Count() != 4))
                problem.Add($"The splitter {token} highlight is missing two tapered, fading ends.");
            foreach (var (edge, drawing) in fills)
            {
                var rect = BoundsInMain(edge);
                var highlight = drawing.Geometry.Bounds;
                var x = edge.Name == "AppearanceSplitterLeftEdge" ? rect.Left + highlight.Left : rect.Left + highlight.Right;
                var limit = edge.Name == "AppearanceSplitterLeftEdge" ? gutter.Right : gutter.Left;
                if (Math.Abs(x - limit) > 1 || Math.Abs(highlight.Height - gutter.Height) > 2)
                    problem.Add($"The splitter {token} highlight is off the card edge at {x:0.0} DIP.");
            }
        }
    }
}
