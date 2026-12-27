using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using AssetEditor.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Games;
using Shared.Core.PackFiles;
using Shared.Core.PackFiles.Models.Containers;
using Shared.Core.Services;
using Shared.Core.Settings;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CaptureMainStatus(string theme, BindingTrace trace)
    {
        var packs = _services.GetRequiredService<IPackFileService>();
        var settings = _services.GetRequiredService<ApplicationSettingsService>().CurrentSettings;
        var original = packs.GetEditablePack()!;
        var backup = settings.BackupPacksOnFirstSave;
        var width = _main.Width;
        var folder = Directory.CreateDirectory(Path.Combine(output, "fixtures", "Cathay"));
        using var project = new SystemFolderContainer(folder.FullName, Game.Warhammer3, new FileSystemAccess());
        Capture(theme, "MainStatus", _main.GetType().FullName!, _ => _main, null, trace, inspect: _ =>
        {
            var status = ((Grid)_main.FindName("rootGrid")).Children.OfType<StatusBar>().Single();
            var items = status.Items.OfType<StatusBarItem>().ToArray();
            var issues = new List<string>();
            var version = (TextBlock)items.Single(item => Grid.GetColumn(item) == 0).Content;
            var game = (TextBlock)items.Single(item => Grid.GetColumn(item) == 1).Content;
            var details = (DockPanel)items.Single(item => Grid.GetColumn(item) == 2).Content;
            var name = details.Children.OfType<TextBlock>().Last();
            var warning = details.Children.OfType<TextBlock>().Single(label => label.Name == "AppearanceBackupWarning");
            var rules = details.Children.OfType<TextBlock>().Single(label => label.Name == "AppearancePackRules");
            _main.Width = 900;

            // Raise the notification in the isolated renderer without giving the window focus.
            void ReturnFromSettings()
            {
                typeof(Window).GetMethod("OnActivated", BindingFlags.NonPublic | BindingFlags.Instance)!
                    .Invoke(_main, [EventArgs.Empty]);
                CaptureSurface.Pump();
            }
            void Check(string state, string expectedGame, string expectedName)
            {
                CaptureSurface.Pump();
                var left = version.TranslatePoint(default, status).X;
                var gameLeft = game.TranslatePoint(default, status).X;
                var gameGap = gameLeft - left - version.ActualWidth;
                var projectGap = name.TranslatePoint(default, status).X - gameLeft - game.ActualWidth;
                if (version.FontSize != game.FontSize + 1 || name.FontSize != game.FontSize ||
                    game.Foreground is not SolidColorBrush ink || version.Foreground is not SolidColorBrush versionInk ||
                    name.Foreground is not SolidColorBrush nameInk || versionInk.Color != ink.Color || nameInk.Color != ink.Color)
                    issues.Add($"Incorrect version typography for {state}: {game.FontSize}/{version.FontSize}, {game.Foreground}/{name.Foreground}/{version.Foreground}.");
                Console.WriteLine($"{state} [{left:F1}/{gameGap:F1}/{projectGap:F1}] {version.Text} | {game.Text} | {name.Text[..Math.Min(36, name.Text.Length)]}");
                if (Math.Abs(left - 10) > 1 || Math.Abs(gameGap - 20) > 1 || Math.Abs(projectGap - 20) > 1 ||
                    version.Text != ((MainViewModel)_main.DataContext).ApplicationTitle ||
                    BindingOperations.GetBinding(version, TextBlock.TextProperty)?.Path.Path != "ApplicationTitle" ||
                    game.Text != expectedGame || name.Text != expectedName || !Equals(name.ToolTip, name.Text) ||
                    rules.IsVisible != (state == "pack") || warning.IsVisible != (state == "pack" && !settings.BackupPacksOnFirstSave))
                    issues.Add($"Incorrect layout or labels for {state}.");
                CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                    new Rect(status.TranslatePoint(default, _main), status.RenderSize),
                    Path.Combine(output, "status", $"{theme}-{state}.png"), magnification: 2);
            }

            packs.SetEditablePack(null);
            Check("empty", "当前游戏：战锤 III", "当前项目：未选择");
            settings.CurrentGame = Game.ThreeKingdoms;
            ReturnFromSettings();
            Check("game", "当前游戏：三国", "当前项目：未选择");
            settings.CurrentGame = Game.Warhammer3;
            packs.SetEditablePack(project);
            Check("cn", "当前游戏：战锤 III", "当前项目：Cathay");
            _language.LoadLanguage("en");
            ReturnFromSettings();
            Check("en", "Current game: Warhammer III", "Active project: Cathay");
            _language.LoadLanguage("fr");
            ReturnFromSettings();
            Check("fr", "Jeu actuel : Warhammer III", "Projet actif : Cathay");
            _language.LoadLanguage("cn");
            project.Name = string.Concat(Enumerable.Repeat("Cathay_长项目名称_", 16));
            ReturnFromSettings();
            Check("long", "当前游戏：战锤 III", $"当前项目：{project.Name}");
            if (name.TextTrimming != TextTrimming.CharacterEllipsis ||
                name.TranslatePoint(new Point(name.ActualWidth, 0), status).X > status.ActualWidth - status.Padding.Right + 1)
                issues.Add("The project name overflows the status bar.");
            settings.BackupPacksOnFirstSave = false;
            packs.SetEditablePack(original);
            Check("pack", "当前游戏：战锤 III", $"直接编辑 Pack：{original.Name}");
            if (warning.Text != "无备份" || rules.Text != "保存规则：战锤 III")
                issues.Add("Missing direct pack save details.");
            settings.BackupPacksOnFirstSave = true;
            ReturnFromSettings();
            if (warning.IsVisible || !rules.IsVisible)
                issues.Add("Backup warning did not follow settings.");
            SetEnabled(false);
            if (!items.Select(Grid.GetColumn).SequenceEqual([0, 1, 2, 3]) || items[3].Content != name ||
                version.ReadLocalValue(TextBlock.FontSizeProperty) != DependencyProperty.UnsetValue ||
                BindingOperations.GetBinding(game, TextBlock.TextProperty)?.Path.Path != "CurrentGame" ||
                BindingOperations.GetBinding(name, TextBlock.TextProperty)?.Path.Path != "EditablePackFile")
                issues.Add("Native status bar bindings or order were not restored.");
            SetEnabled(true);
            _main.Width = width;
            project.Name = "Cathay";
            packs.SetEditablePack(project);
            CaptureSurface.Pump();
            if (name.Text != "当前项目：Cathay")
                issues.Add("Re-enabling the plugin did not restore project updates.");
            _runtimeChecks.Add(new NativeLayoutResult(theme, "MainStatus", issues.ToArray()));
        }, after: () =>
        {
            _main.Width = width;
            settings.CurrentGame = Game.Warhammer3;
            settings.BackupPacksOnFirstSave = backup;
            _language.LoadLanguage("cn");
            packs.SetEditablePack(original);
            CaptureSurface.Pump();
        });
    }
}
