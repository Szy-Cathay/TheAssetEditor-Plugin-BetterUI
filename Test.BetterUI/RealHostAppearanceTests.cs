using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace Test.Appearance;

[Explicit("Requires locally built Release AssetEditor host and Test.BetterUI.Renderer")]
public class RealHostAppearanceTests
{
    [Test]
    public Task Karl_Franz_inspector_preserves_native_values_and_layout_during_real_WPF_input() => Run("--showcase");

    [Test]
    public Task Animation_editors_preserve_native_workflows_and_restore_layout_in_the_real_host() => Run("--batch1");

    [TestCase("BmdEditor", 2)]
    [TestCase("CscEditor", 2)]
    [TestCase("VfxEditor", 5)]
    [TestCase("TexturePreview", 2)]
    [TestCase("TwuiEditor", 0)]
    public Task Visual_editors_style_the_real_view_and_restore_native_layout(string view, int closeups) =>
        Run("--batch2", view, closeups);

    [Test]
    public Task Live_visual_tabs_open_switch_close_and_restore_after_appearance_is_enabled() => Run("--batch2-live");

    [TestCase("TextEditor", 4)]
    [TestCase("AnimationPack", 2)]
    [TestCase("MetaEditor", 2)]
    [TestCase("AudioEditor", 8)]
    [TestCase("AudioExplorer", 2)]
    [TestCase("CampaignAnimSet", 2)]
    [TestCase("MusicProject", 28)]
    [TestCase("MusicDat", 20)]
    [TestCase("AnimationBatchExporter", 2)]
    public Task Document_editor_opens_with_appearance_enabled_and_restores_native_layout(string view, int renders) =>
        Run("--batch3a", view, renders);

    [TestCase("AudioEditor-MenuOpen", 2)]
    [TestCase("AnimationBatchExporter", 2)]
    [TestCase("SettingsWindow", 8)]
    [TestCase("AboutWindow", 2)]
    [TestCase("SaveDialogWindow", 2)]
    [TestCase("ImportWindow", 2)]
    [TestCase("ExportWindow", 2)]
    [TestCase("MeshFitterWindow", 2)]
    [TestCase("ReRiggingWindow", 2)]
    [TestCase("RetargetBoneMappingWindow", 2)]
    [TestCase("PackFileBrowserWindow", 2)]
    [TestCase("SavePackFileWindow", 2)]
    [TestCase("TextInputWindow", 2)]
    [TestCase("CommonDialogs", 12)]
    public Task Dialogs_and_editor_polish_apply_and_restore_in_both_themes(string view, int renders) =>
        Run("--batch3b", view, renders);

