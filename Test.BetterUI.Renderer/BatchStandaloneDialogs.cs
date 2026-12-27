using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using AssetEditor.ViewModels;
using Editors.Shared.Core.ImportExport.Exporting;
using Editors.Shared.Core.ImportExport.Importing;
using GameWorld.Core.Components;
using GameWorld.Core.SceneNodes;
using Editors.KitbasherEditor.Services.SceneSaving;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.PackFiles;
using Shared.Core.Settings;
using Shared.Core.ToolCreation;
using Shared.Ui.Common.Behaviors;
using Editors.Shared.Core.Editors.BoneMapping;
using Shared.Ui.BaseDialogs.SelectionListDialog;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static readonly (string Case, string Type, bool Extra)[] StandaloneDialogs =
    [
        ("SettingsWindow-General", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-PackFiles", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-Viewport", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-Storage", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-Installed", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-Browse", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("SettingsWindow-BetterUI", "AssetEditor.Views.Settings.SettingsWindow", false),
        ("AboutWindow", "AssetEditor.Views.About.AboutWindow", false),
        ("SaveDialogWindow", "Editors.KitbasherEditor.ChildEditors.SaveDialog.SaveDialogWindow", false),
        ("ImportWindow", "Editors.Shared.Core.ImportExport.Importing.ImportWindow", false),
        ("ExportWindow", "Editors.Shared.Core.ImportExport.Exporting.ExportWindow", false),
        ("MeshFitterWindow", "Editors.KitbasherEditor.ChildEditors.MeshFitter.MeshFitterWindow", false),
        ("ReRiggingWindow", "Editors.KitbasherEditor.ChildEditors.ReRiggingTool.ReRiggingWindow", false),
        ("PackFileBrowserWindow", "Shared.Ui.BaseDialogs.StandardDialog.PackFile.PackFileBrowserWindow", false),
        ("SavePackFileWindow", "Shared.Ui.BaseDialogs.StandardDialog.PackFile.SavePackFileWindow", false),
        ("TextInputWindow", "Shared.Ui.BaseDialogs.TextInputWindow", false),
        ("RetargetBoneMappingWindow", "Editors.AnimatioReTarget.Editor.BoneHandling.Presentation.BoneMappingWindow", false),
        ("NewPackFileWindow", "Shared.Ui.BaseDialogs.NewPackFileWindow", true),
        ("SelectionListWindow", "Shared.Ui.BaseDialogs.SelectionListDialog.SelectionListWindow", true),
        ("PhotoStudioWindow", "Editors.KitbasherEditor.ChildEditors.PhotoStudio.PhotoStudioWindow", true),
        ("PinToolWindow", "Editors.KitbasherEditor.ChildEditors.PinTool.Presentation.PinToolWindow", true),
        ("RenderSettingsWindow", "Editors.Shared.Core.Common.RenderSettingsDialog.RenderSettingsWindow", true),
        ("NewMetaDataEntryWindow", "Editors.AnimationMeta.Presentation.View.NewMetaDataEntryWindow", true),
    ];

    private void RunDialogBatch(string themeName, EditorInfo[] editors, Type[] windows, string? filter, BindingTrace trace)
    {
        var crops = new Dictionary<string, List<BitmapSource>>();
        if (filter == null || filter == "AudioEditor-MenuOpen")
            CaptureAudioMenu(themeName, editors.Single(info => info.Id.Value == "Audio_Editor"), crops, filter, trace);
        if (filter == null || filter == "AnimationBatchExporter")
            CaptureBalancedExporter(themeName, editors.Single(info => info.Id.Value == "AnimationBatchExporter_Editor"), trace);

        var factory = new DialogCases(_services, _main, _fixtures);
        if (filter == "UtilityDialogs")
        {
            CaptureUtilityDialogs(themeName, windows, trace);
            return;
        }
        var audio = filter == "AudioDialogs";
        foreach (var (name, typeName, extra) in audio ? AudioDialogs : StandaloneDialogs)
        {
            if (filter == "KitbashTools" ? name is not ("ReRiggingWindow" or "MeshFitterWindow" or "SelectionListWindow" or "PhotoStudioWindow" or "PinToolWindow") :
                filter == null ? extra : filter == "CommonDialogs" ? !extra :
                !audio && name != filter && !(filter == "SettingsWindow" && name.StartsWith("SettingsWindow", StringComparison.Ordinal)))
                continue;

            var type = windows.Single(type => type.FullName == typeName);
            var page = name switch
            {
                "SettingsWindow-Installed" => SettingsPage.Installed,
                "SettingsWindow-PackFiles" => SettingsPage.PackFiles,
                "SettingsWindow-Viewport" => SettingsPage.Viewport,
                "SettingsWindow-Storage" => SettingsPage.Storage,
                "SettingsWindow-Browse" => SettingsPage.Browse,
                "SettingsWindow-BetterUI" => SettingsPage.BetterUI,
                _ => SettingsPage.General,
            };
            if (page is SettingsPage.PackFiles or SettingsPage.Viewport or SettingsPage.Storage &&
                (filter == null || typeof(AssetEditor.App).Assembly.GetName().Version < new Version(0, 81)))
                continue;
            DialogLayoutSnapshot? baseline = null;
            Capture(themeName, name, type.FullName!, _ =>
            {
                DemandActiveTheme();
                var window = factory.Create(type);
                if (audio)
                    PopulateAudioDialog(window);
                else
                    PopulateDialog(window, name);
                if (name == "SelectionListWindow" && filter == "KitbashTools")
                {
                    var picker = new SelectionListViewModel<string> { WindowTitle = "Select mesh to copy material from" };
                    foreach (var part in new[] { "body", "armour", "helmet", "boots", "belt", "gloves", "sword", "shield" })
                        picker.ItemList.Add(new() { DisplayName = $"brt_lord_{part} - @szy\\models\\brt_lord_{part}_base_colour.dds", ItemValue = part });
                    ((SelectionListWindow)window).SetDataContextAndFilterConfig(picker);
                }
                baseline = new DialogLayoutSnapshot(window);
                return window;
            }, null, trace, inspect: window =>
            {
                if (page != SettingsPage.General)
                {
                    DialogCases.SelectSettingsPage(window, page);
                    CaptureSurface.Pump();
                }
                var opened = CheckDialog(window, name);
                if (name is "PackFileBrowserWindow" or "SavePackFileWindow")
                    CaptureSurface.Save(window, CaptureSurface.Elements(window).ToArray(),
                        Path.Combine(output, "tree", themeName + "-" + name + ".png"));
                if (audio)
                    CheckAudioDialog(window, opened);
                if (filter == "KitbashTools")
                {
                    CheckToolDialog(window, name, opened);
                    if (name == "PinToolWindow")
                    {
                        var mode = CaptureSurface.Elements(window).OfType<ComboBox>().Single();
                        var original = mode.SelectedIndex;
                        mode.SetCurrentValue(Selector.SelectedIndexProperty, 1 - original);
                        CaptureSurface.Pump();
                        CheckToolDialog(window, name, opened);
                        if (CaptureSurface.Elements(window).OfType<ListView>().Count() != 2)
                            opened.Add("SkinWrap did not display both lists.");
                        SaveTool(name + "-SkinWrap");
                        mode.SetCurrentValue(Selector.SelectedIndexProperty, original);
                        CaptureSurface.Pump();
                    }
                    SaveTool(name);
                    void SaveTool(string key) => CaptureSurface.Save(window, CaptureSurface.Elements(window).ToArray(),
                        Path.Combine(output, "tools", themeName, key + ".png"));
                }
                if (filter == "SettingsWindow")
                    CaptureSurface.Save(window, CaptureSurface.Elements(window).ToArray(),
                        Path.Combine(output, "settings", themeName, name + ".png"));
                if (name == "SettingsWindow-General")
                    CheckSettingsNavigation(window, opened);
                if (page == SettingsPage.Browse)
                    CheckBrowseInteraction(window, opened);
                SetEnabled(false);
                var restore = baseline!.Verify(window).ToList();
                SetEnabled(true);
                opened.AddRange(CheckDialog(window, name).Select(issue => "Enable while open: " + issue));
                if (audio)
                    CheckAudioDialog(window, opened);
                if (filter == "KitbashTools")
                    CheckToolDialog(window, name, opened);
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

        if (filter is null or "SettingsWindow" or "SettingsWindow-BetterUI")
            CheckAppearanceSettings(factory, windows.Single(type => type.Name == "SettingsWindow"));

        if (filter == null)
            foreach (var (key, images) in crops)
                ComposeDocumentDetail(themeName, key, images);

        static string? CloseupGroup(string name) => name switch
        {
            "SettingsWindow-General" or "SettingsWindow-Installed" or "SettingsWindow-Browse" or "SaveDialogWindow" => "SettingsAndSaveDialog",
            "ImportWindow" or "ExportWindow" or "MeshFitterWindow" or "ReRiggingWindow" or "RetargetBoneMappingWindow" => "ImportExportAndBoneMapping",
            _ => null,
        };
    }

    private static void CheckSettingsNavigation(Window window, List<string> issues)
    {
        var tabs = DialogCases.SettingsTabs(window).Outer;
        var general = (ScrollViewer)tabs.SelectedContent;
        if (general.ViewportHeight - ((FrameworkElement)general.Content).DesiredSize.Height > 1)
            issues.Add("General has extra space above the footer.");
        var openingBounds = new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
        var tabSize = tabs.RenderSize;
        var actions = ((Grid)window.Content).Children.OfType<Button>()
            .Select(button => (Button: button, Position: button.TranslatePoint(default, window))).ToArray();
        var pages = tabs.Items.OfType<TabItem>().ToArray();
        foreach (var tab in pages.Skip(1).Append(pages[0]))
        {
            tabs.SelectedItem = tab;
            CaptureSurface.Pump();
            if (new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight) != openingBounds ||
                tabs.RenderSize != tabSize)
                issues.Add($"{tab.Header} changed the window bounds or tab area.");
            if (actions.Any(action => action.Button.TranslatePoint(default, window) != action.Position))
                issues.Add($"{tab.Header} moved the settings actions.");
        }
    }

    private void CheckAppearanceSettings(DialogCases factory, Type windowType)
    {
        var store = _services.GetRequiredService<ApplicationSettingsService>();
        if (store.AllowSettingsUpdate)
            throw new InvalidOperationException("The settings test requires file writes to be disabled.");
        var live = store.GetPluginSettings("better-ui", _settingsType);
        var original = store.CreatePluginSettingsCopy("better-ui", _settingsType);
        object Current() => _theme.GetType().GetProperty("Current")!.GetValue(_theme)!;

        Window Open()
        {
            _windowErrors.Clear();
            var window = factory.Create(windowType);
            CaptureSurface.ShowDialogOffscreen(window);
            DialogCases.SelectSettingsPage(window, SettingsPage.BetterUI);
            CaptureSurface.Pump();
            return window;
        }

        static T Control<T>(Window window, string name) where T : FrameworkElement =>
            CaptureSurface.Elements(window).OfType<T>().Single(node => node.IsVisible && node.Name == name);

        void Save(Window window)
        {
            var save = CaptureSurface.Elements(window).OfType<Button>().Single(button =>
                BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path == "SaveCommand");
            // Exercise both the host's Click handler and its command, in WPF's actual order.
            ((IInvokeProvider)new ButtonAutomationPeer(save)).Invoke();
            CaptureSurface.Pump();
            var confirmation = $"{_language.Get("SettingsWindow.SavedTitle")}: {_language.Get("SettingsWindow.RestartNeeded")}";
            if (window.IsVisible || !_windowErrors.SequenceEqual([confirmation]) || !Current().Equals(live))
                throw new InvalidOperationException($"The host Save command did not retain the appearance. {string.Join(", ", _windowErrors)}");
            var reloaded = new ApplicationSettingsService();
            reloaded.LoadFromJson(store.ToJson());
            if (!reloaded.GetPluginSettings("better-ui", _settingsType).Equals(live))
                throw new InvalidOperationException("BetterUI did not round-trip through the host settings JSON.");
        }

        var preview = Open();
        Control<Slider>(preview, "ScaleSlider").SetCurrentValue(RangeBase.ValueProperty, 125d);
        DialogCases.SelectSettingsPage(preview, SettingsPage.General);
        CaptureSurface.Pump();
        if (!original.Equals(live) || !Equals(_settingsType.GetProperty("FontScale")!.GetValue(Current()), 125))
            throw new InvalidOperationException("Switching tabs lost the preview or changed the live settings.");
        preview.Close();
        CaptureSurface.Pump();
        if (!original.Equals(Current()) || !original.Equals(live) || _windowErrors.Count != 0)
            throw new InvalidOperationException("Closing without saving did not restore the opening appearance.");

        var disable = Open();
        ((IInvokeProvider)new ButtonAutomationPeer(Control<Button>(disable, "RestoreNativeButton"))).Invoke();
        CaptureSurface.Pump();
        if (!original.Equals(live) || !Equals(_settingsType.GetProperty("Enabled")!.GetValue(Current()), false))
            throw new InvalidOperationException("Restoring the native UI did not preview the change.");
        Save(disable);

        var enable = Open();
        var toggle = Control<CheckBox>(enable, "EnabledToggle");
        if (toggle.IsChecked != false)
            throw new InvalidOperationException("Reopening settings lost the saved disabled state.");
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        CaptureSurface.Pump();
        Save(enable);
        if (!original.Equals(live))
            throw new InvalidOperationException("Re-enabling BetterUI changed its other settings.");
        DemandActiveTheme();
    }

    private void CheckBrowseInteraction(Window window, List<string> issues)
    {
        var (_, _, plugins) = DialogCases.SettingsTabs(window);
        var browsePage = (Grid)((TabItem)plugins.Items[1]).Content;
        var browser = (PluginBrowserViewModel)browsePage.DataContext;
        var nodes = NativeLayoutSnapshot.Logical((FrameworkElement)window.Content).ToArray();
        var search = nodes.OfType<TextBox>().Single(text =>
            BindingOperations.GetBinding(text, TextBox.TextProperty)?.Path.Path == "SearchText");
        var details = nodes.OfType<Border>().Single(border =>
            border.DataContext == browser && border.Child is ScrollViewer &&
            BindingOperations.GetBinding(border, UIElement.VisibilityProperty)?.Path.Path == "SelectedPlugin");
        var message = nodes.OfType<TextBlock>().Single(text =>
            BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path == "Message");
        var pendingList = nodes.OfType<ItemsControl>().Single(items =>
            BindingOperations.GetBinding(items, ItemsControl.ItemsSourceProperty)?.Path.Path == "Items");
        var pendingScroll = (ScrollViewer)pendingList.Parent;
        var changes = (PluginChangesViewModel)pendingList.DataContext;
        if (!browser.IsOpen || browser.Plugins.Count != 2 || browser.SelectedPlugin?.Plugin.Id != PluginBrowserFixture.AvailableId ||
            !changes.HasItems || !pendingList.IsVisible || pendingList.Items.Count != 1 ||
            pendingScroll.MaxHeight != 90 || pendingScroll.Template.FindName("PART_VerticalScrollBar", pendingScroll) is not ScrollBar ||
            !CaptureSurface.Elements(pendingList).OfType<Button>().Any(button => button.CommandParameter is PluginChangeItem { Id: PluginBrowserFixture.PendingId }))
            issues.Add("Browse did not show the fake directory and isolated pending actions.");

        search.SetCurrentValue(TextBox.TextProperty, "no fixture matches");
        CaptureSurface.Pump();
        if (browser.Plugins.Count != 0 || browser.SelectedPlugin != null || details.Visibility != Visibility.Collapsed)
            issues.Add("The search did not hide the empty selection and details.");
        search.SetCurrentValue(TextBox.TextProperty, "");
        CaptureSurface.Pump();

        try
        {
            _pluginBrowser.FailWithoutCache();
            Refresh();
            if (browser.Plugins.Count != 0 || string.IsNullOrWhiteSpace(browser.Message) ||
                message.Text != browser.Message || !message.IsVisible)
                issues.Add("Browse did not show the simulated load failure.");
        }
        finally
        {
            _pluginBrowser.RestoreDirectory();
            Refresh();
        }

        DialogCases.SelectSettingsPage(window, SettingsPage.Installed);
        CaptureSurface.Pump();
        issues.AddRange(CheckDialog(window, "SettingsWindow-Installed"));
        DialogCases.SelectSettingsPage(window, SettingsPage.General);
        CaptureSurface.Pump();
        issues.AddRange(CheckDialog(window, "SettingsWindow-General"));
        DialogCases.SelectSettingsPage(window, SettingsPage.Browse);
        CaptureSurface.Pump();
        issues.AddRange(CheckDialog(window, "SettingsWindow-Browse"));

        void Refresh()
        {
            var request = browser.RefreshCommand.ExecuteAsync(null);
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!request.IsCompleted && DateTime.UtcNow < deadline)
                CaptureSurface.Pump();
            if (!request.IsCompleted)
                throw new TimeoutException("The simulated Browse request did not complete.");
            request.GetAwaiter().GetResult();
            CaptureSurface.Pump();
        }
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

    private void CheckToolDialog(Window window, string name, List<string> issues)
    {
        var nodes = CaptureSurface.Elements(window).Where(n => n.IsVisible).ToArray();
        if (!nodes.Any(n => n.Name == "titlebar" && n.ActualHeight >= 30))
            issues.Add("Tool dialog lost its native caption and window controls.");
        foreach (var text in nodes.OfType<TextBlock>().Where(t => t.FontWeight != FontWeights.Normal && !string.IsNullOrWhiteSpace(t.Text)))
            issues.Add($"Unexpected {text.FontWeight} text: {text.Text}");
        var footer = nodes.OfType<Button>().Where(b => b.Height == 30 && b.MinWidth >= 104).ToArray();
        var expected = name switch { "SelectionListWindow" or "PhotoStudioWindow" => 3, "PinToolWindow" => 1, _ => 2 };
        if (footer.Length != expected || footer.Any(b => b.FontWeight != FontWeights.Normal || b.RenderSize != footer[0].RenderSize ||
            Math.Abs(b.TranslatePoint(default, window).Y - footer[0].TranslatePoint(default, window).Y) > 1))
            issues.Add("Tool dialog footer actions are missing or not aligned.");
        if (name is "MeshFitterWindow" or "ReRiggingWindow")
        {
            var trees = nodes.OfType<TreeView>().ToArray();
            if (trees.Length != 2 || Math.Abs(trees[0].TranslatePoint(default, window).Y - trees[1].TranslatePoint(default, window).Y) > 1)
                issues.Add("Bone trees do not start on the same line.");
            if (name == "MeshFitterWindow" && (nodes.OfType<Border>().Where(b => b.Name == "AppearanceFitParameters").ToArray()
                is not [{ Child: Grid { Children.Count: 2 } parameters }] ||
                CaptureSurface.Elements(parameters).OfType<TextBox>().Count() != 11 ||
                CaptureSurface.Elements(parameters).OfType<CheckBox>().Count() != 2 ||
                CaptureSurface.Elements(parameters).OfType<Button>().Count() != 2))
                issues.Add("All mesh transforms and both actions should share one card.");
        }
        if (name == "SelectionListWindow" && (window.Title != _language.Get("Appearance.Dialog.CopyMaterial") ||
            nodes.OfType<TextBox>().Single().ActualHeight != 30))
            issues.Add("Material picker title or filter layout is incorrect.");
        if (name == "PhotoStudioWindow" && (nodes.OfType<Separator>().Any() ||
            nodes.OfType<Border>().Count(b => b.Name == "AppearancePhotoSection") != 2))
            issues.Add("Camera and lighting should have two separate cards.");
        if (footer.Length > 0 && Math.Abs(window.ActualHeight - footer[0].TranslatePoint(new Point(0, 30), window).Y - 15) > 1)
            issues.Add($"Uneven footer inset: {window.ActualHeight - footer[0].TranslatePoint(new Point(0, 30), window).Y}.");
        if (name == "PinToolWindow")
        {
            var mode = nodes.OfType<ComboBox>().Single();
            if (nodes.OfType<GroupBox>().Count() != 2)
                issues.Add("Pin did not fit the active mode.");
            var popup = (Popup)mode.Template.FindName("PART_Popup", mode);
            var panel = (FrameworkElement)popup.Child;
            panel.Measure(new Size(mode.ActualWidth, 300));
            panel.Arrange(new Rect(panel.DesiredSize));
            panel.UpdateLayout();
            if (mode.ItemContainerGenerator.ContainerFromIndex(mode.SelectedIndex) is not ComboBoxItem item ||
                item.FontWeight != FontWeights.Normal)
                issues.Add("The selected transfer mode must use regular text.");
        }
    }

    private static List<string> CheckDialog(Window window, string name)
    {
        var problems = new List<string>();
        var root = (FrameworkElement)window.Content;
        var nodes = CaptureSurface.Elements(root).Where(node => node.IsVisible).ToArray();
        if (root.Name != "AppearanceDialogClient" || root.Margin != new Thickness(14))
            problems.Add("The window did not receive its tracked client layout.");
        if (name is not ("RenderSettingsWindow" or "NewMetaDataEntryWindow" or "AboutWindow") &&
            !nodes.OfType<Button>().Any(button => button.MinWidth >= 104 && button.BorderThickness == new Thickness(0) &&
                button.Height == 30 && button.Background is SolidColorBrush brush &&
                root.TryFindResource("Appearance.Focus") is SolidColorBrush accent && brush.Color == accent.Color))
            problems.Add("The visible primary action has no borderless accent.");
        if (name is "PackFileBrowserWindow" or "SavePackFileWindow")
            CheckPackDialog((Grid)root, problems);
        if (name.StartsWith("SettingsWindow-", StringComparison.Ordinal))
        {
            var (outerTabs, _, innerTabs) = DialogCases.SettingsTabs(window);
            var actions = ((Grid)root).Children.OfType<Button>().ToArray();
            var save = actions.Single(button => BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path == "SaveCommand");
            if (actions.Any(button => button.RenderSize != save.RenderSize || button.FontWeight != FontWeights.Normal ||
                    Math.Abs(button.TranslatePoint(default, root).Y - save.TranslatePoint(default, root).Y) > 1))
                problems.Add("Settings actions differ in size, baseline or weight.");
            if (nodes.OfType<TextBlock>().Any(text => text.FontWeight != FontWeights.Normal))
                problems.Add("Settings text is still bold.");
            if (name is "SettingsWindow-PackFiles" or "SettingsWindow-Viewport" or "SettingsWindow-Storage")
            {
                var cards = nodes.OfType<Border>().Where(item => item.Name == "AppearanceSettingsSection")
                    .OrderBy(card => card.TranslatePoint(default, root).Y).ToArray();
                if (cards.Length != (name == "SettingsWindow-PackFiles" ? 1 : 2) ||
                    cards.Any(card => card.CornerRadius != new CornerRadius(8) || card.Padding != new Thickness(10, 10, 10, 5)) ||
                    cards.Zip(cards.Skip(1)).Any(pair => Math.Abs(Gap(pair.First, pair.Second) - outerTabs.Padding.Top) > 1) ||
                    nodes.OfType<Separator>().Any())
                    problems.Add($"{name} does not match the General section layout.");
            }
            if (name == "SettingsWindow-General")
            {
                var general = (Grid)((ScrollViewer)((TabItem)outerTabs.Items[0]).Content).Content;
                var cards = general.Children.OfType<Border>().Where(item => item.Name == "AppearanceSettingsSection").OrderBy(Grid.GetRow).ToArray();
                if (general.RowDefinitions.Count == 0 || cards.Length != general.RowDefinitions.Count)
                    problems.Add("General settings did not materialize a rounded section for every row.");
                else
                {
                    var gap = outerTabs.Padding.Top;
                    if (cards.Zip(cards.Skip(1)).Any(pair => Math.Abs(Gap(pair.First, pair.Second) - gap) > 1))
                        problems.Add("General section gaps differ from the tab gap.");
                    var app = (Grid)cards[0].Child;
                    var labels = app.Children.OfType<TextBlock>().Where(label => Grid.GetRow(label) > 0).ToArray();
                    var steps = labels.Zip(labels.Skip(1), (a, b) => b.TranslatePoint(default, app).Y - a.TranslatePoint(default, app).Y).ToArray();
                    if (steps.Length > 0 && steps.Max() - steps.Min() > 1)
                        problems.Add("General field rows have uneven spacing.");
                }
            }
            if (!HasStyledTabs(outerTabs) || (innerTabs.IsVisible && !HasStyledTabs(innerTabs)))
                problems.Add("Settings tabs do not use the horizontal inspector header style.");
            if (name == "SettingsWindow-BetterUI")
            {
                if (!nodes.Any(node => node.Name == "AppearanceSettingsPluginNavigation") ||
                    !nodes.Any(node => node.Name == "AppearanceSettingsPluginPage"))
                    problems.Add("Plugin settings have no navigation or page card.");
                var navigation = nodes.OfType<ListBox>().FirstOrDefault(list => list.SelectedItem is PluginSettingsPageViewModel
                    { PluginId: "better-ui", Name: "BetterUI" });
                if (navigation == null)
                    problems.Add("BetterUI is missing from the host's plugin settings list.");
                else if (navigation.ItemContainerGenerator.ContainerFromIndex(navigation.SelectedIndex) is not ListBoxItem item ||
                    item.Template.FindName("Face", item) is not Border { Child: ContentPresenter, Background: SolidColorBrush fill } ||
                    item.TryFindResource("Appearance.Selected") is not SolidColorBrush selected || fill.Color != selected.Color)
                    problems.Add("Plugin navigation must show selection with the row background alone.");
                else if (item.Margin != new Thickness(0, 1, 0, 1))
                    problems.Add("Plugin navigation items need a small vertical gap.");
                foreach (var control in new[] { "EnabledToggle", "PresetPicker", "AccentPicker", "DensityPicker", "ScaleSlider", "RestoreNativeButton" })
                    if (!nodes.Any(node => node.Name == control && node.IsEnabled))
                        problems.Add($"Missing or disabled BetterUI control: {control}");
            }
        }
        if (name is "SettingsWindow-Installed" or "SettingsWindow-Browse")
        {
            var browse = name == "SettingsWindow-Browse";
            var card = browse ? "AppearanceSettingsBrowseList" : "AppearanceSettingsInstalledList";
            if (!nodes.OfType<DataGrid>().Any(table => table.Items.Count > 0 && table.Parent is Border border && border.Name == card))
                problems.Add("The visible plugin list did not appear inside its rounded card.");
            var rows = nodes.OfType<DataGridRow>().Where(row => row.IsVisible).OrderBy(row => row.GetIndex()).ToArray();
            if (rows.Length < 2 || rows.Zip(rows.Skip(1)).Any(pair => Math.Abs(Gap(pair.First, pair.Second) - 2) > 0.75))
                problems.Add("Adjacent plugin rows must have a 2 DIP gap.");
            if (!nodes.OfType<Border>().Any(border => border.CornerRadius.TopLeft == 8 && border.Child is ScrollViewer scroll &&
                scroll.Template.FindName("PART_VerticalScrollBar", scroll) is ScrollBar && scroll.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled))
                problems.Add("The selected plugin details did not have a rounded card and independent scrolling.");
            if (browse && !nodes.OfType<TextBox>().Any(input => input.Template.FindName("Chrome", input) is Border))
                problems.Add("The Browse search did not adopt the themed input chrome.");
            if (!browse && !nodes.OfType<CheckBox>().Any(check => check.Template?.FindName("Indicator", check) is Border))
                problems.Add("The installed plugin rows did not materialize themed checkboxes.");
        }
        if (name == "AboutWindow")
        {
            var actions = nodes.OfType<Button>().Where(button => button.Command != null || button.IsDefault).ToArray();
            if (actions.Length != 4 || actions.Any(button => !double.IsNaN(button.Height) || button.ActualHeight < button.MinHeight) ||
                !actions.Any(button => button.IsDefault && button.IsCancel &&
                    button.Template.FindName("AppearancePrimaryActionFace", button) is Border))
                problems.Add("About did not retain its three native commands and keyboard close action with scalable themed buttons.");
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
        if (name is "MeshFitterWindow" or "ReRiggingWindow" or "RetargetBoneMappingWindow")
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

        double Gap(FrameworkElement a, FrameworkElement b) =>
            b.TranslatePoint(default, root).Y - a.TranslatePoint(new Point(0, a.ActualHeight), root).Y;

        static bool HasStyledTabs(TabControl tabs) =>
            tabs.Template.FindName("AppearanceInspectorTabScroll", tabs) is ScrollViewer { Parent: DockPanel } &&
            tabs.Items.OfType<TabItem>().Where(item => item.IsVisible).All(item =>
                item.FontWeight == FontWeights.Normal && item.Template.FindName("Face", item) is Border { CornerRadius.TopLeft: 4 });
    }

    private void PopulateDialog(Window window, string name)
    {
        var packs = _services.GetRequiredService<IPackFileService>();
        if (window.DataContext is BoneMappingViewModel bones)
        {
            if (name == "MeshFitterWindow")
                bones.ShowTransformSection.Value = true;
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
