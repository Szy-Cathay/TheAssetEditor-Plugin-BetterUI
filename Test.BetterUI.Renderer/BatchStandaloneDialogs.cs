using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Editors.Shared.Core.ImportExport.Exporting;
using Editors.Shared.Core.ImportExport.Importing;
using GameWorld.Core.Components;
using GameWorld.Core.SceneNodes;
using GameWorld.Core.Services.SceneSaving;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.PackFiles;
using Shared.Core.Settings;
using Shared.Core.ToolCreation;
using Shared.Ui.Common.Behaviors;
using Shared.Ui.Editors.BoneMapping;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static readonly (string Case, string Type, bool Extra)[] StandaloneDialogs =
    [
        ("SettingsWindow-General", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-Plugins", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SaveDialogWindow", "Editors.KitbasherEditor.ViewModels.SaveDialog.SaveDialogWindow", false),
        ("ImportWindow", "Editors.Shared.Core.ImportExport.Importing.ImportWindow", false),
        ("ExportWindow", "Editors.Shared.Core.ImportExport.Exporting.ExportWindow", false),
        ("MeshFitterWindow", "Editors.KitbasherEditor.ChildEditors.MeshFitter.MeshFitterWindow", false),
        ("ReRiggingWindow", "Editors.KitbasherEditor.ChildEditors.MeshFitter.ReRiggingWindow", false),
        ("BoneMappingWindow", "CommonControls.Editors.BoneMapping.View.BoneMappingWindow", false),
        ("PackFileBrowserWindow", "Shared.Ui.BaseDialogs.StandardDialog.PackFile.PackFileBrowserWindow", false),
        ("SavePackFileWindow", "Shared.Ui.BaseDialogs.StandardDialog.PackFile.SavePackFileWindow", false),
        ("TextInputWindow", "CommonControls.BaseDialogs.TextInputWindow", false),
        ("RetargetBoneMappingWindow", "Editors.AnimatioReTarget.Editor.BoneHandling.Presentation.BoneMappingWindow", true),
        ("NewPackFileWindow", "CommonControls.BaseDialogs.NewPackFileWindow", true),
        ("SelectionListWindow", "CommonControls.SelectionListDialog.SelectionListWindow", true),
        ("PhotoStudioWindow", "Editors.KitbasherEditor.ChildEditors.PhotoStudio.PhotoStudioWindow", true),
        ("PinToolWindow", "Editors.KitbasherEditor.ViewModels.PinTool.PinToolWindow", true),
        ("RenderSettingsWindow", "GameWorld.Core.Utility.RenderSettingsDialog.RenderSettingsWindow", true),
        ("NewMetaDataEntryWindow", "Editors.AnimationMeta.Presentation.View.NewMetaDataEntryWindow", true),
    ];

    private void RunDialogBatch(string themeName, EditorInfo[] editors, Type[] windows, string? filter, BindingTrace trace)
    {
        var crops = new Dictionary<string, List<BitmapSource>>();
        if (filter == null || filter == "AudioEditor-MenuOpen")
            CaptureAudioMenu(themeName, editors.Single(info => info.Id.Value == "Audio_Editor"), crops, filter, trace);
        if (filter == null || filter == "AnimationBatchExporter")
            CaptureBalancedExporter(themeName, editors.Single(info => info.Id.Value == "AnimationBatchExporter_Editor"), trace);

        var factory = new DialogCases(_services, _main, _plugin, _theme, _fixtures);
        foreach (var (name, typeName, extra) in StandaloneDialogs)
        {
            if (filter == null ? extra : filter == "CommonDialogs" ? !extra :
                name != filter && !(filter == "SettingsWindow" && name.StartsWith("SettingsWindow", StringComparison.Ordinal)))
                continue;

            var type = windows.Single(type => type.FullName == typeName);
            DialogLayoutSnapshot? baseline = null;
            Capture(themeName, name, type.FullName!, _ =>
            {
                DemandActiveTheme();
                var window = factory.Create(type, pluginsTab: name == "SettingsWindow-Plugins");
                PopulateDialog(window, name);
                baseline = new DialogLayoutSnapshot(window);
                return window;
            }, null, trace, inspect: window =>
            {
                var opened = CheckDialog(window, name);
                SetEnabled(false);
                var restore = baseline!.Verify(window).ToList();
                SetEnabled(true);
                opened.AddRange(CheckDialog(window, name).Select(issue => "Enable while open: " + issue));
                SetEnabled(false);
                restore.AddRange(baseline.Verify(window));
                SetEnabled(true);
                _runtimeChecks.Add(new NativeLayoutResult(themeName, name, opened.Distinct().ToArray()));
                _nativeChecks.Add(new NativeLayoutResult(themeName, name, restore.Distinct().ToArray()));

                if (filter == null && CloseupGroup(name) is { } group)
                {
                    if (!crops.TryGetValue(group, out var items))
                        crops[group] = items = [];
                    items.Add(CaptureSurface.TakeCloseup(window, CaptureSurface.Elements(window).ToArray(),
                        new Rect(0, 0, window.ActualWidth, window.ActualHeight)));
                }
            });
        }

        if (filter == null)
            foreach (var (key, images) in crops)
                ComposeDocumentDetail(themeName, key, images);

        static string? CloseupGroup(string name) => name switch
        {
            "SettingsWindow-General" or "SettingsWindow-Plugins" or "SaveDialogWindow" => "SettingsAndSaveDialog",
            "ImportWindow" or "ExportWindow" or "MeshFitterWindow" or "ReRiggingWindow" or "BoneMappingWindow" => "ImportExportAndBoneMapping",
            _ => null,
        };
    }

    private void CaptureAudioMenu(string themeName, EditorInfo info, Dictionary<string, List<BitmapSource>> crops,
        string? filter, BindingTrace trace)
    {
        const string name = "AudioEditor-MenuOpen";
        var manager = _services.GetRequiredService<IEditorManager>();
        IEditorInterface? editor = null;
        MenuItem? file = null;
        Popup? nativePopup = null;
        (FrameworkElement Element, Point Origin)? currentPopup = null;
        Capture(themeName, name, info.View.FullName!, _ =>
        {
            DemandActiveTheme();
            editor = manager.Create(info.Id);
            CaptureSurface.Pump();
            var view = VisibleView("AudioEditorView");
            var bar = CaptureSurface.Elements(view).OfType<Menu>().Single(menu => menu.Name == "AppearanceAudioMenuBar");
            file = bar.Items.OfType<MenuItem>().First();
            var commands = file.Items.OfType<MenuItem>().Select(item => (Item: item, item.Command, item.InputGestureText)).ToArray();

            // Inspect the same editor after disabling, before reopening its actual popup.
            SetEnabled(false);
            var restore = bar.Name == "AppearanceAudioMenuBar" || bar.Height == 32
                ? new List<string> { "The audio toolbar retained its themed name or height." } : [];
            if (commands.Any(item => item.Item.Command != item.Command || item.Item.InputGestureText != item.InputGestureText))
                restore.Add("The audio menu lost a native command or shortcut.");
            SetEnabled(true);
            _nativeChecks.Add(new NativeLayoutResult(themeName, name, restore.ToArray()));

            bar = CaptureSurface.Elements(VisibleView("AudioEditorView")).OfType<Menu>().Single(menu => menu.Name == "AppearanceAudioMenuBar");
            file = bar.Items.OfType<MenuItem>().First();
            nativePopup = OpenOffscreenMenu(file);
            var content = (FrameworkElement)nativePopup.Child;
            var origin = file.TranslatePoint(new Point(0, file.ActualHeight + nativePopup.VerticalOffset), _main);
            currentPopup = (content, origin);
            var problems = new List<string>();
            if (bar.ActualHeight != 32 || bar.Items.OfType<MenuItem>().Any(item => item.ActualHeight < 18 || item.ActualHeight >= 32))
                problems.Add("The audio menu does not have a centered 32 DIP band.");
            CheckCompactPopup(file, problems, expectDisabled: 5);
            CheckMainAndVisualPopupTemplates(problems);
            _runtimeChecks.Add(new NativeLayoutResult(themeName, name, problems.ToArray()));

            if (filter == null)
            {
                var top = bar.TranslatePoint(new Point(), _main);
                var popupArea = new Rect(Math.Max(0, origin.X - 7), top.Y, content.ActualWidth + 28,
                    origin.Y + content.ActualHeight - top.Y + 6);
                crops.Add("AudioMenuDropdown", [CaptureSurface.TakeCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                    popupArea, content, origin)]);
            }
            return _main;
        }, null, trace, expectedView: info.View, after: () =>
        {
            if (nativePopup != null)
                CloseOffscreenMenu(nativePopup);
            if (editor != null)
                manager.CloseTool(editor);
        }, popup: () => currentPopup);
    }

    private static Popup OpenOffscreenMenu(MenuItem menu)
    {
        menu.ApplyTemplate();
        if (menu.Template.FindName("PART_Popup", menu) is not Popup { Child: FrameworkElement content } popup ||
            BindingOperations.GetBinding(popup, Popup.IsOpenProperty)?.Path.Path != nameof(MenuItem.IsSubmenuOpen))
            throw new InvalidOperationException($"The {menu.Header} popup lost its native menu opening binding.");

        // The offscreen window cannot retain menu-mode capture. Keep the actual WPF
        // Popup open long enough to render its original items and templates.
        popup.SetCurrentValue(Popup.StaysOpenProperty, true);
        popup.SetCurrentValue(Popup.PlacementTargetProperty, menu);
        popup.SetBinding(Popup.IsOpenProperty, new Binding { Source = true, Mode = BindingMode.OneWay });
        CaptureSurface.Pump();
        if (popup.IsOpen && content.ActualWidth > 0)
            return popup;

        CloseOffscreenMenu(popup);
        throw new InvalidOperationException($"The {menu.Header} popup did not lay out.");
    }

    private static void CloseOffscreenMenu(Popup popup)
    {
        popup.IsOpen = false;
        BindingOperations.ClearBinding(popup, Popup.IsOpenProperty);
        popup.InvalidateProperty(Popup.StaysOpenProperty);
        popup.InvalidateProperty(Popup.PlacementTargetProperty);
    }

    private static void CheckCompactPopup(MenuItem menu, List<string> issues, int expectDisabled)
    {
        var entries = menu.Items.OfType<MenuItem>().ToArray();
        if (entries.Count(item => !item.IsEnabled) != expectDisabled)
            issues.Add("The audio menu fixture did not realize the expected disabled commands.");
        foreach (var item in entries)
        {
            if (item.Template.FindName("AppearanceMenuRow", item) is not Border { Padding: { Left: 8, Right: 8 } } row ||
                row.Child is not Grid layout || layout.ColumnDefinitions[0].ActualWidth > 20 ||
                item.Icon == null && !item.IsChecked && layout.ColumnDefinitions[0].ActualWidth != 0)
                issues.Add($"The empty glyph gutter or padding did not collapse for {item.Header}.");
            else if (!item.IsEnabled && (row.Background is not SolidColorBrush { Color.A: 0 } ||
                item.Background is not SolidColorBrush { Color.A: 0 } || layout.Opacity != 0.48))
                issues.Add($"The disabled item still has a painted background or unmuted content: {item.Header}.");
        }
    }

    private void CheckMainAndVisualPopupTemplates(List<string> issues)
    {
        var titleMenu = CaptureSurface.Elements(_main).OfType<Menu>().FirstOrDefault(menu => menu.Name == "MainMenuBar");
        if (titleMenu?.Items.OfType<MenuItem>().FirstOrDefault() is not { } header)
        {
            issues.Add("MainWindow is missing its file menu.");
            return;
        }
        var popup = OpenOffscreenMenu(header);
        try
        {
            if (popup.Child is not Border { CornerRadius.TopLeft: > 0 } ||
                !CaptureSurface.Elements(popup.Child).OfType<Border>().Any(row => row.Name == "AppearanceMenuRow"))
                issues.Add("MainWindow still uses the native wide icon strip in its main popup.");
        }
        finally
        {
            CloseOffscreenMenu(popup);
        }

        // BMD and CSC use the same host role templates for children of their existing Add button.
        var resources = _main.TryFindResource("SubLevelMenuItem_SubmenuItem_ControlTemplate");
        if (resources is not ControlTemplate || !ReferenceEquals(resources, _main.TryFindResource("SubLevelMenuItem_SubmenuHeader_ControlTemplate")))
            issues.Add("Submenus do not share the compact role template.");
    }

    private void CaptureBalancedExporter(string themeName, EditorInfo info, BindingTrace trace)
    {
        const string name = "AnimationBatchExporter";
        var manager = _services.GetRequiredService<IEditorManager>();
        IEditorInterface? editor = null;
        Capture(themeName, name, info.View.FullName!, _ =>
        {
            DemandActiveTheme();
            editor = manager.Create(info.Id);
            CaptureSurface.Pump();
            var view = VisibleView("AnimationBatchExportView");
            _fixtures.LoadDocument(info, editor, name);
            CaptureSurface.Pump();
            VerifyDocument(themeName, name, editor, view, verifyInput: false);
            var original = ((Border)((Grid)view.Content).Children[0]).Child;
            SetEnabled(false);
            var snapshot = new NativeLayoutSnapshot(_main);
            var problems = new List<string>();
            if (!ReferenceEquals(view.Content, original) || NativeLayoutSnapshot.Logical(view).Any(item => item.Name == "AppearanceBatchExportActions"))
                problems.Add("The exporter did not restore its native panel and action positions.");
            SetEnabled(true);
            SetEnabled(false);
            problems.AddRange(snapshot.Check(_main));
            SetEnabled(true);
            _nativeChecks.Add(new NativeLayoutResult(themeName, name, problems.ToArray()));
            return _main;
        }, null, trace, expectedView: info.View, after: () =>
        {
            if (editor != null)
                manager.CloseTool(editor);
        });
    }

    private static List<string> CheckDialog(Window window, string name)
    {
        var problems = new List<string>();
        var root = (FrameworkElement)window.Content;
        var nodes = CaptureSurface.Elements(root).Where(node => node.IsVisible).ToArray();
        if (root.Name != "AppearanceDialogClient" || root.Margin != new Thickness(14))
            problems.Add("The window did not receive its tracked client layout.");
        if (name is not ("RenderSettingsWindow" or "NewMetaDataEntryWindow") &&
            !nodes.OfType<Button>().Any(button => button.MinWidth >= 104 && button.BorderThickness == new Thickness(0) &&
                button.Height == 30 && button.Background is SolidColorBrush brush &&
                root.TryFindResource("Appearance.Focus") is SolidColorBrush accent && brush.Color == accent.Color))
            problems.Add("The visible primary action has no borderless accent.");
        if (name == "SettingsWindow-General" && nodes.OfType<Border>().Count(item => item.Name == "AppearanceSettingsSection") != 4)
            problems.Add("General settings did not materialize the four rounded sections.");
        if (name == "SettingsWindow-Plugins" && !nodes.OfType<DataGrid>().Any(table => table.Items.Count > 0 &&
            table.Parent is Border { Name: "AppearanceSettingsPluginList" }))
            problems.Add("The actual installed plugin list did not appear inside its rounded card.");
        if (name is "SettingsWindow-General" or "SettingsWindow-Plugins")
        {
            var tabs = nodes.OfType<TabControl>().Single();
            if (tabs.Template.FindName("AppearanceInspectorTabScroll", tabs) is not ScrollViewer ||
                tabs.Items.OfType<TabItem>().Any(item => item.Template.FindName("Face", item) is not Border { CornerRadius.TopLeft: 4 }))
                problems.Add("Settings tabs do not use the horizontal inspector header style.");
        }
        if (name == "SaveDialogWindow" && (!nodes.OfType<DataGrid>().Any(table => table.Items.Count >= 3) ||
            !nodes.OfType<Border>().Any(item => item.Name == "AppearanceSaveLodCard") ||
            nodes.OfType<Label>().Any(item => item.Content is string label && label.TrimEnd().EndsWith(':'))))
            problems.Add("The populated LOD table or trimmed save labels are missing.");
        if (name == "ImportWindow" && (!nodes.OfType<Expander>().Any(section => section.Template.FindName("ExpandSite", section) != null) ||
            !nodes.OfType<ComboBox>().Any(item => item.Items.Count > 0)))
            problems.Add("The importer selection or chevron settings section is missing.");
        if (name == "ExportWindow" && !nodes.OfType<ComboBox>().Any(item => item.Items.Count > 0))
            problems.Add("The export dialog does not show a native exporter.");
        if (name == "SelectionListWindow" && !nodes.OfType<TextBox>().Any(input =>
            input.Template.FindName("Watermark", input) is TextBlock { Text.Length: > 0 }))
            problems.Add("The selection dialog search does not show its themed native watermark.");
        if (name is "MeshFitterWindow" or "ReRiggingWindow" or "BoneMappingWindow" or "RetargetBoneMappingWindow")
        {
            var headers = nodes.OfType<Border>().Where(item => item.Name == "AppearanceBoneTreeHeading").ToArray();
            if (nodes.OfType<Border>().Count(item => item.Name == "AppearanceBoneTreeCard" && item.CornerRadius == new CornerRadius(8)) != 2 ||
                headers.Length != 2 || headers.Any(header => header.Height != 28 || header.BorderThickness.Bottom != 1 ||
                    CaptureSurface.Elements(header).OfType<TextBlock>().Any(text => text.TextDecorations?.Count > 0)) ||
                nodes.OfType<TreeViewItem>().Count() < 4)
                problems.Add("The populated bone trees did not receive two cards with plain 28 DIP headers.");
            if (WindowChrome.GetWindowChrome(window) == null && window.WindowStyle != WindowStyle.None)
                problems.Add("The bone dialog still uses a native Aero frame.");
        }
        return problems;
    }

    private void PopulateDialog(Window window, string name)
    {
        var packs = _services.GetRequiredService<IPackFileService>();
        if (window.DataContext is BoneMappingViewModel bones)
        {
            var mesh = Bone(0, "root", Bone(1, "pelvis", Bone(2, "spine_01", Bone(3, "spine_02"), Bone(4, "clavicle_l"), Bone(5, "clavicle_r"))));
            var target = Bone(0, "root", Bone(1, "pelvis", Bone(2, "spine_01", Bone(3, "spine_02"), Bone(4, "upperarm_l"), Bone(5, "upperarm_r"))));
            bones.Initialize(new RemappedAnimatedBoneConfiguration
            {
                MeshSkeletonName = "humanoid01", ParnetModelSkeletonName = "humanoid06",
                MeshBones = [mesh], ParentModelBones = [target],
            });
        }
        else if (window.DataContext is ImporterCoreViewModel importer)
        {
            var data = Path.GetFullPath(Path.Combine(hostBin, "../../../../Data"));
            var sample = Directory.EnumerateFiles(data, "*.png", SearchOption.AllDirectories).First();
            importer.Initialize(packs.GetEditablePack() ?? throw new InvalidOperationException("Missing editable QA pack."), "qa/textures", sample);
            var section = NativeLayoutSnapshot.Logical((FrameworkElement)window.Content).OfType<Expander>().Single();
            section.IsExpanded = true;
        }
        else if (window.DataContext is ExporterCoreViewModel exporter)
        {
            exporter.Initialize(_fixtures.TextureSample);
            exporter.SystemPath = Path.Combine(output, "forest_watch.png");
        }
        else if (name == "SaveDialogWindow")
        {
            var vm = window.DataContext;
            var scene = (SceneManager)vm.GetType().GetField("_sceneManager", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(vm)!;
            if (scene.GetNodeByName<MainEditableNode>(SpecialNodes.EditableModel) == null)
                scene.RootNode.AddObject(new MainEditableNode(SpecialNodes.EditableModel, null!, packs));
            var settings = new GeometrySaveSettings(_services.GetRequiredService<ApplicationSettingsService>())
            {
                OutputName = "variantmeshes/qa/forest_watch.rigid_model_v2",
                NumberOfLodsToGenerate = 4,
            };
            window.GetType().GetMethod("Initialize")!.Invoke(window, [settings]);
        }
        else if (name is "PackFileBrowserWindow" or "SavePackFileWindow")
        {
            if (name == "SavePackFileWindow")
                window.GetType().GetProperty("CurrentFileName")!.SetValue(window, "forest_watch.variantmeshdefinition");
        }
        else if (name == "TextInputWindow")
            ((TextBox)window.FindName("TextBoxItem")).Text = "forest_watch";

        static AnimatedBone Bone(int index, string title, params AnimatedBone[] children)
        {
            var bone = new AnimatedBone(index, title);
            bone.IsUsedByCurrentModel.Value = true;
            foreach (var child in children)
                bone.Children.Add(child);
            return bone;
        }
    }

    private sealed class DialogLayoutSnapshot
    {
        private readonly FrameworkElement _content;
        private readonly object _windowStyle;
        private readonly object _windowFrame;
        private readonly object _windowChrome;
        private readonly (FrameworkElement Element, DependencyObject? Parent, object[] Values, BindingBase?[] Bindings)[] _elements;
        private static readonly DependencyProperty[] Properties =
        [
            FrameworkElement.NameProperty, FrameworkElement.StyleProperty, FrameworkElement.MarginProperty,
            FrameworkElement.WidthProperty, FrameworkElement.HeightProperty, FrameworkElement.MinWidthProperty,
            FrameworkElement.HorizontalAlignmentProperty, Control.TemplateProperty, Control.BackgroundProperty,
            Control.BorderThicknessProperty, ContentControl.ContentProperty, ButtonBase.CommandProperty,
            TextBlock.TextDecorationsProperty, ItemsControl.ItemContainerStyleProperty, ItemsControl.ItemTemplateProperty,
        ];

        public DialogLayoutSnapshot(Window window)
        {
            _content = (FrameworkElement)window.Content;
            _windowStyle = window.ReadLocalValue(FrameworkElement.StyleProperty);
            _windowFrame = window.ReadLocalValue(Window.WindowStyleProperty);
            _windowChrome = window.ReadLocalValue(WindowChrome.WindowChromeProperty);
            _elements = NativeLayoutSnapshot.Logical(_content).Select(element =>
                (element, (DependencyObject?)LogicalTreeHelper.GetParent(element), Properties.Select(element.ReadLocalValue).ToArray(),
                    Properties.Select(property => (BindingBase?)BindingOperations.GetBindingBase(element, property)).ToArray())).ToArray();
        }

        public string[] Verify(Window window)
        {
            var problems = new List<string>();
            if (!ReferenceEquals(window.Content, _content))
                problems.Add("The native dialog client was replaced.");
            if (!Equals(_windowStyle, window.ReadLocalValue(FrameworkElement.StyleProperty)) ||
                !Equals(_windowFrame, window.ReadLocalValue(Window.WindowStyleProperty)) ||
                !Equals(_windowChrome, window.ReadLocalValue(WindowChrome.WindowChromeProperty)))
                problems.Add("The native window style or frame changed.");
            if (NativeLayoutSnapshot.Logical(_content).Any(element => element.Name.StartsWith("Appearance", StringComparison.Ordinal)))
                problems.Add("A themed card or marker remains in the native client.");
            foreach (var (element, parent, values, bindings) in _elements)
            {
                if (!ReferenceEquals(LogicalTreeHelper.GetParent(element), parent))
                    problems.Add($"The native parent of {element.GetType().Name}.{element.Name} changed.");
                for (var index = 0; index < Properties.Length; index++)
                {
                    var property = Properties[index];
                    var current = element.ReadLocalValue(property);
                    if (bindings[index] != BindingOperations.GetBindingBase(element, property) ||
                        bindings[index] == null && !Equals(values[index], current) &&
                        !IsNativeWatermark(element, property, values[index], current))
                        problems.Add($"The native {element.GetType().Name}.{property.Name} value or binding changed.");
                }
            }
            return problems.Distinct().ToArray();
        }

        private static bool IsNativeWatermark(FrameworkElement element, DependencyProperty property, object expected, object actual)
        {
            // The host creates a fresh background VisualBrush on every resize. Check its watermark content.
            return element is TextBox input && property == Control.BackgroundProperty &&
                TextBoxExtensions.GetWatermark(input) is { Length: > 0 } text &&
                expected is VisualBrush { Visual: Grid { Children: [Label original] } } &&
                actual is VisualBrush { Visual: Grid { Children: [Label restored] } } &&
                Equals(original.Content, text) && Equals(restored.Content, text) && Equals(original.Foreground, restored.Foreground);
        }
    }
}
