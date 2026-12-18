using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using AssetEditor.ViewModels;
using AssetEditor.Views;
using Editors.Appearance;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Search;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Plugins;
using Shared.Core.Services;
using Shared.Core.Settings;
using Shared.Ui.BaseDialogs.PackFileTree;
using Shared.Ui.Common;

namespace Test.Appearance;

[Apartment(ApartmentState.STA)]
[SingleThreaded]
[NonParallelizable]
public partial class ThemeTests
{
    private Application _app = null!;
    private AppearanceTheme _theme = null!;
    private ApplicationSettingsService _store = null!;
    private ServiceProvider _services = null!;
    private LocalizationManager _language = null!;

    [OneTimeSetUp]
    public void StartDispatcher()
    {
        _ = typeof(AssetEditor.App).Assembly;
        _ = typeof(Shared.Ui.Common.LocExtension).Assembly;
        _language = new LocalizationManager(new[] { new LanguageResources(AppearancePlugin.Id, typeof(AppearancePlugin).Assembly) }, null);
        Assert.That(File.Exists(Path.Combine(AppContext.BaseDirectory, "Language_Cn.json")), Is.True, "Expected the host language assets beside the test assembly.");
        _language.LoadLanguage("cn");
        _services = new ServiceCollection().AddSingleton(_language)
            .AddTransient(_ => _theme)
            .AddTransient(_ => _store.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id))
            .BuildServiceProvider();
        _app = new TestApplication(_services) { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    }

    [SetUp]
    public void LoadHostDictionaries()
    {
        var merged = _app.Resources.MergedDictionaries;
        merged.Clear();
        merged.Add(HostDictionary("Themes/ColourDictionaries/DarkTheme.xaml"));
        merged.Add(HostDictionary("Themes/ControlColours.xaml"));
        merged.Add(HostDictionary("Themes/Controls.xaml"));
        merged.Add(Dictionary("/Shared.Ui;component/Common/ValueConverters/CommonConverters.xaml"));
        _store = new ApplicationSettingsService();
        _theme = new AppearanceTheme();
    }

    [TearDown]
    public void RemoveOverlay()
    {
        _theme.Dispose();
        PumpBindings();
        foreach (Window window in _app.Windows.Cast<Window>().ToArray())
            window.Close();
        _app.Resources.MergedDictionaries.Clear();
        _app.MainWindow = null;
    }

    [OneTimeTearDown]
    public void StopDispatcher()
    {
        _app?.Shutdown();
        _services?.Dispose();
    }

    [Test]
    public void Both_presets_replace_all_host_colors_and_brushes_at_the_end()
    {
        var merged = _app.Resources.MergedDictionaries;
        var original = merged.ToArray();
        var host = HostTheme.Capture(_app.Resources, ThemeType.DarkTheme);

        Apply(new AppearanceSettings());
        var overlay = merged.Last();
        Assert.Multiple(() =>
        {
            Assert.That(merged.Take(4), Is.EqualTo(original));
            Assert.That(host.Colors.Keys.All(key => overlay[key] is Color), Is.True);
            Assert.That(host.NativeBrushes.Keys.All(key => overlay[key] is SolidColorBrush), Is.True);
            Assert.That(((Style)overlay["CustomWindowStyle"]).BasedOn, Is.SameAs(original[2]["CustomWindowStyle"]));
            Assert.That(overlay["ComboBoxTemplate"], Is.SameAs(original[2]["ComboBoxTemplate"]));
            Assert.That(overlay["TreeArrow"], Is.SameAs(original[2]["TreeArrow"]));
        });

        var oldCanvas = Brush("App.Background").Color;
        Apply(new AppearanceSettings { Preset = AppearancePreset.PaperLight, Accent = AppearanceAccent.Amber });

        Assert.Multiple(() =>
        {
            Assert.That(merged.Count, Is.EqualTo(5));
            Assert.That(merged.Last(), Is.SameAs(overlay));
            Assert.That(Brush("App.Background").Color, Is.Not.EqualTo(oldCanvas));
            Assert.That(Brush("Appearance.Focus").Color, Is.EqualTo(AppearancePalette.AccentColor(AppearanceAccent.Amber, false)));
        });
    }

