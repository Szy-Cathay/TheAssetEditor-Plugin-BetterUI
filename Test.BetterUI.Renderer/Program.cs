using System.ComponentModel;
using System.IO;
using Path = System.IO.Path;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Shapes;
using Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Mesh.Material.ShaderTexture;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Navigation;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;
using GameWorld.Core.Rendering.Materials;
using GameWorld.Core.Rendering.Materials.Capabilities;
using GameWorld.Core.Rendering.Materials.Shaders;
using Shared.GameFormats.WsModel;
using Shared.GameFormats.RigidModel.MaterialHeaders;
using System.Windows.Input;
using System.Windows.Media;
using AssetEditor.Services;
using AssetEditor.Hosting;
using AssetEditor.Hosting.Plugins;
using GameType = Shared.Core.Games.Game;
using AssetEditor.ViewModels;
using AssetEditor.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Shared.Core.Commands;
using Shared.Core.PackFiles;
using Shared.Core.PackFiles.Models;
using Shared.Core.Plugins;
using Shared.Core.Services;
using Shared.Core.Settings;
using Shared.Core.ToolCreation;
using Shared.CoreLog;
using Shared.EmbeddedResources;
using Shared.GameFormats.AnimationMeta.Parsing;
using Shared.Ui.Common;
using Shared.Ui.BaseDialogs;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Test.Appearance.Renderer;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: Test.BetterUI.Renderer <host-bin> <better-ui-build> <output> [--showcase|--batch1|--batch2|--batch2-live|--batch3a|--batch3b] [case-id]");
            return 2;
        }

        try
        {
            var output = Path.GetFullPath(args[2]);
            Directory.CreateDirectory(output);
            var options = args.Skip(3).ToArray();
            var showcase = options.Contains("--showcase");
            var batch = options.Contains("--batch1");
            var visual = options.Contains("--batch2");
            var live = options.Contains("--batch2-live");
            var documents = options.Contains("--batch3a");
            var dialogBatch = options.Contains("--batch3b");
            var filter = options.SingleOrDefault(option => option is not ("--showcase" or "--batch1" or "--batch2" or "--batch2-live" or "--batch3a" or "--batch3b"));
            return new RenderRun(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), output, showcase || batch || visual || documents || dialogBatch,
                batch, visual, live, documents, dialogBatch).Execute(filter);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 2;
        }
    }
}

