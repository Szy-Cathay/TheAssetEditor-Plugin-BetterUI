using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Shared.Ui.BaseDialogs;
using Microsoft.Extensions.DependencyInjection;
using AssetEditor.ViewModels;

namespace Test.Appearance.Renderer;

internal enum SettingsPage
{
    General,
    PackFiles,
    Viewport,
    Storage,
    Installed,
    Browse,
    BetterUI,
}

internal sealed class DialogCases(IServiceProvider services, Window owner, EditorFixtures fixtures)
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

    internal static (TabControl Outer, TabItem PluginPage, TabControl Plugins) SettingsTabs(Window window)
    {
        var outer = LogicalChild<TabControl>(window)
            ?? throw new InvalidOperationException("The real Settings window has no General and Plugins tabs.");
        foreach (var tab in outer.Items.OfType<TabItem>())
        {
            if (tab.Content is Grid page && page.Children.OfType<TabControl>().FirstOrDefault() is { } plugins &&
                plugins.Items.OfType<TabItem>().Any(item => item.Content is Grid grid &&
                    BindingOperations.GetBinding(grid, FrameworkElement.DataContextProperty)?.Path.Path == "PluginBrowser"))
                return (outer, tab, plugins);
        }
        throw new InvalidOperationException("The real Plugins page has no Installed and Browse tabs.");
    }

    internal static void SelectSettingsPage(Window window, SettingsPage page)
    {
        var (outer, pluginPage, plugins) = SettingsTabs(window);
        if (page is SettingsPage.PackFiles or SettingsPage.Viewport or SettingsPage.Storage)
        {
            // These native forms precede Plugins in 0.81. They live under General in 0.80.
            outer.SelectedIndex = page switch { SettingsPage.PackFiles => 1, SettingsPage.Viewport => 2, _ => 3 };
            return;
        }
        if (page == SettingsPage.BetterUI)
        {
            var settings = (SettingsViewModel)window.DataContext;
            settings.SelectedPluginSettingsPage = settings.PluginSettingsPages.Single(item => item.PluginId == "better-ui");
            outer.SelectedItem = outer.Items.OfType<TabItem>().Single(tab => tab.Content is Grid grid &&
                NativeLayoutSnapshot.Logical(grid).OfType<ListBox>().Any(list =>
                    BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "PluginSettingsPages"));
            return;
        }
        outer.SelectedItem = page == SettingsPage.General ? outer.Items[0] : pluginPage;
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