    [Test]
    public void Default_palette_and_controls_fit_the_native_tool_baseline()
    {
        Apply(new AppearanceSettings());
        var button = new Button { Content = "加载", Width = 44, Height = 20 };
        var input = new TextBox();
        var fixedInput = new TextBox { Height = 18 };
        var tab = new TabItem { Header = "编辑器", IsSelected = true };
        foreach (var control in new Control[] { button, input, fixedInput, tab })
            Measure(control);

        var face = (Border)tab.Template.FindName("Face", tab);
        var indicator = tab.Template.FindName("Indicator", tab);
        Assert.Multiple(() =>
        {
            Assert.That(Brush("Appearance.Surface.Canvas").Color, Is.EqualTo(Color.FromRgb(0x14, 0x14, 0x16)));
            Assert.That(Brush("Appearance.Surface.Panel").Color, Is.EqualTo(Color.FromRgb(0x1B, 0x1B, 0x1D)));
            Assert.That(Brush("Appearance.Surface.Control").Color, Is.EqualTo(Color.FromRgb(0x24, 0x24, 0x28)));
            Assert.That(Brush("Appearance.Surface.Flyout").Color, Is.EqualTo(Color.FromRgb(0x2B, 0x2B, 0x30)));
            Assert.That(button.FontSize, Is.EqualTo(12));
            Assert.That(button.Padding, Is.EqualTo(new Thickness(6, 2, 6, 2)));
            Assert.That(button.MinHeight, Is.LessThanOrEqualTo(20));
            Assert.That(input.MinHeight, Is.EqualTo(22));
            Assert.That(fixedInput.MinHeight, Is.LessThanOrEqualTo(18));
            Assert.That(new TextBlock().LineHeight, Is.NaN);
            Assert.That(face.CornerRadius, Is.EqualTo(new CornerRadius(4, 4, 0, 0)));
            Assert.That(indicator, Is.Null, "Ordinary tabs use selection fill without a top stroke.");
        });
    }

