using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Appearance.Theme;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Events;
using Shared.Core.Games;
using Shared.Core.PackFiles;
using Shared.Core.PackFiles.Events;
using Shared.Core.Services;
using Shared.Core.Settings;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal static class MainStatusLayout
{
    public static void Attach(Window window, StatusBar bar, LayoutEdits edits, ThemeStyles styles)
    {
        // Match the host bindings, not translated text or the state of the optional safe-mode item.
        var items = bar.Items.OfType<StatusBarItem>().ToArray();
        StatusBarItem? Find(string path) => items.FirstOrDefault(item => item.Content is TextBlock label &&
            BindingOperations.GetBinding(label, TextBlock.TextProperty)?.Path.Path == path);
        if (items.Length != 4 ||
            Find("CurrentGame") is not { Content: TextBlock game } gameItem ||
            Find("EditablePackFile") is not { Content: TextBlock project } projectItem ||
            Find("SafeModeText") is not { } safeMode ||
            Find("ApplicationTitle") is not { Content: TextBlock version } versionItem)
            return;

        edits.Set(bar, ItemsControl.ItemsPanelProperty, styles.MainStatusColumns);
        edits.Set(versionItem, Grid.ColumnProperty, 0);
        edits.Set(gameItem, Grid.ColumnProperty, 1);
        edits.Set(projectItem, Grid.ColumnProperty, 2);
        edits.Set(safeMode, Grid.ColumnProperty, 3);
        edits.Set(versionItem, FrameworkElement.MarginProperty, new Thickness(0, 0, 20, 0));
        edits.Set(gameItem, FrameworkElement.MarginProperty, new Thickness(0, 0, 20, 0));
        edits.Set(safeMode, FrameworkElement.MarginProperty, new Thickness(20, 0, 0, 0));
        edits.Resource(version, TextBlock.FontSizeProperty, "Appearance.StatusVersionSize");
        edits.Set(project, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        edits.Bind(project, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = project });

        if (Application.Current is not IAssetEditorMain app ||
            app.ServiceProvider.GetService<LocalizationManager>() is not { } language ||
            app.ServiceProvider.GetService<ApplicationSettingsService>() is not { } settings ||
            app.ServiceProvider.GetService<IPackFileService>() is not { } packs ||
            app.ServiceProvider.GetService<IGlobalEventHub>() is not { } events)
            return;

        // AE formats these two properties in English. Read its actual game and editable container
        // instead, including when the pack was already active before the plugin started.
        edits.SubstituteBinding(game, TextBlock.TextProperty, string.Empty);
        edits.SubstituteBinding(project, TextBlock.TextProperty, string.Empty);
        var details = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
        var warning = AddDetail("AppearanceBackupWarning", "Appearance.Warning");
        var rules = AddDetail("AppearancePackRules", "Appearance.Muted");
        edits.WrapContent(projectItem, details);

        void Refresh()
        {
            // The event hub invokes subscribers on the publisher's thread.
            if (!bar.Dispatcher.CheckAccess())
            {
                bar.Dispatcher.InvokeAsync(Refresh);
                return;
            }
            if (projectItem.Content != details)
                return; // The theme was restored while an update was queued.

            var current = settings.CurrentSettings;
            var pack = packs.GetEditablePack();
            var direct = pack?.ContainerType == PackFileContainerType.Normal;
            game.Text = string.Format(language.Get("Appearance.Status.Game"), GameName(current.CurrentGame));
            project.Text = string.Format(language.Get(direct ? "Appearance.Status.DirectPack" : "Appearance.Status.Project"),
                pack?.Name ?? language.Get("Appearance.Status.None"));
            rules.Text = direct ? string.Format(language.Get("Appearance.Status.Rules"), GameName(pack!.PackFileSettings.Game)) : "";
            rules.Visibility = direct ? Visibility.Visible : Visibility.Collapsed;
            warning.Text = language.Get("Appearance.Status.NoBackup");
            warning.Visibility = direct && !current.BackupPacksOnFirstSave ? Visibility.Visible : Visibility.Collapsed;
        }

        // Settings reloads AE's language dictionary before focus returns to the main window.
        void Activated(object? sender, EventArgs args) => Refresh();
        window.Activated += Activated;
        events.Register<PackFileContainerSetAsMainEditableEvent>(details, _ => Refresh());
        edits.OnRestore(() =>
        {
            events.UnRegister(details);
            window.Activated -= Activated;
        });
        Refresh();

        string GameName(Game id)
        {
            if (!GameInformationDatabase.Games.TryGetValue(id, out var info))
                return id.ToString();
            var key = $"MenuBar.File.Game{id}";
            var name = language.Get(key);
            return name == key ? info.DisplayName : name;
        }

        TextBlock AddDetail(string name, string brush)
        {
            var label = new TextBlock { Name = name, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.ForegroundProperty, brush);
            DockPanel.SetDock(label, Dock.Right);
            details.Children.Add(label);
            return label;
        }
    }
}