    private static async Task Run(string suite, string? view = null, int closeups = 0)
    {
        var configuration = typeof(RealHostAppearanceTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var hostRoot = Metadata("AppearanceHostRoot");
        var repoRoot = Path.GetFullPath(Metadata("AppearanceRepoRoot"));
        var runner = Path.Combine(repoRoot, "Test.BetterUI.Renderer", "bin", configuration, "net10.0-windows", "Test.BetterUI.Renderer.exe");
        var host = Path.Combine(hostRoot, "AssetEditor", "bin", "Release", "net10.0-windows");
        var output = Path.Combine(repoRoot, ".local", "appearance-qa", "runtime-tests", Guid.NewGuid().ToString("N"));
        Assert.That(File.Exists(runner), Is.True, $"Build the renderer before running the real host test: {runner}");

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(runner)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            },
        };
        foreach (var argument in new[] { host, Metadata("AppearancePluginOutputFolder"), output, suite })
            process.StartInfo.ArgumentList.Add(argument);
        if (view != null)
            process.StartInfo.ArgumentList.Add(view);
        Assert.That(process.Start(), Is.True);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(110));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new AssertionException($"The real host run timed out. Artifacts: {output}");
        }
        var diagnostics = $"Artifacts: {output}\n{await stdout}\n{await stderr}";
        Assert.That(process.ExitCode, Is.Zero, diagnostics);
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "report.json")));
        var checks = report.RootElement.GetProperty("RuntimeChecks").EnumerateArray().ToArray();
        var names = checks.Select(check => check.GetProperty("Editor").GetString());
        if (suite is "--batch3a" or "--batch3b")
        {
            if (view == "SettingsWindow" && Version.Parse(report.RootElement.GetProperty("Host").GetString()!) >= new Version(0, 81))
                closeups = 14;
            var cases = report.RootElement.GetProperty("Cases").EnumerateArray().ToArray();
            var restores = report.RootElement.GetProperty("NativeRestores").EnumerateArray().ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(cases, Has.Length.EqualTo(closeups));
                Assert.That(cases.Select(item => item.GetProperty("Theme").GetString()), Does.Contain("dark").And.Contain("light"));
                Assert.That(cases.All(item => item.GetProperty("Width").GetInt32() == 1600 &&
                    item.GetProperty("Height").GetInt32() == 900 && item.GetProperty("LayoutIssues").GetArrayLength() == 0 &&
                    item.GetProperty("PaletteIssues").GetArrayLength() == 0), Is.True, diagnostics);
                // Empty audio previews check layout in Capture. Only loaded views run the restore cycle.
                var previews = cases.Where(item => item.GetProperty("Name").GetString()!
                    .StartsWith("AudioEditor-Empty-", StringComparison.Ordinal)).ToArray();
                Assert.That(previews, Has.Length.EqualTo(view == "AudioEditor" ? 6 : 0));
                var expected = cases.Except(previews).Select(item =>
                    (item.GetProperty("Theme").GetString(), item.GetProperty("Name").GetString())).ToList();
                static (string?, string?) Key(JsonElement check) =>
                    (check.GetProperty("Theme").GetString(), check.GetProperty("Editor").GetString());
                Assert.That(restores.Select(Key), Is.EquivalentTo(expected));
                // The editor and its embedded/standalone controls report separate interaction checks.
                if (view == "TextEditor")
                    foreach (var theme in new[] { "dark", "light" })
                        foreach (var editor in new[] { "TextEditor", "TextStandalone", "TextEditor-Twui" })
                            expected.Add((theme, "Text controls " + editor));
                if (view == "MetaEditor")
                {
                    expected.Add(("dark", "Metadata controls cn"));
                    expected.Add(("dark", "Metadata controls en"));
                    expected.Add(("dark", "Metadata controls fr"));
                    expected.Add(("light", "Metadata controls cn"));
                }
                Assert.That(checks.Select(Key), Is.EquivalentTo(expected));
                Assert.That(restores.Concat(checks).All(item => item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
            });
            return;
        }
        if (suite == "--batch2-live")
        {
            var restores = report.RootElement.GetProperty("NativeRestores").EnumerateArray().ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(checks, Has.Length.EqualTo(6));
                Assert.That(restores, Has.Length.EqualTo(6));
                Assert.That(names.Select(Path.GetExtension), Is.SupersetOf(new[] { ".dds", ".png", ".jpeg" }));
                Assert.That(restores.Concat(checks).All(item => item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
            });
            return;
        }
        if (suite == "--batch2")
        {
            var cases = report.RootElement.GetProperty("Cases").EnumerateArray().ToArray();
            var restores = report.RootElement.GetProperty("NativeRestores").EnumerateArray().ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(cases.Select(item => item.GetProperty("Theme").GetString()), Is.EqualTo(new[] { "dark", "light" }));
                Assert.That(cases.All(item => item.GetProperty("Width").GetInt32() == 1600 &&
                    item.GetProperty("Height").GetInt32() == 900 && item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
                Assert.That(restores, Has.Length.EqualTo(2));
                Assert.That(restores.All(item => item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
                Assert.That(checks.Count(item => item.GetProperty("Editor").GetString() == view), Is.EqualTo(2));
                Assert.That(checks.All(item => item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
                Assert.That(report.RootElement.GetProperty("Closeups").GetArrayLength(), Is.EqualTo(closeups));
                if (view is "BmdEditor" or "VfxEditor")
                    Assert.That(names.Count(name => name == $"{view} tapered splitter edges"), Is.EqualTo(2));
            });
            return;
        }
        if (suite == "--batch1")
        {
            var cases = report.RootElement.GetProperty("Cases").EnumerateArray().ToArray();
            var restores = report.RootElement.GetProperty("NativeRestores").EnumerateArray().ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(cases, Has.Length.EqualTo(19));
                Assert.That(restores, Has.Length.EqualTo(6));
                Assert.That(restores.All(item => item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
                Assert.That(report.RootElement.GetProperty("Closeups").GetArrayLength(), Is.EqualTo(12));
                var widths = report.RootElement.GetProperty("SkeletonWidthDeltasDip");
                Assert.That(widths.GetProperty("dark").GetDouble(), Is.Zero, "Dark sidebar card width delta in DIP");
                Assert.That(widths.GetProperty("light").GetDouble(), Is.Zero, "Light sidebar card width delta in DIP");
                Assert.That(names, Is.SupersetOf(new[]
                {
                    "Animation workflow SuperView_Editor", "Animation workflow AnimationKeyFrame_Editor",
                    "Animation workflow VisualSkeletonEditor", "Animation workflow MountTool_Editor",
                    "Animation workflow AnimationRetarget_Editor", "Animation rounded gutter hover and drag",
                    "Native META entry selection, attributes and validation", "Skeleton settings fixed-width and themed bone selection",
                    "Rider reset and preview action metrics",
                }));
                Assert.That(cases.All(item => item.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
            });
            return;
        }
        Assert.Multiple(() =>
        {
            Assert.That(report.RootElement.GetProperty("Cases").GetArrayLength(), Is.EqualTo(22));
            Assert.That(report.RootElement.GetProperty("NativeRestores").GetArrayLength(), Is.EqualTo(3));
            Assert.That(report.RootElement.GetProperty("Closeups").GetArrayLength(), Is.EqualTo(8));
            Assert.That(report.RootElement.GetProperty("Cases").EnumerateArray().Count(item =>
                item.GetProperty("Name").GetString() == "MainWindow-EmptyWorkspace"), Is.EqualTo(2));
            Assert.That(names, Is.SupersetOf(new[]
            {
                "Live material ownership", "Inspector transition frames", "Workspace splitter drag and window resize",
                "Workspace tabs inside card", "Kitbash floating panel arrows and persistence",
                "Kitbash axis hit tests and six view events", "Inspector tabs survive mesh and shader changes",
                "Horizontal inspector splitter moves both ways with no tab gap",
                "Dropdown selected pill and distinct pointer hover", "Rounded material cards and single validation outline",
                "Rounded gutter edges on hover and drag", "Editable attachment and native animation transport and browser",
                "EmissiveView", "SpecGlossView", "AdvancedRmvMaterialView", "TintView",
            }));
            Assert.That(checks.All(check => check.GetProperty("Issues").GetArrayLength() == 0), Is.True, diagnostics);
        });
    }

    private static string Metadata(string key) =>
        typeof(RealHostAppearanceTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(item => item.Key == key).Value!;
}
