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
                _fixtures.LoadDocument(info, editor, name);
                CaptureSurface.Pump();
                if (name is "AudioEditor" or "AudioExplorer")
                {
                    var waveform = CaptureSurface.Elements(root).OfType<Grid>().Single(item => item.Name == "AudioWaveformGrid");
                    _fixtures.SetDocumentWaveform(_services, editor, (int)waveform.ActualWidth);
                    CaptureSurface.Pump();
                }
                VerifyDocument(theme, name, editor, root, verifyInput: filter != null);
                if (name == "TextEditor")
                    VerifyStandaloneText(info);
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
                        SetEnabled(false);
                        var issues = new List<string>();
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
        var accent = mainNodes.OfType<Border>().Single(item => item.Name == "AppearanceWorkspaceAccentFrame");
        Require(accent.BorderThickness == new Thickness(1) && accent.ActualWidth > 0 &&
            accent.Clip is GeometryGroup { Children.Count: 2 } clip && !clip.Children[1].Bounds.IsEmpty,
            "The active tab is not joined to the workspace accent frame.");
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
        if (name.StartsWith("TextEditor", StringComparison.Ordinal) || name is "AnimationPack" or "CampaignAnimSet" or "MusicProject" or "MusicProject-Empty" or "MusicDat")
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
                break;
            case "AnimationPack":
                var embedded = logical.OfType<UserControl>().Single(item => item.GetType().Name == "TextEditorView");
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
                }
                else
                    Require(nodes.OfType<DataGrid>().Any() && nodes.OfType<TreeViewItem>().Count() >= 3,
                        "The loaded audio workspace did not show its explorer and edit table.");
                break;
            case "CampaignAnimSet":
                Require(bands.SelectMany(item => item.Items.OfType<Button>()).Count(item => item.Content is TextBlock { TextWrapping: TextWrapping.NoWrap }) == 2 &&
                    nodes.OfType<DataGrid>().Count() == 3 && nodes.OfType<DataGrid>().Any(item => item.Items.Count > 0),
                    "The populated campaign BIN did not show three global sections and two aligned workflow actions.");
                break;
            case "MusicProject":
                Require(nodes.OfType<DataGrid>().Count(item => item.Items.Count > 0) >= 2 &&
                    nodes.Any(item => item.Name == "AppearanceMusicEventDetails"), "The project cultures, event rows or event details are absent.");
                break;
            case "MusicProject-Empty":
                Require(nodes.Any(item => item.Name == "AppearanceMusicProjectEmpty") &&
                    !nodes.Any(item => item.Name == "AppearanceMusicCultures"), "An empty music project did not show its own bounded placeholder.");
                break;
            case "MusicDat":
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
                Require(card.ActualWidth >= root.ActualWidth - 34 && card.ActualHeight > root.ActualHeight * 0.75 &&
                    footer.ActualWidth == card.ActualWidth && footer.Margin.Top == 8 &&
                    logical.OfType<ComboBox>().Single().Width is >= 180 and <= 220 &&
                    nodes.OfType<CheckBox>().Any(item => item.IsChecked == true && item.Margin.Right == 6),
                    "The populated export form is missing the full-height layout, compact format selector or checkbox gap.");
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

    private void VerifyStandaloneText(EditorInfo info)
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
