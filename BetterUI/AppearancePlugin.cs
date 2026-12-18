using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Plugins;

[assembly: AssetEditorPlugin(typeof(Editors.Appearance.AppearancePlugin))]

namespace Editors.Appearance;

public sealed class AppearancePlugin : AssetEditorPlugin
{
    public const string Id = "better-ui";
    public const string Name = "BetterUI";

    public override PluginInfo Info => new(Id, Name);

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<AppearanceTheme>();
    }

    public override void Register(IPluginRegistrar registrar)
    {
        registrar.AddSettings<AppearanceSettings, AppearanceSettingsPage>();
        registrar.AddStartupTask<AppearanceStartupTask>();
    }
}

internal sealed class AppearanceStartupTask(AppearanceTheme theme, AppearanceSettings settings) : IStartupTask
{
    public void Run() => theme.Apply(settings);
}
