using System.IO;
using System.Reflection;
using System.Text.Json;
using Editors.Appearance;
using Editors.Appearance.Compatibility;
using Shared.Core.Plugins;

namespace Test.Appearance;

public class PluginManifestTests
{
    [Test]
    public void Folder_output_matches_assembly_and_host()
    {
        var assembly = typeof(AppearancePlugin).Assembly;
        var output = GetType().Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "AppearancePluginOutputFolder").Value!;
        var manifest = PluginManifest.Parse(File.ReadAllText(Path.Combine(output, PluginManifest.FileName)));
        var info = new AppearancePlugin().Info;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        var hostVersion = typeof(AssetEditor.App).Assembly.GetName().Version!.ToString(3);

        Assert.Multiple(() =>
        {
            Assert.That(manifest.Id, Is.EqualTo("better-ui").And.EqualTo(info.Id));
            Assert.That(manifest.Name, Is.EqualTo("BetterUI").And.EqualTo(info.Name));
            Assert.That(assembly.GetName().Name, Is.EqualTo("BetterUI"));
            Assert.That(manifest.Version, Is.EqualTo(version).And.EqualTo("1.0.0"));
            Assert.That(manifest.AssetEditorVersion, Is.EqualTo(hostVersion).And.EqualTo(HostTheme.SupportedVersion.ToString(3)));
            Assert.That(hostVersion, Is.EqualTo("0.80.0"));
            Assert.That(manifest.EntryAssembly, Is.EqualTo("BetterUI.dll"));
            Assert.That(manifest.DependsOn, Is.Empty);
            Assert.That(manifest.Description, Is.EqualTo("Modern dark and light themes, accent colors, type scaling, and interface density for AssetEditor."));
            Assert.That(manifest.Author, Is.EqualTo("Szy-Cathay"));
            Assert.That(File.Exists(Path.Combine(output, "BetterUI.deps.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(output, "BetterUI.pdb")), Is.True);
            Assert.That(Directory.GetFiles(output, "*.dll").Select(Path.GetFileName),
                Is.EquivalentTo(new[] { manifest.EntryAssembly }));
        });
    }

    [Test]
    public void Every_language_contains_the_same_nonempty_keys()
    {
        var translations = new[] { "En", "Cn", "Fr" }.Select(language =>
        {
            using var resource = typeof(AppearancePlugin).Assembly.GetManifestResourceStream($"Language_{language}.json");
            Assert.That(resource, Is.Not.Null, language);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(resource!)!;
        }).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(translations[1].Keys, Is.EquivalentTo(translations[0].Keys));
            Assert.That(translations[2].Keys, Is.EquivalentTo(translations[0].Keys));
            Assert.That(translations.SelectMany(dict => dict.Values).Any(string.IsNullOrWhiteSpace), Is.False);
            Assert.That(translations.Select(dict => dict["MenuBar.Appearance.Open"]),
                Is.EqualTo(new[] { "BetterUI…", "更好的UI…", "BetterUI…" }));
            Assert.That(translations.Select(dict => dict["Appearance.Title"]),
                Is.EqualTo(new[] { "BetterUI", "更好的UI", "BetterUI" }));
            Assert.That(translations[2]["Appearance.Kitbash.Outliner"], Is.EqualTo("Scène"));
        });
    }
}
