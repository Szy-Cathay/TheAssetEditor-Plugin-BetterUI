using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Material.Icons;
using Material.Icons.WPF;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Misc;
using Shared.Core.ToolCreation;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static readonly (string Id, string Case, string View)[] DocumentEditors =
    [
        ("XML_Editor", "TextEditor", "TextEditorView"),
        ("XML_Editor", "TextEditor-Twui", "TextEditorView"),
        ("AnimationPack_Editor", "AnimationPack", "AnimationPackView"),
        ("Meta_Editor", "MetaEditor", "MainEditorView"),
        ("Audio_Editor", "AudioEditor", "AudioEditorView"),
        ("AudioExplorer_Editor", "AudioExplorer", "AudioExplorerView"),
        ("XML_CampaginBin_Edtior", "CampaignAnimSet", "CampaignAnimationSetEditorView"),
        ("MusicProject_Editor", "MusicProject-Empty", "MusicProjectEditorView"),
        ("MusicProject_Editor", "MusicProject", "MusicProjectEditorView"),
        ("MusicDat_Editor", "MusicDat", "MusicDatEditorView"),
        ("AnimationBatchExporter_Editor", "AnimationBatchExporter", "AnimationBatchExportView"),
    ];

    private void RunDocumentBatch(string theme, EditorInfo[] editors, string? filter, BindingTrace trace)
    {
        var manager = _services.GetRequiredService<IEditorManager>();
        var details = new Dictionary<string, List<BitmapSource>>();
        if (filter == "AudioEditor")
            CaptureEmptyAudioEditor(theme, editors.Single(info => info.Id.Value == "Audio_Editor"), manager, trace);
        if (filter == "MusicProject")
            CaptureMusicCultures(theme, editors.Single(info => info.Id.Value == "MusicProject_Editor"), trace);
        if (filter == "MusicDat")
            CaptureMusicDat(theme, editors.Single(info => info.Id.Value == "MusicDat_Editor"), manager, trace);
        foreach (var (id, name, viewName) in DocumentEditors)
        {
            var info = editors.Single(item => item.Id.Value == id);
            IEditorInterface? editor = null;
            UserControl? root = null;
            Panel? native = null;
            Capture(theme, name, info.View.FullName!, _ =>
            {
                DemandActiveTheme();
                editor = manager.Create(info.Id);
                CaptureSurface.Pump();
                root = VisibleView(viewName);
                if (!ReferenceEquals(root.DataContext, editor) || root.Content is not Grid { Name: "AppearanceDocumentFrame" } frame)
                    throw new InvalidOperationException($"{name} did not adapt on the first layout while Appearance was enabled.");
                native = frame.Children[0] switch
                {
                    Border { Child: Panel panel } => panel,
                    Panel panel => panel,
                    _ => throw new InvalidOperationException($"Could not locate the native layout panel for {name}."),
                };
                if (name == "AnimationPack" && filter == name)
                    CheckEmptyAnimationPack(theme, root);
                if (name == "MetaEditor" && filter == name &&
                    !CaptureSurface.Elements(root).OfType<TextBlock>().Any(t => t.IsVisible &&
                        t.Text == _language.Get("Appearance.AnimationEditors.MetadataSelect")))
                    throw new InvalidOperationException("Missing empty metadata hint.");
                _fixtures.LoadDocument(info, editor, name);
                CaptureSurface.Pump();
                if (name is "AudioEditor" or "AudioExplorer")
                {
                    var waveform = CaptureSurface.Elements(root).OfType<Grid>().Single(item => item.Name == "AudioWaveformGrid");
                    var imageWidth = (int)waveform.ActualWidth;
                    if (name == "AudioExplorer")
                    {
                        // Simulate a previously cached WEM rendered at a smaller pane width.
                        imageWidth /= 2;
                        CaptureSurface.Elements(root).OfType<Expander>().Single().IsExpanded = true;
                        CaptureSurface.Pump();
                        var selected = CaptureSurface.Elements(root).OfType<TreeViewItem>().Single(item =>
                            CaptureSurface.Elements(item).OfType<TextBlock>().Any(t =>
                                t.DataContext == item.DataContext && t.Text == EditorFixtures.ExplorerSound));
                        selected.IsSelected = true;
                    }
                    _fixtures.SetDocumentWaveform(_services, editor, imageWidth);
                    CaptureSurface.Pump();
                }
                VerifyDocument(theme, name, editor, root, verifyInput: filter != null);
                if (name == "TextEditor")
                    VerifyStandaloneText(info, theme, filter == name);
                if (filter == null)
                    DocumentDetail(name, root, details);
                return _main;
            }, filter, trace, expectedView: info.View, after: () =>
            {
                if (editor == null)
                    return;
                try
                {
                    if (root != null && native != null)
                    {
                        if (name == "MusicProject-Empty" && filter == "MusicProject")
                        {
                            var command = CaptureSurface.Elements(root).OfType<Button>().Single(button =>
                                BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path == "NewCommand").Command;
                            command.Execute(null);
                            CaptureSurface.Pump();
                            var shown = CaptureSurface.Elements(root).Where(item => item.IsVisible).ToArray();
                            if (editor is not ISaveableEditor { HasUnsavedChanges: true } ||
                                !shown.OfType<TextBlock>().Any(t => t.Text == _language.Get("Appearance.Music.New")) ||
                                shown.Any(t => t.Name == "AppearanceMusicProjectEmpty" ||
                                    t is TextBlock text && text.Text == _language.Get("MusicProjectEditor.UnsavedChanges")))
                                throw new InvalidOperationException("New project lost its dirty state or has duplicate hints.");
                            var left = shown.Single(n => n.Name == "AppearanceMusicCultures");
                            var right = shown.Single(n => n.Name == "AppearanceMusicEventList");
                            if (Math.Abs(left.ActualHeight - right.ActualHeight) > 1)
                                throw new InvalidOperationException($"New project pane height mismatch: {left.ActualHeight}, {right.ActualHeight}.");
                            CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(),
                                Path.Combine(output, theme, "MusicProject-New.png"));
                        }
                        SetEnabled(false);
                        var issues = new List<string>();
                        if (name == "MusicDat" && !NativeLayoutSnapshot.Logical(root).OfType<TextBlock>().Any(t =>
                            t.GetBindingExpression(TextBlock.TextProperty)?.ParentBinding.Path.Path == "StatusText" &&
                            t.Text == "3 functions, 25 instructions"))
                            issues.Add("Disable did not restore AE's original music script statistics and binding.");
                        if (!ReferenceEquals(root.Content, native))
                            issues.Add("Disable failed to restore the original root content instance.");
                        if (NativeLayoutSnapshot.Logical(root).Any(item => item.Name.StartsWith("Appearance", StringComparison.Ordinal)))
                            issues.Add("Disable left a document editor element or a changed native name.");
                        var snapshot = new NativeLayoutSnapshot(_main);
                        var controls = NativeLayoutSnapshot.Logical(root).OfType<Control>().ToArray();
                        var properties = controls.Select(control =>
                            (Control: control, control.Template, control.Style, control.Width, control.Height, control.Margin)).ToArray();
                        var toolbars = controls.OfType<ToolBar>().ToDictionary(bar => bar, bar => bar.Items.Cast<object>().ToArray());
                        var buttons = controls.OfType<Button>().ToDictionary(button => button, button => (button.Content, button.ToolTip));
                        SetEnabled(true);
                        if (root.Content is not Grid { Name: "AppearanceDocumentFrame" })
                            issues.Add("The same view failed to adapt again after enabling.");
                        SetEnabled(false);
                        issues.AddRange(snapshot.Check(_main));
                        foreach (var (control, template, style, width, height, margin) in properties)
                            if (control.Template != template || control.Style != style || !control.Width.Equals(width) ||
                                !control.Height.Equals(height) || control.Margin != margin)
                                issues.Add($"Native metrics, style or template changed for {control.GetType().Name}.{control.Name}.");
                        if (toolbars.Any(pair => !pair.Value.SequenceEqual(pair.Key.Items.Cast<object>())))
                            issues.Add("Native toolbar items did not return to their original collection and order.");
                        if (buttons.Any(pair => !ReferenceEquals(pair.Value.Content, pair.Key.Content) || !Equals(pair.Value.ToolTip, pair.Key.ToolTip)))
                            issues.Add("A native button lost its content or tooltip.");
                        _nativeChecks.Add(new NativeLayoutResult(theme, name, issues.Distinct().ToArray()));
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
            if (theme == "dark" && name == "MetaEditor" && filter == name)
                foreach (var lang in new[] { "en", "fr" })
                {
                    _language.LoadLanguage(lang);
                    var localized = manager.Create(info.Id);
                    try
                    {
                        CaptureSurface.Pump();
                        _fixtures.LoadDocument(info, localized, name);
                        CaptureSurface.Pump();
                        CheckMetadataEditor(theme, VisibleView(viewName), lang);
                    }
                    finally
                    {
                        if (localized is ISaveableEditor saveable) saveable.HasUnsavedChanges = false;
                        manager.CloseTool(localized);
                        _language.LoadLanguage("cn");
                        CaptureSurface.Pump();
                    }
                }
        }
        if (filter == null)
            foreach (var (key, regions) in details)
                ComposeDocumentDetail(theme, key, regions);
    }

    private void VerifyDocument(string theme, string name, IEditorInterface editor, UserControl root, bool verifyInput)
    {
        var issues = new List<string>();
        var nodes = CaptureSurface.Elements(root).Where(item => item.IsVisible).ToArray();
        var logical = NativeLayoutSnapshot.Logical(root).ToArray();
        var mainNodes = CaptureSurface.Elements(_main).ToArray();
        var outer = mainNodes.OfType<Border>().Single(item => item.Name == "AppearanceWorkspaceCard");
        Require(outer.BorderThickness == new Thickness(1) && outer.ActualWidth > 0 && Grid.GetRowSpan(outer) == 2 &&
            Equals(outer.BorderBrush, _main.FindResource("Appearance.Border")) && outer.Clip == null,
            "The document and its tabs do not share a neutral workspace card.");
        Require(nodes.OfType<Border>().Where(item => item.CornerRadius == new CornerRadius(8)).Any(),
            "The editor has no bounded rounded card.");
        var expectsSplit = name is "AnimationPack" or "MetaEditor" or "AudioEditor" or "AudioExplorer" or "CampaignAnimSet" or "MusicProject" or "MusicDat";
        var gutters = nodes.OfType<GridSplitter>().Where(item => item.Name == "AppearanceDocumentGutter").ToArray();
        if (expectsSplit)
        {
            Require(gutters.Length > 0 && gutters.All(item => VisualTreeHelper.GetParent(item) is Grid tracks &&
                (item.ResizeDirection == GridResizeDirection.Columns
                    ? tracks.ColumnDefinitions[Grid.GetColumn(item)].ActualWidth
                    : tracks.RowDefinitions[Grid.GetRow(item)].ActualHeight) == 7 &&
                Equals(item.Background, Brushes.Transparent)), "The editor has no transparent 7 DIP gutter.");
            Require(nodes.Count(item => item.GetType().Name == "SplitterEdge") >= gutters.Length * 2,
                "The editor gutter does not use the shared edge highlight.");
        }

        var bands = logical.OfType<ToolBar>().Where(item => item.Name == "AppearanceDocumentToolBand").ToArray();
        if (name is "AnimationPack" or "AudioEditor")
        {
            var file = nodes.OfType<Menu>().Single().Items.OfType<MenuItem>().First();
            var (_, panel) = MeasureMenu(file);
            CheckMenuRows(file, panel);
            Require(file.Items.OfType<Separator>().Count() == 3 &&
                file.Items.OfType<MenuItem>().Count(m => m.Visibility == Visibility.Visible && m.Command != null) == 7,
                "The File menu must preserve all seven commands and hide only the three separators.");
            var bar = mainNodes.OfType<Menu>().Single(m => m.Name == "MainMenuBar");
            var help = bar.Items.OfType<MenuItem>().Single(m => m.Name == "HelpMenu");
            SaveMenuPair(panel, MeasureMenu(help).Content, new Point(panel.ActualWidth + 8, 0),
                Path.Combine(output, "menus", $"{theme}-{name}-FileAndHelp.png"));
        }
        if (name.StartsWith("TextEditor", StringComparison.Ordinal) || name is "CampaignAnimSet" or "MusicProject" or "MusicProject-Empty" or "MusicDat")
        {
            Require(bands.Length == 1 && !bands[0].HasOverflowItems, "Expected one modern toolbar with room for its commands.");
            var buttons = bands.SelectMany(item => item.Items.OfType<Button>()).ToArray();
            var icons = buttons.Where(item => item.Content is MaterialIcon).ToArray();
            Require(icons.Length > 0 && icons.All(item => item.Width == 28 && item.Height == 28 &&
                item.ToolTip is string && (item.IsVisible ? item.Command != null : Bound(item, ButtonBase.CommandProperty) != null) &&
                item.BorderThickness == new Thickness(0)),
                "A toolbar glyph lost its dimensions, command, tooltip or flat chrome.");
        }

        switch (name)
        {
            case "TextEditor":
            case "TextEditor-Twui":
                Require(nodes.Any(item => item.GetType().FullName == "ICSharpCode.AvalonEdit.TextEditor") &&
                    logical.OfType<ComboBox>().Single().Width == 144, "The native syntax editor or syntax picker is missing.");
                if (verifyInput)
                    CheckTextEditor(theme, name, _main, root);
                break;
            case "AnimationPack":
                var embedded = logical.OfType<UserControl>().Single(item => item.GetType().Name == "TextEditorView");
                CheckAnimationPack(theme, editor, root, embedded, verifyInput, issues);
                Require(embedded.Content is DockPanel && embedded.ActualWidth > 200 &&
                    logical.Count(item => item.Name == "AppearanceDocumentFrame") == 1,
                    "The embedded editor gained a duplicate workspace.");
                var filter = logical.OfType<TextBox>().Single(item => Bound(item, TextBox.TextProperty) == "AnimationPackItems.Filter");
                EditorFixtures.SetInvalidAnimationPackFilter(editor);
                CaptureSurface.Pump();
                var border = filter.Template.FindName("Chrome", filter) as Border;
                Require(border?.BorderThickness == new Thickness(1) &&
                    Equals((border.BorderBrush as SolidColorBrush)?.Color, (root.TryFindResource("Appearance.Danger") as SolidColorBrush)?.Color),
                    "The invalid regular expression has no danger outline.");
                filter.SetCurrentValue(TextBox.TextProperty, "");
                filter.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                CaptureSurface.Pump();
                Require(ReferenceEquals(filter.FocusVisualStyle, root.TryFindResource("AppearanceKeyboardFocusVisual")) &&
                    border?.BorderThickness == new Thickness(0), "The valid filter has an outline or lost its keyboard focus treatment.");
                // Run keyboard input in the focused AnimationPack test process. The combined
                // gallery also opens a standalone window, which changes the HWND focus scope.
                if (verifyInput)
                {
                    OffscreenInput.Click(filter);
                    CaptureSurface.Pump();
                    Require(filter.IsKeyboardFocusWithin && !OffscreenInput.HasFocusRing(filter),
                        "Pointer focus did not reach the filter without a focus ring.");
                    OffscreenInput.KeyPress(filter, Key.Tab);
                    CaptureSurface.Pump();
                    Require(Keyboard.FocusedElement is FrameworkElement focus && focus != filter && focus.IsDescendantOf(root) &&
                        OffscreenInput.HasFocusRing(focus), "Tab navigation did not show a keyboard-only focus ring.");
                }
                break;
            case "MetaEditor":
                var fields = nodes.OfType<DockPanel>().Where(item => item.Name == "AppearanceMetadataField").ToArray();
                Require(fields.Length >= 5 && fields.All(row => row.Children.OfType<Label>().Single().Width == 108 &&
                    !row.Children.OfType<Label>().Any(item => item.Content is ":" or "：")) &&
                    nodes.Any(item => item is TextBlock { Text: "X" }) && nodes.Any(item => item is TextBlock { Text: "Y" }) &&
                    nodes.Any(item => item is TextBlock { Text: "Z" }), "The populated META attribute fields do not use the accepted layouts.");
                if (verifyInput) CheckMetadataEditor(theme, root, "cn");
                break;
            case "AudioEditor":
            case "AudioExplorer":
                var progress = nodes.OfType<ProgressBar>().SingleOrDefault(item => item.Name == "AppearanceAudioProgress");
                var play = logical.OfType<Button>().Single(item => Bound(item, ButtonBase.CommandProperty) == "PlayPauseCommand");
                Require(progress is { Value: > 0.35 and < 0.41 } && play.Content is MaterialIcon { Kind: MaterialIconKind.Play },
                    "The audio transport lost its live position, playback glyph or native command.");
                var playing = play.DataContext.GetType().GetProperty("IsPlaying")!;
                var playCommand = play.Command;
                playing.SetValue(play.DataContext, true);
                CaptureSurface.Pump();
                Require(play.Content is MaterialIcon { Kind: MaterialIconKind.Pause } && ReferenceEquals(play.Command, playCommand),
                    "The transport does not switch to Pause with its original command.");
                playing.SetValue(play.DataContext, false);
                CaptureSurface.Pump();
                if (name == "AudioExplorer")
                {
                    var tree = logical.OfType<TreeView>().Single();
                    Require(tree.Items.Count > 0 && nodes.OfType<TreeViewItem>().Count() >= 3 && logical.OfType<Expander>().Count() == 1,
                        "The populated hierarchy or language options are missing.");
                    CheckAudioExplorer(theme, nodes, Require);
                }
                else
                {
                    Require(nodes.OfType<DataGrid>().Any() && nodes.OfType<TreeViewItem>().Count() >= 3,
                        "The loaded audio workspace did not show its explorer and edit table.");
                    CheckAudioEditor(root, loaded: true);
                }
                break;
            case "CampaignAnimSet":
                CheckCampaign(theme, root, verifyInput, issues);
                Require(bands.SelectMany(item => item.Items.OfType<Button>()).Count(item => item.Content is TextBlock { TextWrapping: TextWrapping.NoWrap }) == 2 &&
                    nodes.OfType<DataGrid>().Count() == 3 && nodes.OfType<DataGrid>().Any(item => item.Items.Count > 0),
                    "The populated campaign BIN did not show three global sections and two aligned workflow actions.");
                break;
            case "MusicProject":
                Require(nodes.OfType<DataGrid>().Count(item => item.Items.Count > 0) >= 2 &&
                    nodes.Any(item => item.Name == "AppearanceMusicEventDetails"), "The project cultures, event rows or event details are absent.");
                var tables = nodes.OfType<DataGrid>().Where(g => g.Items.Count > 0).ToArray();
                Require(tables.Select(g => g.TranslatePoint(default, root).Y).Distinct().Count() == 1 &&
                    nodes.OfType<Border>().Single(b => b.Name == "AppearanceMusicColumn").Background == null &&
                    !nodes.Any(n => n.Name == "AppearanceDocumentToolDivider"), "Music tables are misaligned or have redundant chrome.");
                Require(nodes.OfType<TextBlock>().Any(t => t.Text == string.Format(_language.Get("Appearance.Music.Count"), 3)) &&
                    nodes.OfType<TextBlock>().Any(t => t.Text.EndsWith("forest_watch.mproj") && DockPanel.GetDock(t) == Dock.Right) &&
                    !nodes.OfType<TextBlock>().Any(t => t.FontWeight >= FontWeights.SemiBold),
                    "Music status, project path or heading typography regressed.");
                break;
            case "MusicProject-Empty":
                Require(nodes.OfType<TextBlock>().Any(t => t.Name == "AppearanceMusicProjectEmpty" &&
                    t.Text == _language.Get("Appearance.Music.Empty") && t.VerticalAlignment == VerticalAlignment.Center &&
                    t.HorizontalAlignment == HorizontalAlignment.Center) &&
                    !nodes.Any(item => item.Name is "AppearanceMusicCultures" or "AppearanceDocumentToolDivider"),
                    "An empty music project should have one centered localized prompt without a toolbar divider.");
                break;
            case "MusicDat":
                Require(nodes.OfType<TextBlock>().Any(t => t.Text == string.Format(_language.Get("Appearance.MusicDat.Stats"), 3, 13)),
                    "Music script statistics must count decoded instructions, excluding operand words.");
                Require(nodes.OfType<DataGrid>().Count(item => item.Items.Count > 0) >= 2 &&
                    nodes.OfType<TextBox>().Any(item => item.IsReadOnly && item.Text.Contains("battle_start", StringComparison.Ordinal)),
                    "The music script lacks populated functions, symbols or decompilation.");
                var source = logical.OfType<TabControl>().Last();
                source.SelectedIndex = 1;
                CaptureSurface.Pump();
                Require(CaptureSurface.Elements(source).OfType<DataGrid>().Any(item => item.IsVisible && item.Items.Count > 0),
                    "Switching to the instructions tab did not show the decoded stream.");
                source.SelectedIndex = 0;
                CaptureSurface.Pump();
                break;
            case "AnimationBatchExporter":
                var card = nodes.OfType<Border>().Single(item => item.Name == "AppearanceBatchExportForm");
                var footer = nodes.OfType<Border>().Single(item => item.Name == "AppearanceBatchExportActions");
                var versions = logical.OfType<ComboBox>().Single();
                var packCheck = nodes.OfType<CheckBox>().First();
                var heading = nodes.OfType<TextBlock>().Single(t => t.Text == _language.Get("Appearance.BatchExport.Sources"));
                var format = nodes.OfType<TextBlock>().Single(t => t.Text == _language.Get("Appearance.BatchExport.Format"));
                Require(card.ActualWidth >= root.ActualWidth - 2 && card.ActualHeight > root.ActualHeight * 0.75 &&
                    footer.ActualWidth == card.ActualWidth && footer.Margin.Top == 8 &&
                    versions.ActualWidth is >= 96 and <= 112 && packCheck.IsChecked == true && packCheck.Margin.Right == 6,
                    "The populated export form is missing the full-height layout, compact format selector or checkbox gap.");
                Require(Math.Abs(heading.TranslatePoint(default, root).X - packCheck.TranslatePoint(default, root).X) <= 1 &&
                    Math.Abs(heading.TranslatePoint(default, root).X - format.TranslatePoint(default, root).X) <= 1,
                    "Pack heading, checkboxes and format label should share one left edge.");
                Require(nodes.OfType<TextBlock>().All(t => t.FontWeight == FontWeights.Normal) &&
                    nodes.OfType<Button>().Single().FontWeight == FontWeights.Normal &&
                    !nodes.Any(item => item.Name == "AppearanceVisualSectionHeader") &&
                    nodes.OfType<ListView>().Single().Background == Brushes.Transparent,
                    "Unexpected bold text, list background or group divider in the batch exporter.");
                if (verifyInput)
                    VerifyExportOptions(theme, root, versions, packCheck, issues);
                break;
        }
        _runtimeChecks.Add(new NativeLayoutResult(theme, name, issues.ToArray()));

        void Require(bool condition, string message)
        {
            if (!condition)
                issues.Add(message);
        }

        static string? Bound(DependencyObject element, DependencyProperty property) =>
            BindingOperations.GetBinding(element, property)?.Path.Path;
    }

    private void VerifyExportOptions(string theme, UserControl root, ComboBox versions, CheckBox check, List<string> issues)
    {
        var selection = versions.GetBindingExpression(Selector.SelectedItemProperty);
        var flag = check.GetBindingExpression(ToggleButton.IsCheckedProperty);
        if (selection?.ResolvedSource is not NotifyAttr<uint> format || flag?.ResolvedSource is not NotifyAttr<bool> source)
            throw new InvalidOperationException("Native format or pack selection binding was lost.");
        var initial = format.Value;
        var included = source.Value;
        try
        {
            check.SetCurrentValue(ToggleButton.IsCheckedProperty, !included);
            CaptureSurface.Pump();
            if (source.Value == included) issues.Add("Pack checkbox no longer updates its original source.");
            check.SetCurrentValue(ToggleButton.IsCheckedProperty, included);
            if (!versions.Items.Cast<uint>().SequenceEqual(new uint[] { 5, 6, 7, 8 }))
                issues.Add("Unexpected numeric animation versions.");
            foreach (var language in new[] { "cn", "en", "fr" })
            {
                if (language != "cn")
                {
                    SetEnabled(false);
                    if (versions.ItemStringFormat != null || !CaptureSurface.Elements(_main).OfType<TextBlock>().Any(t =>
                        ReferenceEquals(t.DataContext, root.DataContext) && t.Text == "Animation Batch Exporter"))
                        issues.Add("Native batch exporter title or numeric format was not restored.");
                    _language.LoadLanguage(language);
                    SetEnabled(true);
                }
                var lines = CaptureSurface.Elements(root).OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text).ToArray();
                string Label(string key) => _language.Get("Appearance.BatchExport." + key);
                if (!new[] { "Sources", "Format", "Apply", "Destination" }.All(key => lines.Contains(Label(key))) ||
                    !CaptureSurface.Elements(_main).OfType<TextBlock>().Any(t =>
                        ReferenceEquals(t.DataContext, root.DataContext) && t.Text == Label("Title")))
                    issues.Add($"Missing batch exporter labels for {language}.");
                foreach (var number in versions.Items.Cast<uint>().ToArray())
                {
                    versions.SetCurrentValue(Selector.SelectedItemProperty, number);
                    CaptureSurface.Pump();
                    var display = string.Format(Label("Version"), number);
                    if (format.Value != number || !CaptureSurface.Elements(versions).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == display))
                        issues.Add($"Incorrect display or bound value for {display} in {language}.");
                }
                CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(),
                    Path.Combine(output, theme, $"AnimationBatchExporter-{language}.png"));
            }
        }
        finally
        {
            format.Value = initial;
            source.Value = included;
            SetEnabled(false);
            _language.LoadLanguage("cn");
            SetEnabled(true);
        }
    }

    private void CaptureEmptyAudioEditor(string theme, EditorInfo info, IEditorManager manager, BindingTrace trace)
    {
        foreach (var language in new[] { "en", "fr", "cn" })
        {
            IEditorInterface? editor = null;
            Capture(theme, $"AudioEditor-Empty-{language}", info.View.FullName!, _ =>
            {
                _language.LoadLanguage(language);
                editor = manager.Create(info.Id);
                CaptureSurface.Pump();
                var root = VisibleView("AudioEditorView");
                CheckAudioEditor(root, loaded: false);
                var column = CaptureSurface.Elements(root).OfType<Border>().Single(b => b.Name == "AppearanceAudioEditorColumn");
                var track = ((Grid)column.Parent).ColumnDefinitions[Grid.GetColumn(column)];
                var width = track.Width;
                track.Width = new GridLength(340);
                CaptureSurface.Pump();
                CheckAudioEditor(root, loaded: false);
                CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                    new Rect(column.TranslatePoint(default, _main), column.RenderSize),
                    Path.Combine(output, theme, $"AudioEditor-Narrow-{language}.png"));
                track.Width = width;
                CaptureSurface.Pump();
                return _main;
            }, null, trace, expectedView: info.View, after: () =>
            {
                if (editor != null) manager.CloseTool(editor);
                _language.LoadLanguage("cn");
                CaptureSurface.Pump();
            });
        }
    }

    private void CheckAudioEditor(UserControl root, bool loaded)
    {
        var nodes = CaptureSurface.Elements(root).ToArray();
        var column = nodes.OfType<Border>().Single(b => b.Name == "AppearanceAudioEditorColumn");
        var hint = nodes.OfType<TextBlock>().Single(t => t.Name == "AppearanceAudioEmptyHint");
        if (hint.IsVisible == loaded || hint.Text != string.Format(_language.Get("Appearance.Audio.Empty"), _language.Get("AudioEditor.Menu.File")) ||
            column.Background != null || column.BorderThickness != default)
            throw new InvalidOperationException("Unexpected audio project hint or outer frame.");
        var player = nodes.OfType<Border>().Single(b => b.Name == "AppearanceAudioEngine");
        if (Math.Abs(player.ActualHeight - (loaded ? 146 : 78)) > 1)
            throw new InvalidOperationException($"Unexpected audio transport size: {player.ActualHeight}");
        var labels = CaptureSurface.Elements(column).OfType<Label>()
            .Where(l => BindingOperations.IsDataBound(l, ContentControl.ContentProperty)).ToArray();
        foreach (var (path, key) in new[] { ("AudioProjectExplorerLabel", "Project"), ("AudioFilesExplorerLabel", "Files"),
                     ("WaveformVisualiserLabel", "Engine") })
        {
            var label = labels.Single(l => BindingOperations.GetBinding(l, ContentControl.ContentProperty)?.Path.Path == path);
            var title = CaptureSurface.Elements(label).OfType<TextBlock>().Single();
            if (title.FontWeight != FontWeights.Normal || !title.Text.StartsWith(_language.Get("Appearance.Audio." + key), StringComparison.Ordinal) ||
                (loaded && key == "Project" && !title.Text.Contains("forest_watch")))
                throw new InvalidOperationException($"Unexpected {key} title: {title.Text}");
        }
        var actions = nodes.OfType<WrapPanel>().Where(p => p.Children.OfType<Button>().Any()).ToArray();
        var toggles = actions.Select(p => p.Children.OfType<Button>().First()).ToArray();
        if (toggles.Length != 2 || toggles[0].RenderSize != toggles[1].RenderSize ||
            actions.SelectMany(p => p.Children.OfType<Button>()).Any(b => b.Command == null ||
                b.TranslatePoint(new Point(b.ActualWidth, 0), column).X > column.ActualWidth))
            throw new InvalidOperationException("Mismatched, clipped or unbound audio actions.");
        var combos = CaptureSurface.Elements(column).OfType<ComboBox>().ToArray();
        if (combos.Length != 2 || Math.Abs(combos[0].ActualWidth - combos[1].ActualWidth) > 1 ||
            Math.Abs(combos.Sum(c => c.ActualWidth) + 24 - column.ActualWidth) > 2)
            throw new InvalidOperationException("The two event filters do not share the row evenly.");
        var searches = nodes.OfType<TextBox>().Where(s => s.Name == "FilterTextBoxItem").ToArray();
        if (searches.Length != 2)
            throw new InvalidOperationException("Missing audio filters.");
        foreach (var search in searches)
        {
            var clear = ((Grid)search.Parent).Children.OfType<Button>().Single();
            if (clear.IsVisible || clear.Command == null ||
                search.Template.FindName("Hint", search) is not TextBlock { IsVisible: true, Text.Length: > 0 } placeholder)
                throw new InvalidOperationException("Blank audio search has no prompt or still shows Clear.");
            if (loaded) continue;
            search.SetCurrentValue(TextBox.TextProperty, "test");
            CaptureSurface.Pump();
            if (!clear.IsVisible || placeholder.IsVisible)
                throw new InvalidOperationException("Search prompt did not switch to the clear action.");
            search.GetBindingExpression(TextBox.TextProperty)!.UpdateTarget();
            CaptureSurface.Pump();
            if (clear.IsVisible || !placeholder.IsVisible)
                throw new InvalidOperationException("Search did not restore the empty prompt.");
        }
    }

    private void CheckAudioExplorer(string theme, FrameworkElement[] nodes, Action<bool, string> require)
    {
        var hierarchy = nodes.OfType<Border>().Single(b => b.Name == "AppearanceAudioHierarchyTree");
        var player = nodes.OfType<Border>().Single(b => b.Name == "AppearanceAudioEngine");
        var languages = nodes.OfType<Expander>().Single();
        var combo = nodes.OfType<ComboBox>().Single();
        var tree = nodes.OfType<TreeView>().Single();
        var languageGrid = nodes.OfType<UniformGrid>().Single(g => g.IsItemsHost);
        var selected = nodes.OfType<TreeViewItem>().Single(t => t.IsSelected);
        var title = nodes.OfType<Label>().Single(l => l.IsDescendantOf(player));
        var waveform = nodes.OfType<Grid>().Single(g => g.Name == "AudioWaveformGrid");
        var images = CaptureSurface.Elements(waveform).OfType<Image>().ToArray();
        var progress = nodes.OfType<ProgressBar>().Single(p => p.Name == "AppearanceAudioProgress");
        require(tree.IsDescendantOf(hierarchy) && nodes.OfType<Label>().Any(l => l.IsDescendantOf(hierarchy)) &&
            nodes.OfType<Label>().All(l => l.FontWeight == FontWeights.Normal), "Unexpected hierarchy or heading weight.");
        require(CaptureSurface.Elements(title).OfType<TextBlock>().Any(t => t.Text == EditorFixtures.ExplorerSound),
            "The transport name lost an underscore.");
        require(!nodes.Any(n => n.Name is "SelectionPill" or "AppearanceVisualListSelectionPill") &&
            CaptureSurface.Elements(selected).OfType<Border>().Any(b => b.Name == "AppearanceVisualTreeSelection" &&
                b.Background is SolidColorBrush { Color.A: > 0 }), "Incorrect selection background or visible accent bar.");
        require(new FrameworkElement[] { combo, languages, player }.All(n =>
            Math.Abs(n.TranslatePoint(default, hierarchy).X) <= 1 && Math.Abs(n.ActualWidth - hierarchy.ActualWidth) <= 1),
            "The left column edges don't align.");
        require(languageGrid.Children.Count == 8 && languageGrid.Columns == 4 && languageGrid.ActualHeight <= 60,
            "The eight languages did not fit in two rows.");
        require(player.ActualHeight - progress.TranslatePoint(new Point(0, progress.ActualHeight), player).Y >= 12,
            "The progress track touches the bottom edge.");
        CheckLayers();

        var left = nodes.OfType<Border>().Single(b => b.Name == "AppearanceAudioHierarchy");
        var column = ((Grid)left.Parent).ColumnDefinitions[Grid.GetColumn(left)];
        var original = column.Width;
        try
        {
            column.Width = new GridLength(355);
            CaptureSurface.Pump();
            require(languageGrid.Columns == 2 && languageGrid.Children.Count == 8 && languageGrid.ActualHeight <= 104,
                "Languages did not wrap in the narrow pane.");
            CheckLayers();
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                new Rect(left.TranslatePoint(default, _main), left.RenderSize), Path.Combine(output, theme, "AudioExplorer-Narrow.png"));
        }
        finally
        {
            column.Width = original;
            CaptureSurface.Pump();
        }
        CheckLayers();

        void CheckLayers()
        {
            foreach (var card in new[] { hierarchy, player })
            {
                require(card.Clip?.Bounds.Size == card.RenderSize && VisualTreeHelper.GetClip(card)?.Bounds.Size == card.RenderSize,
                    "The audio card was clipped after the splitter moved.");
            }
            require(images.Length == 2 && images.All(i =>
                Math.Abs(i.TranslatePoint(default, waveform).X) < 1 &&
                Math.Abs(i.TranslatePoint(new Point(i.ActualWidth, 0), waveform).X - waveform.ActualWidth) < 1),
                "The waveform does not span the player.");
            var overlay = images.Single(i => i.Clip is RectangleGeometry);
            var width = overlay.TranslatePoint(new Point(overlay.Clip.Bounds.Right, 0), waveform).X;
            require(Math.Abs(width / waveform.ActualWidth - progress.Value) < 0.01, "The playback overlay drifted out of sync.");
        }
    }

    private void VerifyStandaloneText(EditorInfo info, string theme, bool detailed)
    {
        var text = (UserControl)Activator.CreateInstance(info.View)!;
        var native = text.Content;
        var separate = (IEditorInterface)_services.GetRequiredService(info.ViewModel);
        text.DataContext = separate;
        _fixtures.LoadDocument(info, separate, "TextEditor");
        var window = new Window { Content = text };
        try
        {
            CaptureSurface.ShowOffscreen(window, 720, 430);
            if (text.Content is not Grid { Name: "AppearanceDocumentFrame" } ||
                CaptureSurface.Elements(text).OfType<ToolBar>().Single().Name != "AppearanceDocumentToolBand")
                throw new InvalidOperationException("A standalone text window did not adapt while Appearance was enabled.");
            if (detailed)
                CheckTextEditor(theme, "TextStandalone", window, text);
        }
        finally
        {
            window.Close();
            CaptureSurface.Pump();
        }
        if (!ReferenceEquals(native, text.Content))
            throw new InvalidOperationException("Closing the standalone text window did not restore its native content.");
    }

    private void DocumentDetail(string name, UserControl root, Dictionary<string, List<BitmapSource>> details)
    {
        var point = root.TranslatePoint(new Point(), _main);
        var bounds = new Rect(point, root.RenderSize);
        var key = name switch
        {
            "TextEditor" or "AnimationPack" => "TextAndAnimPackToolbars",
            "MetaEditor" => "MetaEditorAttributes",
            "AudioEditor" or "AudioExplorer" => "AudioTransportAndExplorer",
            "CampaignAnimSet" => "CampaignToolbarAndGrids",
            "MusicProject" or "MusicDat" or "AnimationBatchExporter" => "MusicAndBatchExport",
            _ => null,
        };
        if (key == null)
            return;

        var nodes = CaptureSurface.Elements(_main).ToArray();
        if (!details.TryGetValue(key, out var crops))
            details[key] = crops = [];
        if (name is "AudioEditor" or "AudioExplorer")
        {
            var transport = CaptureSurface.Elements(root).OfType<Border>().Single(item => item.Name == "AppearanceAudioEngine");
            var top = transport.TranslatePoint(new Point(), _main);
            crops.Add(CaptureSurface.TakeCloseup(_main, nodes, new Rect(top, transport.RenderSize)));
            if (name == "AudioExplorer")
                crops.Add(CaptureSurface.TakeCloseup(_main, nodes, new Rect(bounds.X, bounds.Y, Math.Min(bounds.Width, 650), 248)));
            return;
        }

        var height = name switch
        {
            "TextEditor" or "AnimationPack" => 185,
            "AnimationBatchExporter" => 390,
            _ => Math.Min(bounds.Height, 537),
        };
        var width = name == "AnimationBatchExporter" ? Math.Min(bounds.Width, 795) : bounds.Width;
        var activeGutter = name is "AnimationPack" or "CampaignAnimSet" or "MusicDat"
            ? nodes.OfType<GridSplitter>().First(item => item.IsVisible && item.Name == "AppearanceDocumentGutter")
            : null;
        if (activeGutter != null)
            OffscreenInput.MoveTo(activeGutter);
        try
        {
            crops.Add(CaptureSurface.TakeCloseup(_main, nodes,
                new Rect(bounds.X + (bounds.Width - width) / 2, bounds.Y, width, height)));
        }
        finally
        {
            if (activeGutter != null)
                OffscreenInput.MoveTo((TabControl)_main.FindName("EditorsTabControl"));
        }
    }

    private void ComposeDocumentDetail(string theme, string key, List<BitmapSource> regions)
    {
        const double dpi = 192;
        const int gap = 8;
        var bitmap = new RenderTargetBitmap(regions.Max(item => item.PixelWidth),
            regions.Sum(item => item.PixelHeight) + (regions.Count - 1) * gap * 2, dpi, dpi, PixelFormats.Pbgra32);
        var composition = new DrawingVisual();
        using (var canvas = composition.RenderOpen())
        {
            var top = 0d;
            foreach (var region in regions)
            {
                canvas.DrawImage(region, new Rect(0, top, region.PixelWidth / 2d, region.PixelHeight / 2d));
                top += region.PixelHeight / 2d + gap;
            }
        }
        bitmap.Render(composition);
        var file = Path.Combine("closeups", $"Closeup-{key}-{(theme == "dark" ? "Dark" : "Light")}.png");
        CaptureSurface.WritePng(bitmap, Path.Combine(output, file));
        _closeups.Add(file);
    }
}