internal sealed partial class RenderRun(string hostBin, string pluginBin, string output, bool showcase,
    bool batch = false, bool visual = false, bool live = false, bool documents = false, bool dialogBatch = false)
{
    private readonly List<RenderCase> _cases = [];
    private readonly List<string> _closeups = [];
    private readonly List<NativeLayoutResult> _nativeChecks = [];
    private readonly List<NativeLayoutResult> _runtimeChecks = [];
    private readonly Dictionary<string, double> _skeletonWidthDeltas = [];
    private readonly Dictionary<string, KarlMaterialSample> _materialSamples = [];
    private readonly List<string> _windowErrors = [];
    private readonly RenderApplication _app = new() { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    private MainWindow _main = null!;
    private Assembly _plugin = null!;
    private object _theme = null!;
    private Type _settingsType = null!;
    private StartupTaskRegistration _startup = null!;
    private IServiceProvider _services = null!;
    private LocalizationManager _language = null!;
    private PluginBrowserFixture _pluginBrowser = null!;
    private EditorFixtures _fixtures = null!;
    private bool _captureTexturePreview;
    private PackFile? _previewedTexture;

    public int Execute(string? filter)
    {
        var loadedHost = typeof(AssetEditor.App).Assembly.Location;
        var hostHash = Hash(loadedHost);
        if (hostHash != Hash(Path.Combine(hostBin, "AssetEditor.dll")))
            throw new InvalidOperationException("The renderer uses a different host DLL from the isolated Release build.");

        Logging.Configure(Serilog.Events.LogEventLevel.Warning, output);
        // Explicit roots keep the run separate from the installed plugin discovery paths.
        var gitSidebar = filter == "PackTree" ? Environment.GetEnvironmentVariable("BETTERUI_QA_GIT_MANAGER") : null;
        var viewportPlugin = filter?.StartsWith("Kitbash", StringComparison.OrdinalIgnoreCase) == true
            ? Environment.GetEnvironmentVariable("BETTERUI_QA_BLENDER_CONTROLS") : null;
        var extraPlugin = gitSidebar ?? viewportPlugin;
        var config = new DependencyInjectionConfig(AssetEditorHost.CreateSetup(), loadResources: false,
            pluginSearchPaths: extraPlugin == null ? [pluginBin] : [pluginBin, extraPlugin],
            builtInPluginsFolder: Path.Combine(hostBin, "Plugins"));
        using var pluginBrowser = new PluginBrowserFixture(output);
        _pluginBrowser = pluginBrowser;
        var dialogs = new Mock<IStandardDialogs>();
        var packDialogs = new Mock<IPackFileDialogs>();
        packDialogs.Setup(item => item.DisplayBrowseDialog(It.IsAny<List<string>>()))
            .Returns((List<string> extensions) => new BrowseDialogResultFile(true,
                visual && extensions.Contains(".rigid_model_v2") ? _fixtures.ModelSample : _fixtures.TextureSample));
        dialogs.Setup(item => item.ShowExceptionWindow(It.IsAny<Exception>(), It.IsAny<string>()))
            .Callback<Exception, string>((error, _) => _windowErrors.Add(error.GetBaseException().Message));
        dialogs.Setup(item => item.ShowDialogBox(It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string>((message, title) => _windowErrors.Add($"{title}: {message}"));
        _services = config.Build(false, services =>
        {
            services.RemoveAll<IStandardDialogs>();
            services.AddSingleton(dialogs.Object);
            services.RemoveAll<IMessageDialogs>();
            services.AddSingleton<IMessageDialogs>(dialogs.Object);
            services.RemoveAll<IPackFileDialogs>();
            services.AddSingleton(packDialogs.Object);
            services.RemoveAll<OpenEditorCommand>();
            services.AddTransient(CreateOpenCommand);
            services.RemoveAll<PluginInstaller>();
            services.AddSingleton(pluginBrowser.Installer);
            services.RemoveAll<PluginListService>();
            services.AddSingleton(pluginBrowser.DirectoryService);
        });
        _app.ServiceProvider = _services;
        _app.DispatcherUnhandledException += (_, e) =>
        {
            _windowErrors.Add(e.Exception.ToString());
            e.Handled = true;
        };

        _language = _services.GetRequiredService<LocalizationManager>();
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "Language_Cn.json")))
            throw new FileNotFoundException("The renderer needs the host's Chinese language file in its output.");
        _language.LoadLanguage("cn");
        LoadDictionaries();
        IconLibrary.Load();

        var store = _services.GetRequiredService<ApplicationSettingsService>();
        store.AllowSettingsUpdate = false;
        store.CurrentSettings.CurrentGame = GameType.Warhammer3;
        _fixtures = new EditorFixtures(_services.GetRequiredService<IPackFileService>(), _services.GetRequiredService<IScopeRepository>(),
            Path.Combine(Path.GetFullPath(Path.Combine(hostBin, "../../../..")), "Data"),
            batch || documents || dialogBatch ? _services.GetRequiredService<MetaDataFileParser>() : null, visual || live, alternateTextures: live,
            documentBatch: documents || dialogBatch);
        var database = _services.GetRequiredService<IEditorDatabase>();
        var normalEditors = database.GetEditorInfos().Count;
        EditorFixtures.RegisterDebugView(database);
        _main = _services.GetRequiredService<MainWindow>();
        _app.MainWindow = _main;
        _main.DataContext = _services.GetRequiredService<MainViewModel>();
        CaptureSurface.ShowOffscreen(_main, 1600, 900);

        _startup = _services.GetServices<StartupTaskRegistration>()
            .Single(item => item.TaskType.FullName == "Editors.Appearance.AppearanceStartupTask");
        _plugin = _startup.TaskType.Assembly;
        var expected = Path.GetFullPath(Path.Combine(pluginBin, "BetterUI.dll"));
        if (!string.Equals(expected, _plugin.Location, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"The loader resolved a different appearance assembly: {_plugin.Location}");
        _theme = _services.GetRequiredService(_plugin.GetType("Editors.Appearance.Theme.AppearanceTheme", true)!);
        _settingsType = _plugin.GetType("Editors.Appearance.Settings.AppearanceSettings", true)!;
        ((IStartupTask)_services.GetRequiredService(_startup.TaskType)).Run();
        if (gitSidebar != null)
            AttachGitSidebar();
        DemandActiveTheme();
        // The workspace panel template has to materialize before the first filtered case queries its tree.
        CaptureSurface.Pump();

        var editors = database.GetEditorInfos().ToArray();
        if (visual && filter == null && !live)
            VerifyStandaloneGrid();
        var windows = DialogCases.FindWindows(_plugin, hostBin);
        using var trace = new BindingTrace();
        if (live)
            VerifyLiveVisualTabs(editors);
        else if (dialogBatch)
        {
            RunDialogBatch("dark", editors, windows, filter, trace);
            SetAppearance("PaperLight", "Standard");
            RunDialogBatch("light", editors, windows, filter, trace);
        }
        else if (documents)
        {
            RunDocumentBatch("dark", editors, filter, trace);
            SetAppearance("PaperLight", "Standard");
            RunDocumentBatch("light", editors, filter, trace);
        }
        else if (visual)
        {
            RunVisualBatch("dark", editors, filter, trace);
            SetAppearance("PaperLight", "Standard");
            RunVisualBatch("light", editors, filter, trace);
        }
        else if (batch)
        {
            RunAnimationBatch("dark", editors, filter, trace);
            SetAppearance("PaperLight", "Standard");
            RunAnimationBatch("light", editors, filter, trace);
        }
        else if (showcase)
        {
            RunShowcase("dark", editors, windows, filter, trace);
            SetAppearance("PaperLight", "Standard");
            RunShowcase("light", editors, windows, filter, trace);
        }
        else
        {
            RunTheme("dark", editors, windows, filter, trace);
            SetAppearance("PaperLight", "Standard");
            RunTheme("light", editors, windows, filter, trace);
            SetAppearance("SlateDark", "Compact");
            RunTheme("dark-compact", editors.Where(IsCoreEditor).ToArray(), [], filter, trace);
            SetAppearance("SlateDark", "Comfortable");
            RunTheme("dark-comfortable", editors.Where(IsCoreEditor).ToArray(), [], filter, trace);
        }

        var pluginHash = Hash(_plugin.Location);
        var pluginVersion = _plugin.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var report = new
        {
            Host = typeof(AssetEditor.App).Assembly.GetName().Version?.ToString(),
            HostSha256 = hostHash,
            HostToolkit = typeof(Xceed.Wpf.Toolkit.IntegerUpDown).Assembly.GetName().Name,
            Plugin = pluginVersion,
            PluginPath = _plugin.Location,
            PluginSha256 = pluginHash,
            Mode = dialogBatch ? "batch3b" : documents ? "batch3a" : live ? "batch2-live" : visual ? "batch2" : batch ? "batch1" : showcase ? "showcase" : "all",
            Language = "cn",
            NormalEditorCount = normalEditors,
            FixtureNotes = _fixtures.Notes,
            Win32Dialogs = new[] { "SystemOpenFileDialog", "SystemSaveFileDialog", "SystemFolderBrowserDialog", "MessageBox" },
            BaseWindowTypes = new[] { "WindowHandling.AssetEditorWindow (base class for concrete windows)" },
            BuiltInPlugins = config.Catalog.Plugins.Select(item => new { item.Id, Status = item.Status.ToString(), item.Message }),
            Editors = editors.Select(item => new
            {
                Id = item.Id.Value, View = item.View.FullName, Model = item.ViewModel.FullName, item.DisplayName,
                Data = _fixtures.Coverage(item.Id.Value),
            }),
            Windows = windows.Select(item => item.FullName),
            Cases = _cases,
            LayoutAudit = _cases.Sum(item => item.LayoutIssues.Length),
            PaletteAudit = _cases.Sum(item => item.PaletteIssues.Length),
            Closeups = _closeups,
            NativeRestores = _nativeChecks,
            RuntimeChecks = _runtimeChecks,
            SkeletonWidthDeltasDip = _skeletonWidthDeltas,
            KarlMaterialSamples = _materialSamples,
        };
        File.WriteAllText(Path.Combine(output, "report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        WriteIndex(pluginVersion, pluginHash, normalEditors);
        Console.WriteLine($"Rendered {_cases.Count(item => item.Image is not null)}/{_cases.Count} cases. {output}");

        _main.Close();
        (_services as IDisposable)?.Dispose();
        _app.Shutdown();
        var complete = live ? _runtimeChecks.Count == 6 && _nativeChecks.Count == 6
            : filter != null || !showcase
            ? _cases.Count != 0
            : dialogBatch
                ? _cases.Count == 32 && _nativeChecks.Count == 32 && _runtimeChecks.Count == 32 && _closeups.Count == 6
            : documents
                ? _cases.Count == 22 && _nativeChecks.Count == 22 && _closeups.Count == 10
            : visual
                ? _cases.Count == 10 && _nativeChecks.Count == 10 && _closeups.Count == 11
            : batch
                ? _cases.Count == 19 && _nativeChecks.Count == 6 && _closeups.Count == 12
                : _cases.Count == 22 && _nativeChecks.Count == 3 && _closeups.Count == 8;
        return complete && _nativeChecks.Concat(_runtimeChecks).All(check => check.Issues.Length == 0) &&
            _cases.All(item => item.Error is null && item.Issues.Length == 0 &&
            item.Viewports.All(item => item.StartsWith("GPU", StringComparison.Ordinal))) ? 0 : 1;
    }

    private void WriteIndex(string? version, string hash, int normalEditors)
    {
        var index = new StringBuilder("# BetterUI 离屏验收\n\n");
        index.AppendLine($"构建 `{version}`，入口 DLL SHA-256 `{hash}`。");
        index.AppendLine($"宿主常规注册 {normalEditors} 个编辑器，完整扫描同时包含仅调试注册的 TWUI。");
        index.AppendLine(showcase
            ? "样板图以简体中文和 1600×900 输出。弹窗以实际尺寸居中合成在真实主窗口上。"
            : "语言为简体中文，编辑器画面为 1600×900，弹窗使用实际布局尺寸。");
        index.AppendLine();
        index.AppendLine("[逐窗诊断与宿主清单](report.json) · [打包校验](package.json)");
        foreach (var group in _cases.GroupBy(item => item.Theme))
        {
            index.AppendLine();
            index.AppendLine($"## {group.Key}");
            index.AppendLine();
            index.AppendLine("| 画面 | 尺寸 | GPU 视口 | 诊断 |");
            index.AppendLine("| --- | --- | --- | --- |");
            foreach (var item in group)
            {
                var png = item.Image?.Replace('\\', '/');
                var view = png == null ? item.Name : $"[{item.Name}]({png})";
                var problems = item.Issues.Length + (item.Error == null ? 0 : 1) +
                    item.Viewports.Count(viewport => !viewport.StartsWith("GPU", StringComparison.Ordinal));
                index.AppendLine($"| {view} | {item.Width}×{item.Height} | {item.Viewports.Length} | {problems} |");
            }
        }
        if (_closeups.Count > 0)
        {
            index.AppendLine("\n## 2× 局部截图\n");
            foreach (var closeup in _closeups)
                index.AppendLine($"- [{Path.GetFileNameWithoutExtension(closeup)}]({closeup.Replace('\\', '/')})");
        }
        File.WriteAllText(Path.Combine(output, "index.md"), index.ToString());
    }

    private OpenEditorCommand CreateOpenCommand(IServiceProvider services)
    {
        var real = services.GetRequiredService<IEditorManager>();
        var packs = services.GetRequiredService<IPackFileService>();
        if (!_captureTexturePreview)
            return new OpenEditorCommand(real, packs);

        var preview = new Mock<IEditorManager>(MockBehavior.Strict);
        preview.Setup(item => item.CreateWindow(It.IsAny<PackFile>(), It.IsAny<EditorId?>()))
            .Returns((PackFile file, EditorId? id) =>
            {
                var window = real.CreateWindow(file, id) ?? throw new InvalidOperationException("The host could not open the texture preview.");
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -24000;
                window.Top = -24000;
                window.ShowActivated = false;
                window.ShowInTaskbar = false;
                window.Loaded += (_, _) =>
                {
                    _previewedTexture = (window.DataContext as IFileEditor)?.CurrentFile;
                    window.Dispatcher.BeginInvoke(window.Close);
                };
                return window;
            });
        return new OpenEditorCommand(preview.Object, packs);
    }

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private void RunTheme(string theme, EditorInfo[] editors, Type[] windows, string? filter, BindingTrace trace)
    {
        if (filter == "MainStatus")
        {
            CaptureMainStatus(theme, trace);
            return;
        }
        if (filter == "MainSubmenus")
        {
            CaptureMainSubmenus(theme, trace);
            return;
        }
        if (filter == "PackTree")
        {
            CapturePackTree(theme, trace);
            return;
        }
        Capture(theme, "MainWindow", _main.GetType().FullName!, _ => _main, filter, trace);
        if (theme is "dark" or "light")
        {
            CapturePackSelection(theme, "只读", "MainWindow-ReadOnlySelected", filter, trace);
            CapturePackSelection(theme, "当前", "MainWindow-ActivePackSelected", filter, trace);
        }
        var manager = _services.GetRequiredService<IEditorManager>();
        if (theme is "dark" or "light" || filter == "MainWindow-WorkspaceTabs")
            CaptureWorkspaceTabs(theme, editors, manager, filter, trace);
        foreach (var info in editors)
        {
            IEditorInterface? editor = null;
            Capture(theme, info.Id.Value, info.View.FullName!, _ =>
            {
                editor = manager.Create(info.Id);
                CaptureSurface.Pump();
                _fixtures.Load(info, editor);
                return _main;
            }, filter, trace, expectedView: info.View, after: () =>
            {
                if (editor is ISaveableEditor saveable) saveable.HasUnsavedChanges = false;
                if (editor != null) manager.CloseTool(editor);
            });
        }
        if (theme is "dark" or "light" && editors.FirstOrDefault(info => info.Id.Value == "Kitbash_Editor") is { } kitbash)
            RenderKitbash(theme, kitbash, manager, filter, trace);

        var superView = editors.FirstOrDefault(info => info.Id.Value == "SuperView_Editor");
        if (superView != null && theme is "dark" or "light")
        {
            IEditorInterface? editor = null;
            Capture(theme, "SuperView_AnimationTab", superView.View.FullName!, _ =>
            {
                editor = manager.Create(superView.Id);
                CaptureSurface.Pump();
                _fixtures.Load(superView, editor);
                editor.GetType().GetProperty("SelectedTabControllerIndex")?.SetValue(editor, 1);
                CaptureSurface.Pump();
                return _main;
            }, filter, trace, expectedView: superView.View, after: () =>
            {
                if (editor != null) manager.CloseTool(editor);
            });
        }

        var animationPack = editors.FirstOrDefault(info => info.Id.Value == "AnimationPack_Editor");
        if (animationPack != null && theme is "dark" or "light")
        {
            IEditorInterface? editor = null;
            Capture(theme, "AnimationPack_InvalidFilter", animationPack.View.FullName!, _ =>
            {
                editor = manager.Create(animationPack.Id);
                CaptureSurface.Pump();
                _fixtures.Load(animationPack, editor);
                EditorFixtures.SetInvalidAnimationPackFilter(editor);
                return _main;
            }, filter, trace, expectedView: animationPack.View, after: () =>
            {
                if (editor != null) manager.CloseTool(editor);
            });
        }

        var factory = new DialogCases(_services, _main, _fixtures);
        foreach (var windowType in windows)
        {
            var viewName = windowType.FullName!;
            Capture(theme, windowType.Name, viewName, _ => factory.Create(windowType), filter, trace);
            if (windowType.Name == "SettingsWindow")
                foreach (var page in new[] { SettingsPage.Installed, SettingsPage.Browse, SettingsPage.BetterUI })
                    Capture(theme, $"SettingsWindow-{page}", viewName, _ => factory.Create(windowType, page), filter, trace);
        }
        if (theme is "dark" or "light")
            Capture(theme, "StandaloneTextEditor", typeof(Window).FullName!, _ =>
            {
                var detached = manager.CreateWindow(_fixtures.TextSample, new EditorId("XML_Editor"))
                    ?? throw new InvalidOperationException("The host could not open the text editor.");
                detached.Owner = _main;
                detached.Width = 850;
                detached.Height = 550;
                return detached;
            }, filter, trace);
    }

    private void RunShowcase(string theme, EditorInfo[] editors, Type[] windows, string? filter, BindingTrace trace)
    {
        var manager = _services.GetRequiredService<IEditorManager>();
        Capture(theme, "MainWindow-EmptyWorkspace", _main.GetType().FullName!, _ => _main, filter, trace);
        CaptureWorkspaceTabs(theme, editors, manager, filter, trace, showcase: true);
        var kitbash = editors.Single(info => info.Id.Value == "Kitbash_Editor");
        RenderKitbash(theme, kitbash, manager, filter, trace);
        var factory = new DialogCases(_services, _main, _fixtures);
        var type = windows.Single(type => type.Name == "SettingsWindow");
        if (theme == "dark")
            Capture(theme, type.Name, type.FullName!, _ => factory.Create(type), filter, trace);
        Capture(theme, "SettingsWindow-BetterUI", type.FullName!, _ => factory.Create(type, SettingsPage.BetterUI), filter, trace);
    }

    private void RenderKitbash(string theme, EditorInfo info, IEditorManager manager, string? filter, BindingTrace trace)
    {
        IEditorInterface? editor = null;
        NativeLayoutSnapshot? meshSnapshot = null;
        NativeLayoutSnapshot? skeletonSnapshot = null;
        void EnsureEditor()
        {
            if (editor != null)
                return;
            SetEnabled(false);
            editor = manager.Create(info.Id);
            CaptureSurface.Pump();
            _fixtures.Load(info, editor);
            _fixtures.SelectKitbashMesh(editor);
            CaptureSurface.Pump();
            meshSnapshot = new NativeLayoutSnapshot(_main);
            SetEnabled(true);
        }

        try
        {
            if (filter == "Kitbash-SceneMenu")
            {
                Capture(theme, filter, info.View.FullName!, _ =>
                {
                    SetEnabled(true);
                    editor = manager.Create(info.Id);
                    CaptureSurface.Pump();
                    _fixtures.Load(info, editor);
                    _fixtures.SelectKitbashMesh(editor);
                    CaptureSurface.Pump();
                    CheckSceneMenu(theme, changeSelection: false);
                    CheckSceneMenu(theme, changeSelection: true);
                    SetEnabled(false);
                    var tree = (TreeView)VisibleView("SceneExplorerView").FindName("TheTreeView");
                    var menu = (ContextMenu)tree.Resources["NodeContextMenu"];
                    if (BindingOperations.GetBinding(menu, ItemsControl.ItemsSourceProperty)?.RelativeSource?.Mode != RelativeSourceMode.FindAncestor)
                        throw new InvalidOperationException("BetterUI did not restore the original scene menu binding.");
                    SetEnabled(true);
                    _fixtures.SelectKitbashMesh(editor);
                    CaptureSurface.Pump();
                    CheckSceneMenu(theme, changeSelection: false);
                    return _main;
                }, filter, trace, expectedView: info.View);
                return;
            }
            Capture(theme, "Kitbash-EmptyScene", info.View.FullName!, _ =>
            {
                SetEnabled(true);
                editor = manager.Create(info.Id);
                return _main;
            }, filter, trace, expectedView: info.View, inspect: _ =>
            {
                var grid = (Grid)VisibleView("KitbasherView").Content;
                VerifyGroundGrid(theme, mesh: false);
                CheckKitbashMenus(theme, grid);
                var card = Named<Border>(grid, "AppearanceKitbashSidebarCard");
                var explorer = VisibleView("SceneExplorerView");
                var point = card.TranslatePoint(new Point(20, card.ActualHeight + 20), _main);
                if (Math.Abs(card.ActualHeight - explorer.ActualHeight) > 1 ||
                    grid.Children.OfType<GridSplitter>().Any(s => Grid.GetRow(s) == 3 && s.IsVisible) ||
                    grid.Children.OfType<UserControl>().Any(c => c.GetType().Name == "SceneItemEditorView" && c.IsVisible) ||
                    _main.InputHitTest(point) is not WpfGame)
                    throw new InvalidOperationException("The empty inspector still covers the scene.");
            }, after: () =>
            {
                if (editor != null)
                    manager.CloseTool(editor);
                editor = null;
            });
            string[] pages = ["Mesh", "Material", "Weighted", "Animation"];
            foreach (var page in pages)
            {
                Capture(theme, $"Kitbash-{page}Tab", info.View.FullName!, _ =>
                {
                    EnsureEditor();
                    SelectKitbashPage(page);
                    if (page == "Material")
                    {
                        var material = VisibleView("ModelMaterialView");
                        if (_fixtures.KitbashMesh(editor!).Material.LoadedFrom?.Path.EndsWith(".xml.material", StringComparison.OrdinalIgnoreCase) != true)
                            throw new InvalidOperationException("Karl Franz did not resolve the checked-out WSModel material.");
                        _materialSamples[theme] = MaterialValues.RequireKarlValues(material);
                        if (meshSnapshot != null)
                            _runtimeChecks.Add(new NativeLayoutResult(theme, "Live material ownership", meshSnapshot.CheckMaterialOwnership(material)));
                        if (theme == "dark")
                            VerifyTextureWriteback(material);
                    }
                    if (page == "Weighted")
                    {
                        var weighted = VisibleView("WeightedMaterialView");
                        var textures = NativeLayoutSnapshot.Logical(weighted).OfType<ListView>().Single(list =>
                            list.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path?.Path == "Material.TextureParameters");
                        if (textures.Parent is Expander expander)
                            expander.IsExpanded = true;
                        CaptureSurface.Pump();
                        if (!textures.IsVisible || textures.Items.Count == 0)
                            throw new InvalidOperationException("The native weighted texture parameters did not populate.");
                    }
                    return _main;
                }, filter, trace, expectedView: info.View, inspect: _ =>
                {
                    if (page == "Mesh") VerifyGroundGrid(theme, mesh: true);
                });
            }
            {
                Capture(theme, "Kitbash-NarrowInspector", info.View.FullName!, _ =>
                {
                    EnsureEditor();
                    SelectKitbashPage("Material");
                    var grid = (Grid)VisibleView("KitbasherView").Content;
                    // This sets the same two-way width used by the host splitter.
                    grid.ColumnDefinitions[2].SetCurrentValue(ColumnDefinition.WidthProperty, new GridLength(278));
                    CaptureSurface.Pump();
                    if (Math.Abs(Named<Border>(grid, "AppearanceKitbashSidebarCard").ActualWidth - 268) > 1)
                        throw new InvalidOperationException("The narrow inspector did not reach the supported minimum.");
                    MaterialValues.RequireKarlValues(VisibleView("ModelMaterialView"));
                    return _main;
                }, filter, trace, expectedView: info.View, after: () =>
                {
                    var grid = (Grid)VisibleView("KitbasherView").Content;
                    grid.ColumnDefinitions[2].SetCurrentValue(ColumnDefinition.WidthProperty, new GridLength(0.25, GridUnitType.Star));
                });
            }
            if (theme == "dark")
            {
                Capture(theme, "Kitbash-MouseClickNoBorder", info.View.FullName!, _ =>
                {
                    EnsureEditor();
                    SelectKitbashPage("Mesh");
                    var name = MeshNameInput();
                    var tab = InspectorBand().Items.OfType<TabItem>().First();
                    OffscreenInput.Click(tab);
                    CaptureSurface.Pump();
                    DemandFocus(tab, keyboard: false);
                    var button = CaptureSurface.Elements(VisibleView("MeshView")).OfType<Button>().Single(item =>
                        item.GetBindingExpression(ButtonBase.CommandProperty)?.ParentBinding.Path?.Path == "Mesh.CopyPivotToAllMeshesCommand");
                    OffscreenInput.Click(button);
                    CaptureSurface.Pump();
                    DemandFocus(button, keyboard: false);
                    OffscreenInput.Click(name);
                    CaptureSurface.Pump();
                    DemandFocus(name, keyboard: false);
                    return _main;
                }, filter, trace, expectedView: info.View);
                Capture(theme, "Kitbash-KeyboardFocusRing", info.View.FullName!, _ =>
                {
                    EnsureEditor();
                    SelectKitbashPage("Mesh");
                    var name = MeshNameInput();
                    var tab = InspectorBand().Items.OfType<TabItem>().First();
                    OffscreenInput.Click(tab);
                    CaptureSurface.Pump();
                    for (int step = 0; step < 20 && !name.IsKeyboardFocused; step++)
                    {
                        OffscreenInput.KeyPress(name, Key.Tab);
                        CaptureSurface.Pump();
                    }
                    DemandFocus(name, keyboard: true);
                    return _main;
                }, filter, trace, expectedView: info.View);

                VerifyMeshAndCaptureCards();
                Capture(theme, "Kitbash-RootOrSkeletonNode", info.View.FullName!, _ =>
                {
                    SetEnabled(false);
                    if (meshSnapshot != null)
                    {
                        _nativeChecks.Add(new NativeLayoutResult(theme, "Kitbash mesh", meshSnapshot.Check(_main)));
                        meshSnapshot = null;
                    }
                    if (editor == null)
                    {
                        editor = manager.Create(info.Id);
                        CaptureSurface.Pump();
                        _fixtures.Load(info, editor);
                    }
                    CaptureSurface.Pump();
                    var skeleton = CaptureSurface.Elements(_main).OfType<TreeViewItem>().First(item =>
                        item.DataContext is { } node && node.GetType().GetProperty("Content")?.GetValue(node)
                            is GameWorld.Core.SceneNodes.SkeletonNode);
                    _fixtures.ClearKitbashSelection(editor);
                    skeleton.SetCurrentValue(TreeViewItem.IsSelectedProperty, false);
                    skeleton.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
                    CaptureSurface.Pump();
                    skeletonSnapshot = new NativeLayoutSnapshot(_main);
                    SetEnabled(true);
                    var skeletonForm = CaptureSurface.Elements(_main).OfType<UserControl>().SingleOrDefault(element => element.IsVisible &&
                        element.GetType().FullName == "Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Skeleton.SkeletonView");
                    if (skeletonForm == null)
                        throw new InvalidOperationException("The Kitbash tree did not open the original skeleton inspector.");
                    var bones = CaptureSurface.Elements(skeletonForm).OfType<TreeView>().Single();
                    if (bones.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem root)
                    {
                        root.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
                        CaptureSurface.Pump();
                        if (root.ItemContainerGenerator.ContainerFromIndex(root.Items.Count - 1) is TreeViewItem firstBranch)
                            firstBranch.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
                    }
                    return _main;
                }, filter, trace, expectedView: info.View);
            }
            else
                VerifyMeshAndCaptureCards();
        }
        finally
        {
            if (editor != null)
            {
                SetEnabled(false);
                if (meshSnapshot != null)
                    _nativeChecks.Add(new NativeLayoutResult(theme, "Kitbash mesh", meshSnapshot.Check(_main)));
                if (skeletonSnapshot != null)
                    _nativeChecks.Add(new NativeLayoutResult(theme, "Kitbash skeleton", skeletonSnapshot.Check(_main)));
                SetEnabled(true);
                if (theme == "dark" && filter == "Kitbash-MaterialTab")
                {
                    _fixtures.ClearKitbashSelection(editor);
                    CaptureSurface.Pump();
                    CheckSharedSkeleton(VisibleView("KitbasherView"), "Kitbash");
                }
                if (editor is ISaveableEditor saveable) saveable.HasUnsavedChanges = false;
                manager.CloseTool(editor);
                CaptureSurface.Pump();
            }
        }

        void VerifyMeshAndCaptureCards()
        {
            if (editor == null)
                return;
            SetEnabled(false);
            if (meshSnapshot != null)
            {
                _nativeChecks.Add(new NativeLayoutResult(theme, "Kitbash mesh", meshSnapshot.Check(_main)));
                meshSnapshot = null;
            }
            SetEnabled(true);
            VerifyKitbashHandles(theme, editor);
            if (theme == "dark")
            {
                VerifyWorkspaceResize();
                VerifyKitbashTransitions(editor);
                VerifyInspectorTabPersistence(editor);
                VerifyMaterialVariants(editor);
                VerifyKitbashAxis(editor);
            }
            if (filter == null || "Kitbash-MaterialTab".Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                info.View.FullName!.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    SelectKitbashPage("Material");
                    CaptureCloseups(theme, "Kitbash-MaterialCards", CaptureSurface.Elements(_main).ToArray());
                }
                catch (Exception error)
                {
                    _runtimeChecks.Add(new NativeLayoutResult(theme, "Rounded material cards and single validation outline",
                        [error.GetBaseException().Message]));
                }
            }
        }

    }

    private UserControl VisibleView(string name) => CaptureSurface.Elements(_main).OfType<UserControl>()
        .Single(view => view.IsVisible && view.GetType().Name == name);

    private ScrollViewer InspectorBody() => (ScrollViewer)VisibleView("SceneItemEditorView").Content;

    private TabControl InspectorBand() => CaptureSurface.Elements(_main).OfType<TabControl>()
        .Single(control => control.IsVisible && control.Name == "AppearanceKitbashTabs");

    private TextBox MeshNameInput() => CaptureSurface.Elements(VisibleView("MeshView")).OfType<TextBox>()
        .First(box => box.IsVisible && box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path?.Path == "Mesh.ModelName");

    private static void DemandFocus(Control control, bool keyboard)
    {
        if (!control.IsKeyboardFocused || OffscreenInput.HasFocusRing(control) != keyboard)
            throw new InvalidOperationException($"Expected {control.GetType().Name} focus (keyboard={keyboard}), focus={control.IsKeyboardFocused}, ring={OffscreenInput.HasFocusRing(control)}, WPF={Keyboard.FocusedElement}, mouse={Mouse.DirectlyOver}.");
        if (!keyboard && control.Template.FindName("Chrome", control) is Border { BorderThickness.Left: > 0 } chrome &&
            chrome.BorderBrush is SolidColorBrush { Color.A: > 0 })
            throw new InvalidOperationException("A template focus border is visible during a pointer interaction.");
    }

    private void VerifyTextureWriteback(UserControl material)
    {
        var slot = CaptureSurface.Elements(material).OfType<ShaderTextureView>().First(item => item.IsVisible);
        var vm = (ShaderTextureViewModel)slot.DataContext;
        var path = CaptureSurface.Elements(slot).OfType<TextBox>().Single();
        var check = CaptureSurface.Elements(slot).OfType<CheckBox>().Single();
        var buttons = CaptureSurface.Elements(slot).OfType<Button>().ToArray();
        var original = vm.Path;
        var enabled = vm.ShouldRenderTexture;
        try
        {
            if (buttons.Length != 3 || buttons.Any(button => button.Command == null || !button.Command.CanExecute(null)))
                throw new InvalidOperationException("A native browse, preview, or clear command is unavailable.");
            vm.HandleBrowseTextureCommand.Execute(null);
            var browseExpected = _services.GetRequiredService<IPackFileService>().GetFullPath(_fixtures.TextureSample);
            if (path.Text != browseExpected || !vm.ShouldRenderTexture)
                throw new InvalidOperationException("The original browse command did not apply the fixture texture.");
            _captureTexturePreview = true;
            _previewedTexture = null;
            try { vm.HandlePreviewTextureCommand.Execute(null); }
            finally { _captureTexturePreview = false; }
            if (!ReferenceEquals(_previewedTexture, _fixtures.TextureSample))
                throw new InvalidOperationException("The preview command did not open the real texture editor for the browsed file.");
            vm.HandleClearTextureCommand.Execute(null);
            if (path.Text != "test_mask.dds")
                throw new InvalidOperationException("The original clear command did not update the visible path.");
            path.SetCurrentValue(TextBox.TextProperty, original);
            path.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            check.SetCurrentValue(ToggleButton.IsCheckedProperty, !enabled);
            if (vm.Path != original || vm.ShouldRenderTexture == enabled)
                throw new InvalidOperationException("Texture edits did not write back to the native material.");
        }
        finally
        {
            vm.Path = original;
            vm.ShouldRenderTexture = enabled;
        }
    }

    private void VerifyMaterialVariants(IEditorInterface editor)
    {
        var mesh = _fixtures.KitbashMesh(editor);
        var original = mesh.Material;
        var settings = _services.GetRequiredService<ApplicationSettingsService>().CurrentSettings;
        var game = settings.CurrentGame;
        var factory = _services.GetRequiredService<CapabilityMaterialFactory>();
        var materialFile = _services.GetRequiredService<IPackFileService>().FindFile(original.LoadedFrom!.Path)
            ?? throw new InvalidOperationException("The selected mesh has no material source file in the fixture pack.");
        var realMaterial = new WsModelMaterialFile(materialFile);
        var initialize = typeof(CapabilityMaterial).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var editCapabilities = typeof(CapabilityMaterial).GetProperty(nameof(CapabilityMaterial.Capabilities))!.SetMethod!;
        try
        {
            foreach (var variant in new[]
            {
                (CapabilityMaterialsEnum.MetalRoughPbr_Emissive, GameType.Warhammer3, "EmissiveView"),
                (CapabilityMaterialsEnum.SpecGlossPbr_Default, GameType.Warhammer2, "SpecGlossView"),
                (CapabilityMaterialsEnum.SpecGlossPbr_Advanced, GameType.Warhammer2, "AdvancedRmvMaterialView"),
                (CapabilityMaterialsEnum.MetalRoughPbr_Default, GameType.Warhammer3, "TintView")
            })
            {
                var problems = new List<string>();
                try
                {
                    settings.CurrentGame = variant.Item2;
                    var overlay = factory.CreateMaterial(variant.Item1);
                    if (variant.Item3 == "TintView")
                        editCapabilities.Invoke(overlay, [overlay.Capabilities.Append(new TintCapability()).ToArray()]);
                    initialize.Invoke(overlay, [realMaterial, mesh.RmvMaterial]);
                    mesh.Material = overlay;
                    _fixtures.SelectKitbashMesh(editor, 1);
                    _fixtures.SelectKitbashMesh(editor);
                    CaptureSurface.Pump();
                    SelectKitbashPage("Material");
                    var section = VisibleView(variant.Item3);
                    if (section.DataContext == null)
                        throw new InvalidOperationException("The native capability view did not receive its model.");
                    problems.AddRange(MaterialValues.Check(VisibleView("ModelMaterialView")));
                }
                catch (Exception error)
                {
                    problems.Add(error.GetBaseException().Message);
                }
                _runtimeChecks.Add(new NativeLayoutResult("dark", variant.Item3, problems.Distinct().ToArray()));
            }
        }
        finally
        {
            mesh.Material = original;
            settings.CurrentGame = game;
            _fixtures.SelectKitbashMesh(editor, 1);
            _fixtures.SelectKitbashMesh(editor);
            CaptureSurface.Pump();
        }
    }

    private void VerifyKitbashAxis(IEditorInterface editor)
    {
        var grid = (Grid)VisibleView("KitbasherView").Content;
        var game = CaptureSurface.Elements(grid).OfType<WpfGame>().Single();
        var axis = Named<FrameworkElement>(grid, "AppearanceKitbashAxis");
        var activate = axis.GetType().GetMethod("Activate", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Func<Point, bool>>(axis);
        var events = _services.GetRequiredService<IScopeRepository>().GetRequiredService<Shared.Core.Events.IEventHub>(editor);
        var results = new List<ViewPresetType>();
        var issues = new List<string>();
        events.Register<ChangeViewportEvent>(results, change => results.Add(change.Type));
        try
        {
            var view = game.GetComponent<ArcBallCamera>().ViewMatrix;
            var endpoints = new[] { view.Right, view.Left, view.Up, view.Down, view.Backward, view.Forward };
            for (var i = 0; i < endpoints.Length; i++)
            {
                var expected = ViewPresets.AxisToViewPreset((NavigationAxis)(i + 1));
                var point = new Point(55 - endpoints[i].X * 35, 55 - endpoints[i].Y * 35);
                results.Clear();
                if (_main.InputHitTest(axis.TranslatePoint(point, _main)) != axis || !activate(point) ||
                    results.Count != 1 || results[0] != expected)
                    issues.Add($"Axis {expected} at {point} routed to [{string.Join(", ", results)}].");
            }
            if (game.GetComponent<ViewportGizmo>().Visible || game.GetComponent<SceneInformationComponent>().Visible ||
                game.GetComponent<FpsComponent>().Visible || game.Components.Count(c => c.GetType().Name == "KitbashHud") != 1)
                issues.Add("The original and relocated viewport overlays are both active.");
        }
        finally
        {
            events.UnRegister(results);
        }
        _runtimeChecks.Add(new NativeLayoutResult("dark", "Kitbash axis hit tests and six view events", issues.ToArray()));
    }

    private void VerifyWorkspaceResize()
    {
        var grid = (Grid)VisibleView("KitbasherView").Content;
        var split = grid.Children.OfType<GridSplitter>().Single(item => Grid.GetColumn(item) == 1);
        var axis = grid.ColumnDefinitions.Cast<ColumnDefinition>().Select(column => column.Width).ToArray();
        var start = grid.ColumnDefinitions[2].ActualWidth;
        var width = _main.Width;
        var game = CaptureSurface.Elements(grid).OfType<WpfGame>().Single();
        var initialViewport = game.RenderSize;
        var animation = Named<ToggleButton>(grid, "AppearanceKitbashAnimationBar");
        var initiallyExpanded = animation.IsChecked;
        var issues = new List<string>();
        try
        {
            split.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            split.RaiseEvent(new DragDeltaEventArgs(-28, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            split.RaiseEvent(new DragCompletedEventArgs(-28, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            CaptureSurface.Pump();
            if (Math.Abs(grid.ColumnDefinitions[2].ActualWidth - start) < 4)
                issues.Add("The native splitter did not move during the drag test.");
            CheckEdge();
            animation.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            var toggle = Named<ToggleButton>(grid, "AppearanceKitbashSelectorToggle");
            var wasOpen = toggle.IsChecked;
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            CaptureSurface.Pump();
            CheckEdge();
            if (initialViewport != game.RenderSize)
                issues.Add("The animation controls resized the 3D scene.");
            CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(), Path.Combine(output, "viewport", "expanded.png"));
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, wasOpen);
            _main.Width = width - 96;
            CaptureSurface.Pump();
            CheckEdge();
            _main.Width = 1080;
            CaptureSurface.Pump();
            CheckEdge();
            if (!Named<StackPanel>(grid, "AppearanceKitbashTransport").IsVisible)
                issues.Add("The floating inspector interfered with animation expansion.");
            var topTray = Named<Border>(grid, "AppearanceKitbashTools");
            CheckToolbarHandle(topTray, Named<Button>(grid, "AppearanceKitbashHandleTools"), issues);
            var band = ((ToolBarTray)topTray.Child).ToolBars.Single();
            var slot = (Grid)band.Template.FindName("OverflowSlot", band);
            if (band.HasOverflowItems && (!slot.IsVisible || slot.ActualWidth < 24 ||
                slot.TranslatePoint(new Point(slot.ActualWidth, 0), topTray).X > topTray.ActualWidth))
                issues.Add($"The overflow button is not accessible in the toolbar. Slot {slot.RenderSize} at {slot.TranslatePoint(new Point(), topTray)}, card {topTray.RenderSize}.");
            CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(), Path.Combine(output, "viewport", "narrow.png"));
        }
        finally
        {
            animation.SetCurrentValue(ToggleButton.IsCheckedProperty, initiallyExpanded);
            _main.Width = width;
            for (var i = 0; i < axis.Length; i++)
                grid.ColumnDefinitions[i].SetCurrentValue(ColumnDefinition.WidthProperty, axis[i]);
            CaptureSurface.Pump();
        }
        _runtimeChecks.Add(new NativeLayoutResult("dark", "Workspace splitter drag and window resize", issues.Distinct().ToArray()));

        void CheckEdge()
        {
            var visuals = CaptureSurface.Elements(_main).ToArray();
            var card = visuals.OfType<Border>().Single(item => item.Name == "AppearanceKitbashSidebarCard");
            var edge = BoundsInMain(split).Right;
            var startX = BoundsInMain(card).Left;
            if (Math.Abs(startX - edge) * VisualTreeHelper.GetDpi(card).DpiScaleX > 1.01)
                issues.Add($"Floating inspector started at {startX:F2}, splitter ended at {edge:F2}.");
            issues.AddRange(LayoutAudit.CheckKitbashViewport(_main, CaptureSurface.Elements(grid).Where(item => item.IsVisible).ToArray()));
        }
    }

    private void VerifyKitbashTransitions(IEditorInterface editor)
    {
        var body = InspectorBody();
        var native = (ContentControl)body.Content;
        var band = InspectorBand();
        var descriptor = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(ContentControl));
        var issues = new List<string>();
        var notifications = 0;
        var frames = 0;
        EventHandler contentChanged = (_, _) =>
        {
            notifications++;
            if (body.Opacity != 0 || body.IsHitTestVisible)
                issues.Add("The current editor changed before the body was synchronously masked.");
        };
        EventHandler rendered = (_, _) =>
        {
            frames++;
            if (body.Opacity == 0 || native.Content == null)
                return;
            var realized = CaptureSurface.Elements(native).OfType<UserControl>().FirstOrDefault();
            if (realized == null || !ReferenceEquals(realized.DataContext, native.Content) ||
                realized.GetType().Name == "MeshEditorView" && (!band.IsVisible ||
                    ((DockPanel)realized.Content).Children.OfType<UserControl>().Count(section => section.IsVisible) != 1))
                issues.Add("A frame exposed a stale or unadapted Kitbash inspector.");
        };
        descriptor.AddValueChanged(native, contentChanged);
        CompositionTarget.Rendering += rendered;
        try
        {
            var grid = (Grid)VisibleView("KitbasherView").Content;
            var card = Named<Border>(grid, "AppearanceKitbashSidebarCard");
            var height = card.ActualHeight;
            var hub = _services.GetRequiredService<IScopeRepository>().GetRequiredService<Shared.Core.Events.IEventHub>(editor);
            hub.Publish(new Editors.KitbasherEditor.Events.SceneNodeSelectedEvent([]));
            CaptureSurface.Pump();
            if (body.IsVisible || Grid.GetRowSpan(card) != 1 || card.ActualHeight >= height)
                issues.Add("Clearing the selection did not collapse the property area.");
            hub.Publish(new Editors.KitbasherEditor.Events.SceneNodeSelectedEvent([_fixtures.KitbashMesh(editor)]));
            CaptureSurface.Pump();
            if (!body.IsVisible || Grid.GetRowSpan(card) != 3 || Math.Abs(card.ActualHeight - height) > 1)
                issues.Add("Selecting a mesh did not restore the inspector to the previous size.");
            _fixtures.SelectKitbashMesh(editor, 1);
            _fixtures.SelectKitbashMesh(editor, 2);
            CaptureSurface.Pump();
            _fixtures.SelectKitbashMesh(editor);
            CaptureSurface.Pump();
            if (notifications < 3 || frames == 0 || body.Opacity != 1 || !body.IsHitTestVisible || !ReferenceEquals(InspectorBand(), band))
                issues.Add($"Incomplete inspector transition run: {notifications} changes, {frames} frames.");
        }
        finally
        {
            CompositionTarget.Rendering -= rendered;
            descriptor.RemoveValueChanged(native, contentChanged);
        }
        _runtimeChecks.Add(new NativeLayoutResult("dark", "Inspector transition frames", issues.Distinct().ToArray()));
    }

    private void VerifyInspectorTabPersistence(IEditorInterface editor)
    {
        var issues = new List<string>();
        var first = _fixtures.KitbashMesh(editor);
        var other = _fixtures.KitbashMesh(editor, 1);
        var originalShader = other.Material;
        var originalBinary = first.RmvMaterial;
        try
        {
            SelectKitbashPage("Material");
            SelectMesh(1);
            Expect("Material", "mesh switch");
            var model = VisibleView("ModelMaterialView");
            var shader = CaptureSurface.Elements(model).OfType<ComboBox>().Single(combo => combo.IsVisible);
            var variant = CapabilityMaterialsEnum.MetalRoughPbr_Emissive;
            if (!shader.Items.Contains(variant))
                throw new InvalidOperationException("The fixture has no alternate shader selection.");
            shader.SetCurrentValue(Selector.SelectedItemProperty, variant);
            CaptureSurface.Pump();
            if (other.Material.Type != variant || ReferenceEquals(VisibleView("ModelMaterialView").DataContext, model.DataContext))
                issues.Add("The shader switch did not recreate the native material view-model.");
            Expect("Material", "shader switch");

            SelectKitbashPage("Animation");
            SelectMesh(0);
            Expect("Animation", "mesh switch");
            SelectMesh(1);
            SelectKitbashPage("Weighted");
            first.RmvMaterial = new DecalMaterial { ModelName = originalBinary.ModelName };
            SelectMesh(0);
            Expect("Mesh", "mesh without weighted material");
            if (InspectorBand().Items.OfType<TabItem>().Single(item => Equals(item.Tag, "Weighted")).IsVisible)
                issues.Add("The real native selection still exposes an unavailable weighted material.");
        }
        catch (Exception error)
        {
            issues.Add(error.GetBaseException().Message);
        }
        finally
        {
            other.Material = originalShader;
            first.RmvMaterial = originalBinary;
            SelectMesh(1);
            SelectMesh(0);
            SelectKitbashPage("Mesh");
        }
        _runtimeChecks.Add(new NativeLayoutResult("dark", "Inspector tabs survive mesh and shader changes", issues.ToArray()));

        void SelectMesh(int index)
        {
            _fixtures.SelectKitbashMesh(editor, index);
            CaptureSurface.Pump();
        }

        void Expect(string tag, string stage)
        {
            var selected = (InspectorBand().SelectedItem as TabItem)?.Tag;
            if (!Equals(selected, tag))
                issues.Add($"After {stage}: expected {tag}, selected {selected}.");
        }
    }

    private void SelectKitbashPage(string page)
    {
        var tabs = InspectorBand();
        var item = tabs.Items.OfType<TabItem>().Single(tab => Equals(tab.Tag, page));
        if (item.Visibility != Visibility.Visible)
            throw new InvalidOperationException($"The expected Kitbash inspector tab is unavailable: {page}");
        tabs.SelectedItem = item;
        CaptureSurface.Pump();
        var mesh = CaptureSurface.Elements(_main).OfType<UserControl>().Single(view =>
            view.IsVisible && view.GetType().Name == "MeshEditorView");
        var visibleSections = ((DockPanel)mesh.Content).Children.OfType<UserControl>().Count(section => section.IsVisible);
        if (!item.IsSelected || visibleSections != 1)
            throw new InvalidOperationException($"Kitbash did not display exactly one native section for {page}.");
    }

    private void CaptureWorkspaceTabs(string theme, EditorInfo[] editors, IEditorManager manager, string? filter, BindingTrace trace,
        bool showcase = false)
    {
        var opened = new List<IEditorInterface>();
        Capture(theme, showcase ? "MainWindow-MultiTab" : "MainWindow-WorkspaceTabs", _main.GetType().FullName!, _ =>
        {
            if (showcase)
            {
                var tree = CaptureSurface.Elements(_main).OfType<TreeView>().Single(control => control.Name == "tvParameters");
                if (tree.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem first)
                    first.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
            }
            string[] ids = showcase ? ["XML_Editor", "Texture_Editor", "Kitbash_Editor"] : ["XML_Editor", "Texture_Editor"];
            foreach (var id in ids)
            {
                var info = editors.Single(editor => editor.Id.Value == id);
                var model = manager.Create(info.Id);
                opened.Add(model);
                CaptureSurface.Pump();
                _fixtures.Load(info, model);
                if (id == "Kitbash_Editor")
                    _fixtures.SelectKitbashMesh(model);
                if (id == "XML_Editor" && model is ISaveableEditor saveable)
                    saveable.HasUnsavedChanges = true;
            }
            CaptureSurface.Pump();
            VerifyWorkspaceTabSwitch(theme);
            return _main;
        }, filter, trace, after: () =>
        {
            foreach (var model in opened)
            {
                if (model is ISaveableEditor saveable) saveable.HasUnsavedChanges = false;
                manager.CloseTool(model);
            }
        });
    }

    private void VerifyWorkspaceTabSwitch(string theme)
    {
        var tabs = (TabControl)_main.FindName("EditorsTabControl");
        var selected = tabs.SelectedIndex;
        var issues = new List<string>();
        var card = Named<Border>(_main, "AppearanceWorkspaceCard");
        var original = BoundsInMain(card);
        var cache = (Panel)tabs.Template.FindName("PART_ItemsHolder", tabs);
        var first = (TabItem)tabs.ItemContainerGenerator.ContainerFromIndex(0);
        var second = (TabItem)tabs.ItemContainerGenerator.ContainerFromIndex(1);
        var active = (TabItem)tabs.ItemContainerGenerator.ContainerFromIndex(selected);
        Border Face(TabItem tab) => (Border)tab.Template.FindName("WorkspaceTabFace", tab);
        try
        {
            tabs.SetCurrentValue(Selector.SelectedIndexProperty, 0);
            CaptureSurface.Pump();
            var frame = Named<Border>(_main, "AppearanceWorkspaceSurfaceBounds");
            var workspace = (Border)tabs.Template.FindName("Border", tabs);
            if (tabs.SelectedIndex != 0 || Math.Abs(frame.ActualWidth - workspace.ActualWidth) > 1 ||
                BoundsInMain(card) != original || !original.Contains(BoundsInMain(Face(first))) ||
                !Equals(Face(first).Background, first.FindResource("Appearance.WorkspaceTabFill")))
                issues.Add("Switching to the first document moved the card or lost the selection.");
        }
        finally
        {
            tabs.SetCurrentValue(Selector.SelectedIndexProperty, selected);
            CaptureSurface.Pump();
        }
        if (BoundsInMain(card) != original || tabs.Template.FindName("PART_ItemsHolder", tabs) != cache ||
            !active.IsSelected || first.Template.FindName("WorkspaceDirty", first) is not Ellipse { IsVisible: true } ||
            !CaptureSurface.Elements(first).OfType<Button>().Any(close => close.IsVisible && close.Command != null))
            issues.Add("The workspace layout, cache, unsaved indicator or close command changed.");
        try
        {
            OffscreenInput.MoveTo(first);
            _main.UpdateLayout();
            var gap = BoundsInMain(Face(second)).Left - BoundsInMain(Face(first)).Right;
            if (!first.IsMouseOver || first.IsSelected || Math.Abs(gap - 2) > 0.75 ||
                !Equals(Face(first).Background, Face(active).Background) ||
                !Equals(first.Foreground, first.FindResource("Appearance.Muted")) ||
                !Equals(active.Foreground, active.FindResource("Appearance.Text")))
                issues.Add($"Hover and selection should share a rounded fill, with different text colors and a 2 DIP gap ({gap:F2}).");
            var strip = new Rect(original.Left - 3, original.Top - 3, original.Width + 6, BoundsInMain(Face(first)).Bottom - original.Top + 18);
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), strip,
                Path.Combine(output, "workspace", $"{theme}-tabs.png"));
        }
        finally
        {
            OffscreenInput.MoveTo(tabs);
            _main.UpdateLayout();
        }
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Workspace tabs inside card", issues.ToArray()));
    }

    private void CapturePackSelection(string theme, string suffix, string name, string? filter, BindingTrace trace)
    {
        TreeViewItem? row = null;
        Capture(theme, name, _main.GetType().FullName!, _ =>
        {
            var browser = CaptureSurface.Elements(_main).OfType<PackFileBrowserView>().Single(control => control.IsVisible);
            var tree = (TreeView)browser.FindName("tvParameters");
            row = CaptureSurface.Elements(tree).OfType<TreeViewItem>().First(item =>
                item.DataContext is RootTreeNode root && (suffix == "当前" ? root.IsMainEditabelPack : root.Owner.IsReadOnly));
            row.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
            if (!row.IsSelected)
                throw new InvalidOperationException($"The pack tree did not select [{suffix}].");
            return _main;
        }, filter, trace, after: () => row?.SetCurrentValue(TreeViewItem.IsSelectedProperty, false));
    }

    private void Capture(string theme, string name, string view, Func<string, Window> create, string? filter, BindingTrace trace,
        Type? expectedView = null, Action? after = null, Action<Window>? inspect = null,
        Func<(FrameworkElement Element, Point Origin)?>? popup = null)
    {
        if (filter != null && !name.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
            !view.Contains(filter, StringComparison.OrdinalIgnoreCase))
            return;

        Console.WriteLine($"CAPTURE {theme} {name} {view}");
        trace.Clear();
        _windowErrors.Clear();
        Window? window = null;
        string? relative = null;
        string[] issues = [];
        string[] layoutIssues = [];
        string[] paletteIssues = [];
        string? error = null;
        string[] viewports = [];
        PackContrast[] contrast = [];
        var (width, height) = (0, 0);
        try
        {
            window = create(theme);
            if (!ReferenceEquals(window, _main))
                CaptureSurface.ShowDialogOffscreen(window);
            CaptureSurface.Pump();
            inspect?.Invoke(window);

            var nodes = CaptureSurface.Elements(window).ToArray();
            VerifyViewportGrids(nodes, true, name);
            foreach (var band in nodes.Where(n => n is ToolBar || n.Name == "AppearanceSceneTools"))
                if (CaptureSurface.Elements(band).OfType<Separator>().Any(s => s.IsVisible))
                    throw new InvalidOperationException($"Visible toolbar divider in {name} ({band.Name}).");
            if (expectedView != null && !nodes.Any(node => expectedView.IsInstanceOfType(node) && node.IsVisible))
                throw new InvalidOperationException($"The editor did not materialize its registered view {expectedView.FullName}.");

            contrast = LayoutAudit.PackSuffixes(nodes).ToArray();
            var contrastIssues = contrast.Where(item => item.Ratio is null or < 4.5)
                .Select(item => $"LowContrast {item.Label} {item.Ratio:F2}:1 (fg={item.Foreground}, bg={item.Background})");
            layoutIssues = LayoutAudit.Scan(window, nodes).Distinct().ToArray();
            var flyout = popup?.Invoke();
            var colors = PaletteAudit.Scan(window, nodes, dark: theme != "light").Concat(contrastIssues);
            if (flyout is { Element: var content })
                colors = colors.Concat(PaletteAudit.Scan(content, CaptureSurface.Elements(content), dark: theme != "light"));
            paletteIssues = colors.Distinct().ToArray();
            issues = layoutIssues.Concat(paletteIssues).Concat(trace.Errors).Distinct().ToArray();
            var file = Path.Combine(theme, SafeFileName(showcase ? name : name + "-" + view) + ".png");
            (width, height, viewports) = CaptureSurface.Save(window, nodes, Path.Combine(output, file),
                showcase && !ReferenceEquals(window, _main) ? _main : null, flyout);
            relative = file;
            if (showcase && ReferenceEquals(window, _main))
            {
                if (visual)
                    CaptureVisualCloseups(theme, name);
                else if (batch)
                    CaptureBatchCloseups(theme, name);
                else if (!documents && !dialogBatch)
                    CaptureCloseups(theme, name, nodes);
            }
            if (theme == "dark" && (visual || batch))
                CheckScenePanels(window, name);
            if (_windowErrors.Count > 0)
                error = string.Join(Environment.NewLine, _windowErrors.Distinct());
        }
        catch (Exception exception)
        {
            error = exception.GetBaseException().ToString();
            Console.Error.WriteLine(error.Split(Environment.NewLine)[0]);
        }
        finally
        {
            try
            {
                if (window != null && !ReferenceEquals(window, _main))
                    window.Close();
                after?.Invoke();
                CaptureSurface.Pump();
            }
            catch (Exception exception)
            {
                error = string.Join(Environment.NewLine, error, exception.GetBaseException().ToString());
            }
        }
        _cases.Add(new RenderCase(theme, name, view, relative, width, height, viewports, contrast, layoutIssues, paletteIssues, issues, error));
    }

    private void CaptureCloseups(string theme, string name, FrameworkElement[] nodes)
    {
        var label = theme == "dark" ? "Dark" : "Light";
        if (theme == "dark" && name == "MainWindow-EmptyWorkspace")
            CaptureGutter(left: true, empty: true, Save);
        if (theme == "dark" && name == "MainWindow-MultiTab")
        {
            CaptureGutter(left: true, empty: false, Save);
            CaptureGutter(left: false, empty: false, Save);
        }
        if (name == "Kitbash-AnimationTab")
        {
            CaptureAnimation(theme, Save);
            return;
        }
        if (name == "Kitbash-MaterialCards")
        {
            CaptureCards(ShaderInput());
            return;
        }
        if (name != "Kitbash-MaterialTab")
            return;

        var shader = ShaderInput();
        CaptureDropdown(shader);
        if (theme == "dark")
            WithSplitterDrag(-96, 62, -52, () => { });

        void CaptureDropdown(ComboBox input)
        {
            var popup = input.Template.FindName("PART_Popup", input) as Popup ??
                throw new InvalidOperationException("Missing shader ComboBox popup.");
            var animation = popup.PopupAnimation;
            try
            {
                popup.PopupAnimation = PopupAnimation.None;
                input.SetCurrentValue(ComboBox.IsDropDownOpenProperty, true);
                CaptureSurface.Pump();
                if (!input.IsDropDownOpen || !popup.IsOpen || popup.Child is not FrameworkElement flyout ||
                    PresentationSource.FromVisual(flyout) == PresentationSource.FromVisual(_main))
                    throw new InvalidOperationException("The live shader dropdown did not open.");

                var options = CaptureSurface.Elements(flyout).OfType<ComboBoxItem>().Where(item => item.IsVisible).ToArray();
                var selected = options.Single(item => item.IsSelected);
                var hovered = options.First(item => !item.IsSelected);
                OffscreenInput.Hover(hovered, popup, _main);
                if (selected.Template.FindName("SelectedPill", selected) is not Rectangle
                        { IsVisible: true, Width: 3, Height: 14, RadiusX: 1.5 } pill ||
                    !Equals(pill.Fill, _main.FindResource("Appearance.Focus")) ||
                    selected.Template.FindName("ComboItemFace", selected) is not Border
                        { Background: SolidColorBrush { Color.A: 0 } } ||
                    !hovered.IsMouseOver ||
                    hovered.Template.FindName("SelectedPill", hovered) is not Rectangle { IsVisible: false } ||
                    hovered.Template.FindName("ComboItemFace", hovered) is not Border { CornerRadius.TopLeft: 4 } face ||
                    !Equals(face.Background, _main.FindResource("Appearance.Hover")))
                    throw new InvalidOperationException($"Selected and hovered dropdown styling was not distinct. Selected highlighted={selected.IsHighlighted}, hovered={hovered.IsMouseOver}, highlighted={hovered.IsHighlighted}, captured={Mouse.Captured}.");

                _runtimeChecks.Add(new NativeLayoutResult(theme, "Dropdown selected pill and distinct pointer hover", []));
            }
            finally
            {
                input.SetCurrentValue(ComboBox.IsDropDownOpenProperty, false);
                popup.PopupAnimation = animation;
                CaptureSurface.Pump();
            }
        }

        void CaptureCards(ComboBox input)
        {
            var tabs = (TabControl)_main.FindName("EditorsTabControl");
            var editor = (IEditorInterface)tabs.SelectedItem;
            var mesh = _fixtures.KitbashMesh(editor);
            var nativeMaterial = mesh.Material;
            try
            {
                input.SetCurrentValue(Selector.SelectedItemProperty, CapabilityMaterialsEnum.MetalRoughPbr_Emissive);
                CaptureSurface.Pump();
                if (mesh.Material.Type != CapabilityMaterialsEnum.MetalRoughPbr_Emissive)
                    throw new InvalidOperationException("The real shader switching path did not load the emissive cards.");
                var cards = new[] { VisibleView("MetalRoughView"), VisibleView("BloodView"), VisibleView("EmissiveView") };
                foreach (var card in cards)
                {
                    var section = CaptureSurface.Elements(card).OfType<Expander>().Single(expander =>
                        expander.Template.FindName("AppearanceSectionCard", expander) is Border { CornerRadius.TopLeft: 8 });
                    section.SetCurrentValue(Expander.IsExpandedProperty, true);
                }
                WithSplitterDrag(-132, null, null, () =>
                {
                    var captionIssues = LayoutAudit.MaterialAttributeCaptions(cards[2]).ToArray();
                    if (captionIssues.Length > 0)
                        throw new InvalidOperationException(string.Join("; ", captionIssues));
                    var firstFields = CaptureSurface.Elements(cards[2]).OfType<AeAttribute>().Where(field => field.IsVisible).Take(3).ToArray();
                    if (firstFields.Length != 3 || firstFields.Any(field =>
                        field.FindName("Text") is not TextBlock caption || DockPanel.GetDock(caption) != Dock.Left))
                        throw new InvalidOperationException($"The standard-width emissive texture and direction captions did not stay inline. Inspector {InspectorBody().ActualWidth}, fields {string.Join(", ", firstFields.Select(f => f.ActualWidth))}.");
                    var error = CaptureSurface.Elements(cards[1]).OfType<TextBox>().Single(box =>
                        Validation.GetHasError(box) && box.DataContext is ShaderTextureViewModel);
                    if (Validation.GetErrorTemplate(error) != null ||
                        error.Template.FindName("Chrome", error) is not Border { BorderThickness: var thickness } chrome ||
                        thickness != new Thickness(1) || !Equals(chrome.BorderBrush, _main.FindResource("Appearance.Danger")) ||
                        AdornerLayer.GetAdornerLayer(error)?.GetAdorners(error)?.Length > 0)
                        throw new InvalidOperationException("Expected exactly one template validation outline for the missing blood texture.");
                    var area = Bounds(cards[0]);
                    var viewport = Bounds(InspectorBody());
                    area.Union(Bounds(cards[2]));
                    if (Bounds(error).Bottom > viewport.Bottom || Bounds(cards[2]).Top + 62 > viewport.Bottom)
                        throw new InvalidOperationException("The blood validation sample or the emissive card was outside the inspector viewport.");
                    area = Rect.Intersect(area, viewport);
                    area.Inflate(5, 4);
                    if (area.IsEmpty)
                        throw new InvalidOperationException("The material card sample is outside the inspector.");
                    _runtimeChecks.Add(new NativeLayoutResult(theme, "Rounded material cards and single validation outline", []));
                });
            }
            finally
            {
                mesh.Material = nativeMaterial;
                _fixtures.SelectKitbashMesh(editor, 1);
                _fixtures.SelectKitbashMesh(editor);
                CaptureSurface.Pump();
            }
        }

        Rect Bounds(FrameworkElement element) => element.TransformToAncestor(_main)
            .TransformBounds(new Rect(new Point(), element.RenderSize));

        ComboBox ShaderInput() => CaptureSurface.Elements(VisibleView("ModelMaterialView")).OfType<ComboBox>().Single(box => box.IsVisible);

        void Save(string file, Rect area, FrameworkElement? popupContent = null, Point popupOrigin = default)
        {
            var relative = Path.Combine("closeups", $"Closeup-{file}-{label}.png");
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), area, Path.Combine(output, relative), popupContent, popupOrigin);
            _closeups.Add(relative);
        }
    }

    private void WithSplitterDrag(double up, double? down, double? finalUp, Action capture)
    {
        var grid = (Grid)VisibleView("KitbasherView").Content;
        var splitter = grid.Children.OfType<GridSplitter>().Single(item => Grid.GetRow(item) == 3);
        if (grid.RowDefinitions.Count != 7 || splitter.ResizeBehavior != GridResizeBehavior.PreviousAndNext)
            throw new InvalidOperationException("The floating Kitbash inspector lost its row splitter.");
        var rows = grid.RowDefinitions.Cast<RowDefinition>().Select(row => row.Height).ToArray();
        try
        {
            Drag(up);
            if (down is double distance)
                Drag(distance);
            if (finalUp is double final)
                Drag(final);
            capture();
            if (down.HasValue)
                _runtimeChecks.Add(new NativeLayoutResult("dark", "Horizontal inspector splitter moves both ways with no tab gap", []));
        }
        finally
        {
            for (var index = 0; index < rows.Length; index++)
                grid.RowDefinitions[index].SetCurrentValue(RowDefinition.HeightProperty, rows[index]);
            CaptureSurface.Pump();
        }

        void Drag(double distance)
        {
            var previous = grid.RowDefinitions[2].ActualHeight;
            var previousInspector = grid.RowDefinitions[4].ActualHeight;
            splitter.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            splitter.RaiseEvent(new DragDeltaEventArgs(0, distance) { RoutedEvent = Thumb.DragDeltaEvent });
            splitter.RaiseEvent(new DragCompletedEventArgs(0, distance, false) { RoutedEvent = Thumb.DragCompletedEvent });
            CaptureSurface.Pump();
            var moved = grid.RowDefinitions[2].ActualHeight - previous;
            var body = InspectorBody();
            var tabs = InspectorBand();
            var gap = body.TranslatePoint(new Point(), grid).Y - tabs.TranslatePoint(new Point(0, tabs.ActualHeight), grid).Y;
            if (Math.Sign(moved) != Math.Sign(distance) || Math.Abs(moved) < 4 ||
                Math.Abs(grid.RowDefinitions[4].ActualHeight - previousInspector + moved) > 1 ||
                Math.Abs(gap) > 0.5)
                throw new InvalidOperationException($"Horizontal splitter delta={distance:F0}, outliner moved={moved:F1}, gap={gap:F1}.");
        }
    }

    private void LoadDictionaries()
    {
        var merged = _app.Resources.MergedDictionaries;
        foreach (var path in new[] { "ColourDictionaries/DarkTheme.xaml", "ControlColours.xaml", "Controls.xaml" })
            merged.Add(new ResourceDictionary { Source = new Uri("/AssetEditor;component/Themes/" + path, UriKind.Relative) });
        merged.Add(new ResourceDictionary
        {
            Source = new Uri("/Shared.Ui;component/Common/ValueConverters/CommonConverters.xaml", UriKind.Relative),
        });
    }

    private void SetAppearance(string preset, string density)
    {
        var store = _services.GetRequiredService<ApplicationSettingsService>();
        var settings = store.GetPluginSettings("better-ui", _settingsType);
        foreach (var (name, value) in new[] { ("Preset", preset), ("Density", density) })
        {
            var property = _settingsType.GetProperty(name)!;
            property.SetValue(settings, Enum.Parse(property.PropertyType, value));
        }
        _theme.GetType().GetMethod("Apply")!.Invoke(_theme, [settings]);
        DemandActiveTheme();
    }

    private void SetEnabled(bool enabled)
    {
        var store = _services.GetRequiredService<ApplicationSettingsService>();
        var settings = store.GetPluginSettings("better-ui", _settingsType);
        _settingsType.GetProperty("Enabled")!.SetValue(settings, enabled);
        _theme.GetType().GetMethod("Apply")!.Invoke(_theme, [settings]);
        CaptureSurface.Pump();
        VerifyViewportGrids(CaptureSurface.Elements(_main), enabled);
        if (enabled)
            DemandActiveTheme();
        else
        {
            var result = _theme.GetType().GetProperty("LastResult")!.GetValue(_theme)!;
            if (result.GetType().GetProperty("State")!.GetValue(result)?.ToString() != "Native")
                throw new InvalidOperationException($"The plugin did not restore the native appearance: {result}");
        }
    }

    private void DemandActiveTheme()
    {
        var result = _theme.GetType().GetProperty("LastResult")!.GetValue(_theme)!;
        if (result.GetType().GetProperty("State")!.GetValue(result)?.ToString() != "Applied")
            throw new InvalidOperationException($"The plugin rejected the theme: {result}");
    }

    private static bool IsCoreEditor(EditorInfo item) =>
        new[] { "Skeleton", "Super", "Kitbash", "Keyframe", "Audio Editor", "Texture", "Text Editor" }
            .Any(prefix => item.DisplayName.Contains(prefix, StringComparison.OrdinalIgnoreCase));

    private static string SafeFileName(string value) =>
        string.Concat(value.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-'));

    private sealed class RenderApplication : Application, IAssetEditorMain
    {
        public IServiceProvider ServiceProvider { get; set; } = null!;
    }

    private sealed record RenderCase(string Theme, string Name, string View, string? Image, int Width, int Height,
        string[] Viewports, PackContrast[] PackContrast, string[] LayoutIssues, string[] PaletteIssues, string[] Issues, string? Error);
    private sealed record NativeLayoutResult(string Theme, string Editor, string[] Issues);
}
