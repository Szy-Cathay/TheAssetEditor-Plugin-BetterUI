using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CommonControls.BaseDialogs;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Services;
using Shared.Core.Settings;

namespace Test.Appearance.Renderer;

internal enum SettingsPage
{
    General,
    Installed,
    Browse,
}

internal sealed class DialogCases(IServiceProvider services, Window owner, Assembly plugin, object theme, EditorFixtures fixtures)
{
    public static Type[] FindWindows(Assembly plugin, string hostBin)
    {
        var hostPlugins = Path.Combine(hostBin, "Plugins") + Path.DirectorySeparatorChar;
        return AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => assembly == plugin || assembly.GetName().Name is "AssetEditor" or "Shared.Ui" or "Editors.Shared.Core" or "GameWorld.Core" ||
                (!assembly.IsDynamic && assembly.Location.StartsWith(hostPlugins, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.IsAbstract && typeof(Window).IsAssignableFrom(type) && type.Name != "MainWindow" &&
                type != typeof(WindowHandling.AssetEditorWindow))
            .Select(type => type.IsGenericTypeDefinition ? type.MakeGenericType(typeof(string)) : type)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();
    }

    public Window Create(Type type, SettingsPage page = SettingsPage.General)
    {
        var scope = services.CreateScope();
        try
        {
            var provider = scope.ServiceProvider;
            var window = type.Name switch
            {
                "AppearanceWindow" => CreateAppearanceWindow(type, provider),
                "ControllerHostWindow" => CreateTextureDetailsWindow(),
                _ => (Window)Resolve(type, provider),
            };
            window.Owner = owner;
            if (window.DataContext == null && ModelType(type) is { } modelType)
                window.DataContext = Resolve(modelType, provider);
            if (page != SettingsPage.General)
                SelectSettingsPage(window, page);
            window.Closed += (_, _) => scope.Dispose();
            return window;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    internal static (TabControl Outer, TabControl Plugins) SettingsTabs(Window window)
    {
        var outer = LogicalChild<TabControl>(window)
            ?? throw new InvalidOperationException("The real Settings window has no General and Plugins tabs.");
        if (outer.Items[1] is not TabItem { Content: Grid page } ||
            page.Children.OfType<TabControl>().SingleOrDefault() is not { } plugins)
            throw new InvalidOperationException("The real Plugins page has no Installed and Browse tabs.");
        return (outer, plugins);
    }

    internal static void SelectSettingsPage(Window window, SettingsPage page)
    {
        var (outer, plugins) = SettingsTabs(window);
        outer.SelectedIndex = page == SettingsPage.General ? 0 : 1;
        if (page != SettingsPage.General)
            plugins.SelectedIndex = page == SettingsPage.Installed ? 0 : 1;
    }

    private Window CreateTextureDetailsWindow()
    {
        var assembly = AppDomain.CurrentDomain.GetAssemblies().Single(assembly =>
            assembly.GetType("TextureEditor.Views.TextureInformationView") != null);
        var view = (FrameworkElement)Activator.CreateInstance(assembly.GetType("TextureEditor.Views.TextureInformationView", true)!)!;
        view.DataContext = fixtures.TextureDetails();
        return new ControllerHostWindow(false, ResizeMode.CanResize)
        {
            Title = "Texture Details",
            Width = 550,
            Height = 600,
            Content = view,
        };
    }

    private Window CreateAppearanceWindow(Type type, IServiceProvider provider)
    {
        var modelType = plugin.GetType("Editors.Appearance.Settings.AppearanceViewModel", true)!;
        var model = Activator.CreateInstance(modelType, theme, provider.GetRequiredService<ApplicationSettingsService>(),
            provider.GetRequiredService<LocalizationManager>());
        return (Window)Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic,
            null, [model], null)!;
    }

    private static Type? ModelType(Type window)
    {
        var name = window.Name.Split('`')[0];
        if (!name.EndsWith("Window", StringComparison.Ordinal))
            return null;
        var modelName = name[..^"Window".Length] + "ViewModel";
        var match = window.Assembly.GetTypes().FirstOrDefault(type => type.Name.Split('`')[0] == modelName &&
            (type.Namespace == window.Namespace || type.Namespace?.StartsWith(window.Namespace ?? "", StringComparison.Ordinal) == true));
        match ??= window.Assembly.GetTypes().FirstOrDefault(type => type.Name.Split('`')[0] == modelName);
        return match?.IsGenericTypeDefinition == true ? match.MakeGenericType(typeof(string)) : match;
    }

    private static object Resolve(Type type, IServiceProvider provider, int depth = 0)
    {
        if (provider.GetService(type) is { } service)
            return service;
        if (type == typeof(string))
            return "";
        if (type.IsValueType)
            return Activator.CreateInstance(type)!;
        if (type.IsArray)
            return Array.CreateInstance(type.GetElementType()!, 0);
        if (type.IsGenericType && type.GetGenericTypeDefinition() is var open &&
            (open == typeof(IEnumerable<>) || open == typeof(IReadOnlyList<>) || open == typeof(IList<>)))
            return Activator.CreateInstance(typeof(List<>).MakeGenericType(type.GetGenericArguments()))!;
        if (depth >= 4 || type.IsAbstract || type.IsInterface)
            throw new InvalidOperationException($"The fixture cannot supply {type.FullName}.");

        var candidates = type.GetConstructors().OrderByDescending(ctor => ctor.GetParameters().Length).ToArray();
        Exception? last = null;
        foreach (var ctor in candidates)
        {
            try
            {
                var parameters = ctor.GetParameters().Select(parameter => parameter.HasDefaultValue
                    ? parameter.DefaultValue
                    : Resolve(parameter.ParameterType, provider, depth + 1)).ToArray();
                return ctor.Invoke(parameters);
            }
            catch (Exception exception)
            {
                last ??= exception.GetBaseException();
            }
        }
        throw new InvalidOperationException($"No valid fixture constructor for {type.FullName}.", last);
    }

    private static T? LogicalChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T instance)
            return instance;
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            if (LogicalChild<T>(child) is { } match)
                return match;
        return null;
    }
}