    [Test]
    public void Thin_splitter_keeps_a_drag_target_and_restores_the_original_gutter()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
        var gutter = new ColumnDefinition { Width = new GridLength(5) };
        grid.ColumnDefinitions.Add(gutter);
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var splitter = new GridSplitter
        {
            Width = 5,
            ResizeDirection = GridResizeDirection.Columns,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Grid.SetColumn(splitter, 1);
        grid.Children.Add(splitter);
        var window = new Window
        {
            Content = grid, Width = 360, Height = 220, Left = -24000, Top = -24000,
            WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false,
        };
        window.Show();
        PumpBindings();
        var originalTemplate = splitter.Template;

        Apply(new AppearanceSettings());
        var line = (Border)splitter.Template.FindName("DividerLine", splitter);
        Assert.Multiple(() =>
        {
            Assert.That(gutter.Width, Is.EqualTo(new GridLength(1)));
            Assert.That(splitter.ActualWidth, Is.GreaterThanOrEqualTo(6));
            Assert.That(line.ActualWidth, Is.EqualTo(1).Within(0.4));
        });
        splitter.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        splitter.RaiseEvent(new DragDeltaEventArgs(18, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        splitter.RaiseEvent(new DragCompletedEventArgs(18, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
        var resized = grid.ColumnDefinitions[0].Width;
        Assert.That(resized.Value, Is.GreaterThan(112));
        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).State, Is.EqualTo(AppearanceState.Native));
        PumpBindings();
        Assert.Multiple(() =>
        {
            Assert.That(gutter.Width, Is.EqualTo(new GridLength(5)));
            Assert.That(splitter.Template, Is.SameAs(originalTemplate));
            Assert.That(grid.ColumnDefinitions[0].Width, Is.EqualTo(resized));
        });
        window.Close();
    }

    [Test]
    public void Avalonedit_palette_keeps_the_document_undo_folds_and_search_when_switched_and_removed()
    {
        const string contents = "<root>\n  <child value=\"sample\"/>\n</root>";
        var nativeBackground = new SolidColorBrush(Colors.DarkGray);
        var xml = HighlightingManager.Instance.GetDefinition("XML");
        var editor = new TextEditor
        {
            Text = contents,
            Background = nativeBackground,
            SyntaxHighlighting = xml,
            ShowLineNumbers = true,
        };
        var window = new Window
        {
            Content = editor, Width = 360, Height = 220, Left = -24000, Top = -24000,
            WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false,
        };
        window.Show();
        PumpBindings();
        var doc = editor.Document;
        var undo = doc.UndoStack;
        var search = SearchPanel.Install(editor);
        search.SearchPattern = "sample";
        var folding = FoldingManager.Install(editor.TextArea);
        var section = folding.CreateFolding(6, doc.GetLineByNumber(3).Offset);
        section.IsFolded = true;
        var nativeTransformers = editor.TextArea.TextView.LineTransformers.ToArray();
        var nativeInput = editor.TextArea.ActiveInputHandler;
        var nativeNumberBrush = editor.LineNumbersForeground;
        editor.AppendText("\n");

        Apply(new AppearanceSettings());
        Assert.Multiple(() =>
        {
            Assert.That(((SolidColorBrush)editor.Background).Color, Is.EqualTo(Color.FromRgb(0x18, 0x18, 0x1B)));
            Assert.That(editor.SyntaxHighlighting, Is.SameAs(xml));
            Assert.That(editor.TextArea.TextView.LineTransformers, Does.Contain(nativeTransformers[0]));
            Assert.That(editor.TextArea.TextView.LineTransformers.Count, Is.EqualTo(nativeTransformers.Length + 1));
        });

        Apply(new AppearanceSettings { Preset = AppearancePreset.PaperLight });
        Assert.That(((SolidColorBrush)editor.Background).Color, Is.EqualTo(Color.FromRgb(0xFB, 0xFB, 0xFC)));
        var csharp = HighlightingManager.Instance.GetDefinition("C#");
        editor.SyntaxHighlighting = csharp;
        Assert.That(editor.TextArea.TextView.LineTransformers[0], Is.InstanceOf<HighlightingColorizer>());

        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).State, Is.EqualTo(AppearanceState.Native));
        PumpBindings();
        Assert.Multiple(() =>
        {
            Assert.That(editor.Background, Is.SameAs(nativeBackground));
            Assert.That(editor.LineNumbersForeground, Is.SameAs(nativeNumberBrush));
            Assert.That(editor.Document, Is.SameAs(doc));
            Assert.That(doc.UndoStack, Is.SameAs(undo));
            Assert.That(editor.SyntaxHighlighting, Is.SameAs(csharp));
            Assert.That(editor.TextArea.ActiveInputHandler, Is.SameAs(nativeInput));
            Assert.That(search.SearchPattern, Is.EqualTo("sample"));
            Assert.That(folding.AllFoldings, Does.Contain(section));
            Assert.That(section.IsFolded, Is.True);
            Assert.That(editor.TextArea.TextView.LineTransformers.Count, Is.EqualTo(nativeTransformers.Length));
            Assert.That(editor.CanUndo, Is.True);
        });
        editor.Undo();
        Assert.That(editor.Text, Is.EqualTo(contents));
        search.Uninstall();
        FoldingManager.Uninstall(folding);
        window.Close();
    }

