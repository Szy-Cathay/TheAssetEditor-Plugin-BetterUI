using System.Text.Json;
using Editors.Appearance;
using Editors.Appearance.Settings;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Plugins;
using Shared.Core.Services;
using Shared.Core.Settings;

namespace Test.Appearance;

public class AppearanceSettingsTests
{
    [TestCase(0, 90)]
    [TestCase(92, 90)]
    [TestCase(103, 105)]
    [TestCase(130, 125)]
    public void Font_scale_stays_on_the_supported_range_and_steps(int input, int expected)
    {
        var settings = new AppearanceSettings { FontScale = input };
        Assert.That(settings.Normalized().FontScale, Is.EqualTo(expected));
    }

    [Test]
    public void Registrar_adds_only_the_settings_page_and_startup_and_preserves_other_settings()
    {
        var store = new ApplicationSettingsService();
        store.LoadFromJson("""{ "Theme": "LightTheme", "Plugins": { "another-plugin": { "Count": 2 } } }""");
        var services = new ServiceCollection();
        services.AddSingleton(store);
        services.AddSingleton(new LocalizationManager([], null));
        var plugin = new AppearancePlugin();
        var registrar = new PluginRegistrar(services, plugin.Info.Id);
        plugin.ConfigureServices(services);
        plugin.Register(registrar);

        using var provider = services.BuildServiceProvider();
        var appearance = provider.GetRequiredService<AppearanceSettings>();
        appearance.Preset = AppearancePreset.FollowAe;
        appearance.Accent = AppearanceAccent.Teal;
        appearance.Density = AppearanceDensity.Compact;
        appearance.FontScale = 115;
        using var saved = JsonDocument.Parse(store.ToJson());
        var reloaded = new ApplicationSettingsService();
        reloaded.LoadFromJson(saved.RootElement.GetRawText());
        var task = provider.GetRequiredService<StartupTaskRegistration>();

        Assert.Multiple(() =>
        {
            Assert.That(registrar.MenuItems, Is.Empty);
            Assert.That(provider.GetRequiredService<PluginSettingsPageRegistration>(),
                Is.EqualTo(new PluginSettingsPageRegistration(AppearancePlugin.Id, typeof(AppearanceSettings), typeof(AppearanceSettingsPage))));
            Assert.That(provider.GetRequiredService(task.TaskType), Is.InstanceOf<IStartupTask>());
            Assert.That(reloaded.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id), Is.EqualTo(appearance));
            Assert.That(reloaded.CurrentSettings.Theme, Is.EqualTo(ThemeType.LightTheme));
            Assert.That(reloaded.CurrentSettings.Plugins["another-plugin"].GetProperty("Count").GetInt32(), Is.EqualTo(2));
        });
    }

    [Test]
    public void Unknown_future_settings_schema_does_not_activate_a_theme()
    {
        var settings = new AppearanceSettings { SchemaVersion = AppearanceSettings.CurrentSchemaVersion + 1 };
        Assert.That(settings.Normalized().Enabled, Is.False);
    }
}
