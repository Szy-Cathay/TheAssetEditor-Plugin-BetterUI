using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Events;
using Shared.Core.Plugins;
using Shared.Core.ToolCreation;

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
        services.AddSingleton<AppearancePanel>();
    }

    public override void Register(IPluginRegistrar registrar)
    {
        registrar.AddSettings<AppearanceSettings>();
        registrar.AddStartupTask<AppearanceStartupTask>();
        registrar.AddMenuItem<OpenAppearanceCommand>(MainMenu.View, "MenuBar.Appearance.Open");
    }
}

internal sealed class AppearanceStartupTask(AppearanceTheme theme, AppearanceSettings settings) : IStartupTask
{
    public void Run() => theme.Apply(settings);
}

internal sealed class OpenAppearanceCommand(AppearancePanel panel) : IAeCommand
{
    public void Execute() => panel.Show();
}