    [Test]
    public void Icon_only_choice_controls_use_small_indicators_and_no_content_gap()
    {
        Apply(new AppearanceSettings());
        ButtonBase[] controls = [new CheckBox(), new CheckBox { Content = "" }, new RadioButton(), new RadioButton { Content = "" }];
        foreach (var control in controls)
        {
            Measure(control);
            var mark = (FrameworkElement)control.Template.FindName("Indicator", control);
            Assert.Multiple(() =>
            {
                Assert.That(control.Padding, Is.EqualTo(new Thickness(0)));
                Assert.That(control.MinHeight, Is.Zero);
                Assert.That(mark.Width, Is.EqualTo(16));
                Assert.That(mark.Height, Is.EqualTo(16));
                Assert.That(mark.Margin, Is.EqualTo(new Thickness(0)));
            });
        }
    }

    [Test]
    public void Captured_brush_and_style_recover_when_the_user_disables_the_theme()
    {
        var nativeBrush = HostTheme.Capture(_app.Resources, ThemeType.DarkTheme).NativeBrushes["App.Border"];
        var ordinary = new Button();
        Measure(ordinary);
        var nativeTemplate = ordinary.Template;
        Apply(new AppearanceSettings());
        var retained = Brush("App.Border");
        var button = new Button { Style = (Style)_app.FindResource(typeof(Button)) };
        Measure(button);
        Assert.That(button.Template, Is.Not.SameAs(nativeTemplate));

        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).State, Is.EqualTo(AppearanceState.Native));
        PumpBindings();
        Assert.Multiple(() =>
        {
            Assert.That(_app.Resources.MergedDictionaries.Count, Is.EqualTo(4));
            Assert.That(retained.Color, Is.EqualTo(nativeBrush));
            Assert.That(button.Template, Is.SameAs(nativeTemplate));
        });
    }

    [Test]
    public void Follow_ae_tracks_the_active_host_palette_and_restores_its_latest_values()
    {
        Apply(new AppearanceSettings { Preset = AppearancePreset.FollowAe });
        var retained = Brush("App.Border");
        var dark = retained.Color;
        var merged = _app.Resources.MergedDictionaries;
        merged[0] = HostDictionary("Themes/ColourDictionaries/LightTheme.xaml");
        merged[1] = HostDictionary("Themes/ControlColours.xaml");
        PumpBindings();

        Assert.That(retained.Color, Is.Not.EqualTo(dark));
        Assert.That(_theme.LastResult.IsDark, Is.False);
        _theme.Apply(new AppearanceSettings { Enabled = false });
        PumpBindings();
        var native = HostTheme.Capture(_app.Resources, ThemeType.LightTheme);
        Assert.That(retained.Color, Is.EqualTo(native.NativeBrushes["App.Border"]));
    }

    [TestCase("0.79.0")]
    [TestCase("0.81.0")]
    [TestCase("1.0.1")]
    [TestCase(null)]
    public void Compatible_resources_allow_startup_and_restore_regardless_of_host_version(string? version)
    {
        using var theme = new AppearanceTheme(() => version is null ? null : Version.Parse(version));
        var original = _app.Resources.MergedDictionaries.ToArray();
        new AppearanceStartupTask(theme, new AppearanceSettings()).Run();

        Assert.That(theme.LastResult.State, Is.EqualTo(AppearanceState.Applied), theme.LastResult.Detail);
        Assert.That(_app.Resources.MergedDictionaries.Last()["Appearance.Focus"], Is.InstanceOf<SolidColorBrush>());
        var model = new AppearanceViewModel(theme, new AppearanceSettings(), new AppearanceSettings(), _language);
        Assert.That(model.Compatibility, Does.Contain(version ?? model.Text("UnknownHost")));
        Assert.That(theme.Apply(new AppearanceSettings { Enabled = false }).State, Is.EqualTo(AppearanceState.Native));
        Assert.That(_app.Resources.MergedDictionaries, Is.EqualTo(original));
    }

    [Test]
    public void Missing_host_dictionary_prevents_startup_without_installing_an_overlay()
    {
        _app.Resources.MergedDictionaries.RemoveAt(3);
        var original = _app.Resources.MergedDictionaries.ToArray();
        new AppearanceStartupTask(_theme, new AppearanceSettings()).Run();

        Assert.That(_theme.LastResult.State, Is.EqualTo(AppearanceState.Failed));
        Assert.That(_theme.LastResult.Detail, Does.Contain("theme dictionaries"));
        Assert.That(_app.Resources.MergedDictionaries, Is.EqualTo(original));
    }

    [Test]
    public void Invalid_host_resources_leave_the_applied_theme_intact()
    {
        Apply(new AppearanceSettings());
        var merged = _app.Resources.MergedDictionaries;
        var overlay = merged.Last();
        var canvas = Brush("App.Background").Color;
        merged[1]["Button.Static.Border"] = 42;

        var result = _theme.Apply(new AppearanceSettings { Preset = AppearancePreset.PaperLight });
        Assert.Multiple(() =>
        {
            Assert.That(result.State, Is.EqualTo(AppearanceState.Failed));
            Assert.That(merged.Last(), Is.SameAs(overlay));
            Assert.That(Brush("App.Background").Color, Is.EqualTo(canvas));
            Assert.That(_theme.Current.Preset, Is.EqualTo(AppearancePreset.SlateDark));
        });
    }

    [Test]
    public void All_control_families_load_without_losing_required_parts()
    {
        Apply(new AppearanceSettings());
        var text = new TextBox { Text = "AssetEditor", Width = 150 };
        var hint = new TextBox { Style = (Style)_app.FindResource("HintedTextBox"), Tag = "Search", Width = 150 };
        var combo = new ComboBox { ItemsSource = new[] { "One", "Two" }, SelectedIndex = 0 };
        var editable = new ComboBox { IsEditable = true };
        var toolbarCombo = new ComboBox { Style = (Style)_app.FindResource(ToolBar.ComboBoxStyleKey) };
        var scroll = new ScrollBar { Minimum = 0, Maximum = 100, Value = 40, ViewportSize = 12 };
        var viewer = new ScrollViewer { CanContentScroll = true, Content = new TextBlock { Text = "Scrollable" } };
        Control[] controls =
        [
            new Button(), new ToggleButton(), text, hint, combo, editable, toolbarCombo, new CheckBox(), new RadioButton(),
            new Slider(), new GroupBox(), new Expander(), new Menu(), new MenuItem(), new ContextMenu(),
            new TreeView(), new TreeViewItem(), new ListBox(), new ListView(), new DataGrid(),
            new TabItem(), new StatusBar(), new ToolTip(), new Separator(), new ProgressBar(), scroll, viewer,
        ];
        foreach (var control in controls)
            Assert.DoesNotThrow(() => Measure(control), control.GetType().Name);

        var presenter = (ScrollContentPresenter)viewer.Template.FindName("PART_ScrollContentPresenter", viewer);
        Assert.Multiple(() =>
        {
            Assert.That(text.Template.FindName("PART_ContentHost", text), Is.InstanceOf<ScrollViewer>());
            Assert.That(hint.Template.FindName("PART_ContentHost", hint), Is.InstanceOf<ScrollViewer>());
            Assert.That(combo.Template.FindName("PART_Popup", combo), Is.Not.Null);
            Assert.That(editable.Template.FindName("PART_EditableTextBox", editable), Is.InstanceOf<TextBox>());
            Assert.That(scroll.Template.FindName("PART_Track", scroll), Is.InstanceOf<Track>());
            Assert.That(presenter.CanContentScroll, Is.True);
            Assert.That(toolbarCombo.Padding, Is.EqualTo(combo.Padding));
        });
    }

    [Test]
    public void Density_changes_real_controls_without_replacing_their_templates()
    {
        Apply(new AppearanceSettings { Density = AppearanceDensity.Compact, FontScale = 90 });
        Control[] controls = [new Button(), new TextBox(), new TreeViewItem(), new DataGrid(), new TabItem(), new MenuItem()];
        var panel = new StackPanel();
        foreach (var control in controls)
            panel.Children.Add(control);
        var window = new Window { Content = panel };
        Measure(window);
        var previous = controls.Select(control => (control.FontSize, control.Padding, control.MinHeight, control.Template)).ToArray();
        var compactRow = ((DataGrid)controls[3]).MinRowHeight;

        Apply(new AppearanceSettings { Density = AppearanceDensity.Comfortable, FontScale = 125 });
        Measure(window);
        Assert.That(((DataGrid)controls[3]).MinRowHeight, Is.GreaterThan(compactRow));
        Assert.Multiple(() =>
        {
            for (var i = 0; i < controls.Length; i++)
            {
                Assert.That(controls[i].FontSize, Is.GreaterThan(previous[i].FontSize), controls[i].GetType().Name);
                Assert.That(controls[i].Template, Is.SameAs(previous[i].Template), controls[i].GetType().Name);
                if (controls[i] is not DataGrid)
                {
                    Assert.That(controls[i].Padding.Top, Is.GreaterThan(previous[i].Padding.Top), controls[i].GetType().Name);
                    if (controls[i] is TextBox or TreeViewItem or MenuItem)
                        Assert.That(controls[i].MinHeight, Is.GreaterThan(previous[i].MinHeight), controls[i].GetType().Name);
                }
            }
        });
        window.Close();
    }

    [Test]
    public void Main_workspace_keeps_the_cache_part_and_existing_content()
    {
        var main = new MainWindow(_language);
        _app.MainWindow = main;
        var tabs = (CachedTabControl)main.FindName("EditorsTabControl");
        var originalTemplate = tabs.Template;
        tabs.SetValue(ItemsControl.ItemsSourceProperty, null);
        tabs.ContentTemplateSelector = null;
        tabs.Items.Add("First");
        tabs.Items.Add("Second");
        tabs.SelectedIndex = 0;
        Measure(tabs);
        var holder = (Panel)tabs.Template.FindName("PART_ItemsHolder", tabs);
        var first = holder.Children[0];

        Apply(new AppearanceSettings());
        tabs.SelectedIndex = 1;
        tabs.SelectedIndex = 0;
        _theme.Apply(new AppearanceSettings { Enabled = false });
        Measure(tabs);

        Assert.Multiple(() =>
        {
            Assert.That(tabs.Template, Is.SameAs(originalTemplate));
            Assert.That(tabs.Template.FindName("PART_ItemsHolder", tabs), Is.SameAs(holder));
            Assert.That(holder.Children[0], Is.SameAs(first));
            Assert.That(tabs.SelectedIndex, Is.Zero);
        });
        main.Close();
    }

    [Test]
    public void The_main_window_search_and_menu_keep_their_bindings_and_restore_their_metrics()
    {
        var main = new MainWindow(_language);
        _app.MainWindow = main;
        Measure(main);
        var browser = LogicalChild<PackFileBrowserView>((Grid)main.FindName("rootGrid"))!;
        var search = (TextBox)browser.FindName("FilterTextBoxItem");
        var tree = (TreeView)browser.FindName("tvParameters");
        var menu = LogicalChild<Menu>((Grid)main.FindName("titlebar"))!;
        var originalSearchBinding = BindingOperations.GetBindingBase(search, TextBox.TextProperty);
        var originalSearchHeight = search.Height;
        var originalFontSize = search.FontSize;
        var originalTreeStyle = tree.ItemContainerStyle;
        var originalMenuStyle = menu.Resources[typeof(MenuItem)];

        Apply(new AppearanceSettings { FontScale = 125, Density = AppearanceDensity.Comfortable });
        Assert.Multiple(() =>
        {
            Assert.That(search.Height, Is.GreaterThan(originalSearchHeight));
            Assert.That(search.FontSize, Is.GreaterThan(originalFontSize));
            Assert.That(BindingOperations.GetBindingBase(search, TextBox.TextProperty), Is.SameAs(originalSearchBinding));
            Assert.That(tree.ItemContainerStyle.BasedOn, Is.SameAs(originalTreeStyle));
            Assert.That(VirtualizingPanel.GetIsVirtualizing(tree), Is.True);
            Assert.That(ScrollViewer.GetCanContentScroll(tree), Is.True);
            Assert.That(((Style)menu.Resources[typeof(MenuItem)]).BasedOn, Is.SameAs(originalMenuStyle));
        });

        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).Success, Is.True);
        PumpBindings();
        Assert.Multiple(() =>
        {
            Assert.That(search.Height, Is.EqualTo(originalSearchHeight));
            Assert.That(search.FontSize, Is.EqualTo(originalFontSize));
            Assert.That(tree.ItemContainerStyle, Is.SameAs(originalTreeStyle));
            Assert.That(menu.Resources[typeof(MenuItem)], Is.SameAs(originalMenuStyle));
        });
        main.Close();
    }

    private PluginSettingsPageViewModel NewSettingsPage() => new(
        new PluginSettingsPageRegistration(AppearancePlugin.Id, typeof(AppearanceSettings), typeof(AppearanceSettingsPage)),
        AppearancePlugin.Name, _store);

    [TestCase(false)]
    [TestCase(true)]
    public void Settings_page_previews_a_copy_and_only_keeps_changes_on_host_save(bool save)
    {
        var live = _store.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id);
        Apply(live);
        var page = NewSettingsPage();
        var view = (AppearanceSettingsPage)page.View;
        var window = OpenInputWindow(view, 650);
        var preset = (ComboBox)view.FindName("PresetPicker");
        preset.SetCurrentValue(Selector.SelectedValueProperty, AppearancePreset.PaperLight);
        ((Slider)view.FindName("ScaleSlider")).SetCurrentValue(RangeBase.ValueProperty, 125d);
        ((ListBox)view.FindName("AccentPicker")).SetCurrentValue(Selector.SelectedValueProperty, AppearanceAccent.Teal);
        ((ListBox)view.FindName("DensityPicker")).SetCurrentValue(Selector.SelectedValueProperty, AppearanceDensity.Compact);
        PumpBindings();
        var expected = new AppearanceSettings { Preset = AppearancePreset.PaperLight, FontScale = 125,
            Accent = AppearanceAccent.Teal, Density = AppearanceDensity.Compact };
        Assert.Multiple(() =>
        {
            Assert.That(_theme.Current, Is.EqualTo(expected));
            Assert.That(page.Settings, Is.EqualTo(expected).And.Not.SameAs(live));
            Assert.That(live, Is.EqualTo(new AppearanceSettings()));
            Assert.That(view.DataContext, Is.SameAs(page.Settings));
        });

        // The native Save button closes the window in Click, then executes its command.
        window.Close();
        if (save)
            Assert.That(page.Apply(_store), Is.True);
        PumpBindings();
        var retained = save ? expected : new AppearanceSettings();
        Assert.That(_theme.Current, Is.EqualTo(retained));
        var reloaded = new ApplicationSettingsService();
        reloaded.LoadFromJson(_store.ToJson());
        Assert.That(reloaded.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id), Is.EqualTo(retained));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Native_restore_is_a_preview_until_saved_and_can_be_reenabled(bool save)
    {
        var live = _store.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id);
        Apply(live);
        var page = NewSettingsPage();
        var view = (AppearanceSettingsPage)page.View;
        var window = OpenInputWindow(view, 650);
        ((Button)view.FindName("RestoreNativeButton")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        PumpBindings();
        Assert.That(_theme.Current.Enabled, Is.False);
        Assert.That(_app.Resources.MergedDictionaries.Count, Is.EqualTo(4));
        Assert.That(live.Enabled, Is.True);
        if (save)
            Assert.That(page.Apply(_store), Is.True);
        window.Close();
        PumpBindings();
        Assert.That(_theme.Current.Enabled, Is.EqualTo(!save));
        Assert.That(live.Enabled, Is.EqualTo(!save));

        if (save)
        {
            var next = NewSettingsPage();
            var nextView = (AppearanceSettingsPage)next.View;
            var reopened = OpenInputWindow(nextView, 650);
            ((CheckBox)nextView.FindName("EnabledToggle")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            PumpBindings();
            Assert.That(_theme.Current.Enabled, Is.True);
            Assert.That(next.Apply(_store), Is.True);
            reopened.Close();
            PumpBindings();
            Assert.That(live.Enabled && _theme.Current.Enabled, Is.True);
        }
    }

    [Test]
    public void Newer_schema_is_read_only_and_preserves_unknown_fields_on_host_save()
    {
        _store.LoadFromJson("""{"Plugins":{"better-ui":{"SchemaVersion":2,"CustomData":"keep"}}}""");
        var live = _store.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id);
        Assert.That(_theme.Apply(live).State, Is.EqualTo(AppearanceState.Native));
        var page = NewSettingsPage();
        var model = new AppearanceViewModel(_theme, live, (AppearanceSettings)page.Settings, _language);
        model.Enabled = true;
        model.FontScale = 120;
        Assert.That(model.CanEdit, Is.False);
        Assert.That(page.Apply(_store), Is.False);
        Assert.That(_theme.Current.Enabled, Is.False);
        Assert.That(_store.ToJson(), Does.Contain("\"CustomData\": \"keep\""));
    }

    [Test]
    public void Restoring_keeps_another_plugins_resource_dictionary()
    {
        var other = new ResourceDictionary { ["Test.OtherPlugin"] = new object() };
        Apply(new AppearanceSettings());
        var overlay = _app.Resources.MergedDictionaries.Last();
        _app.Resources.MergedDictionaries.Add(other);
        Apply(new AppearanceSettings { Accent = AppearanceAccent.Violet });
        Assert.That(_app.Resources.MergedDictionaries.Last(), Is.SameAs(overlay));
        _theme.Apply(new AppearanceSettings { Enabled = false });
        Assert.That(_app.Resources.MergedDictionaries.Last(), Is.SameAs(other));
    }

    private void Apply(AppearanceSettings settings)
    {
        var result = _theme.Apply(settings);
        Assert.That(result.State, Is.EqualTo(AppearanceState.Applied), result.Detail);
        PumpBindings();
    }

    private SolidColorBrush Brush(string key) => (SolidColorBrush)_app.FindResource(key);
    private static ResourceDictionary Dictionary(string path) => new() { Source = new Uri(path, UriKind.Relative) };
    private static ResourceDictionary HostDictionary(string path)
    {
        var dictionary = new ResourceDictionary();
        ((IUriContext)dictionary).BaseUri = new Uri("pack://application:,,,/AssetEditor;component/");
        dictionary.Source = new Uri(path, UriKind.Relative);
        return dictionary;
    }
    private static void PumpBindings() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static T? LogicalChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T element)
            return element;
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (LogicalChild<T>(child) is { } match)
                return match;
        }
        return null;
    }

    private static void Measure(Control control)
    {
        if (!control.IsInitialized)
        {
            control.BeginInit();
            control.EndInit();
        }
        control.ApplyTemplate();
        control.Measure(new Size(320, 180));
        control.Arrange(new Rect(0, 0, 320, 180));
    }

    private sealed class TestApplication(IServiceProvider provider) : Application, IAssetEditorMain
    {
        public IServiceProvider ServiceProvider => provider;
    }
}
