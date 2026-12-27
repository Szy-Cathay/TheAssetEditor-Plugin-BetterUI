using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.ErrorHandling;
using Shared.Core.ErrorHandling.Exceptions;
using Shared.Core.PackFiles;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes.Wh3;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static void InspectUtility(Window window, List<string> issues)
    {
        var root = (FrameworkElement)window.Content;
        var nodes = CaptureSurface.Elements(root).Where(e => e.IsVisible).ToArray();
        if (root.Name != "AppearanceDialogClient" || root.Margin != new Thickness(14))
            issues.Add("Missing tracked dialog layout.");
        if (nodes.OfType<TextBlock>().Any(t => t.FontWeight > FontWeights.Normal))
            issues.Add("A text label is still bold.");

        switch (window.GetType().Name)
        {
            case "OpenCampaignBinWindow":
            case "BattleFragmentPickerWindow":
                var list = nodes.OfType<ListBox>().Single();
                if (list.SelectedItem == null || list.GetBindingExpression(Selector.SelectedItemProperty) == null ||
                    !nodes.OfType<TextBlock>().Any(t => t.Text.StartsWith("forest_watch_") && t.Text.EndsWith(".bin")))
                    issues.Add("File names or the host selection binding were lost.");
                var original = list.SelectedIndex;
                list.SetCurrentValue(Selector.SelectedIndexProperty, 0);
                var selection = window.GetType().Name == "OpenCampaignBinWindow" ? "SelectedFile" : "SelectedFragment";
                if (!ReferenceEquals(list.SelectedItem, Property(window.DataContext, selection)))
                    issues.Add("Selecting a row did not reach the model.");
                list.SetCurrentValue(Selector.SelectedIndexProperty, original);
                break;
            case "SaveCampaignBinAsWindow":
                if (nodes.OfType<TextBlock>().Any(t => t.Text.StartsWith("Saved under ")) ||
                    !nodes.OfType<TextBox>().Any(t => t.Text == "forest_watch.bin"))
                    issues.Add("Folder hint or initial file name was lost.");
                break;
            case "AddStatusWindow":
                if (nodes.OfType<ComboBox>().Single() is not { IsEditable: true, IsTextSearchEnabled: true, HasItems: true })
                    issues.Add("The editable status picker lost its suggestions.");
                break;
            case "SaveWindow":
                var folder = nodes.OfType<TextBox>().Single(t => t.IsReadOnly);
                var radios = nodes.OfType<RadioButton>().ToArray();
                radios[1].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                CaptureSurface.Pump();
                if (!folder.IsEnabled || Property(window.DataContext, "BatchUseSelectedFolder") is not true)
                    issues.Add("The selected-folder option no longer enables the output controls.");
                radios[0].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
                CaptureSurface.Pump();
                if (folder.IsEnabled || Property(window.DataContext, "BatchUseSourcePath") is not true)
                    issues.Add("Source-path mode did not recover.");
                break;
            case "VertexDebuggerWindow":
                var table = nodes.OfType<DataGrid>().Single();
                if (table.Items.Count != 60 || !table.IsReadOnly || table.FrozenColumnCount != 1 ||
                    table.Columns.Any(c => c.Header is "AnimIndecies") ||
                    table.GetBindingExpression(Selector.SelectedItemProperty) == null)
                    issues.Add("Vertex table bindings, headers or frozen ID column are missing.");
                break;
            case "ErrorListWindow":
                if (nodes.OfType<ListView>().Single() is not { View: GridView { Columns.Count: 3 }, Items.Count: 3 } ||
                    !nodes.OfType<TextBlock>().Any(t => t.Text == "forest_watch.anim"))
                    issues.Add("The sampled report or an original column was lost.");
                break;
            case "CustomExceptionWindow":
                var more = nodes.OfType<Expander>().Single();
                more.IsExpanded = true;
                CaptureSurface.Pump();
                if (!((TextBox)more.Content).IsVisible || !((TextBox)more.Content).IsReadOnly ||
                    ((Button)window.FindName("ForceCloseButton")).IsVisible)
                    issues.Add("Exception details or emergency close visibility changed.");
                more.IsExpanded = false;
                break;
            case "LongRunningTaskWindow":
                var progress = nodes.OfType<ProgressBar>().Single();
                var counter = nodes.OfType<TextBlock>().Single(t => t.Text == "16 / 25");
                progress.IsIndeterminate = true;
                CaptureSurface.Pump();
                if (counter.IsVisible)
                    issues.Add("Unknown duration displayed a count.");
                progress.IsIndeterminate = false;
                CaptureSurface.Pump();
                if (!counter.IsVisible || progress.Value != 16 || progress.Maximum != 25)
                    issues.Add("Progress state or count did not recover.");
                break;
            case "UpdaterWindow":
                var notes = nodes.OfType<FlowDocumentScrollViewer>().ToArray();
                if (notes.Length != 12 || nodes.OfType<Button>().Count(b => b.GetBindingExpression(ButtonBase.CommandProperty) != null) < 3)
                    issues.Add("Update notes or command bindings are missing.");
                foreach (var viewer in notes)
                    for (var p = viewer.Document!.ContentStart; p != null; p = p.GetNextContextPosition(LogicalDirection.Forward))
                        if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text && p.Parent is
                            System.Windows.Documents.TextElement text && text.FontWeight > FontWeights.Normal)
                            issues.Add("Markdown retained a bold run.");
                break;
        }
        CaptureSurface.Pump();
    }

    // No network, clipboard calls, disk operations or actions on real editors.
    private void CaptureUtilityDialogs(string themeName, Type[] windows, BindingTrace trace)
    {
        string[] names = ["OpenCampaignBinWindow", "BattleFragmentPickerWindow", "AddStatusWindow",
            "SaveCampaignBinAsWindow", "SaveWindow", "VertexDebuggerWindow", "ErrorListWindow",
            "CustomExceptionWindow", "LongRunningTaskWindow", "UpdaterWindow"];
        var factory = new DialogCases(_services, _main, _fixtures);
        foreach (var name in names)
        {
            var type = windows.Single(t => t.Name == name);
            using var scope = _services.CreateScope();
            using var cancel = new CancellationTokenSource();
            var work = new TaskCompletionSource();
            DialogLayoutSnapshot? baseline = null;
            Capture(themeName, name, type.FullName!, _ =>
            {
                var window = MakeWindow(type);
                window.Owner = _main;
                baseline = new DialogLayoutSnapshot(window);
                return window;
            }, null, trace, after: () => work.TrySetResult(), inspect: window =>
            {
                var problems = new List<string>();
                var restore = new List<string>();
                for (var pass = 0; pass < 2; pass++)
                {
                    InspectUtility(window, problems);
                    if (pass == 0)
                    {
                        SetEnabled(false);
                        restore.AddRange(baseline!.Verify(window));
                        SetEnabled(true);
                    }
                }
                _runtimeChecks.Add(new NativeLayoutResult(themeName, name, problems.Distinct().ToArray()));
                _nativeChecks.Add(new NativeLayoutResult(themeName, name, restore.Distinct().ToArray()));
            });

            Window MakeWindow(Type t)
            {
                var provider = scope.ServiceProvider;
                if (name == "UpdaterWindow")
                    return Preview(new
                    {
                        UpdateInfo = "AssetEditor 0.81  →  0.82",
                        ReleaseNotesItems = Enumerable.Range(0, 4).Select(i => new
                        {
                            ReleaseName = $"## AssetEditor 0.82.{3 - i}",
                            PublishedAt = "2026-12-17",
                            ReleaseNotes = "### Editors\n- Updated the **animation** preview.\n- Improved Pack file browsing."
                        }).ToArray(),
                        SkipVersionCommand = (System.Windows.Input.ICommand?)null,
                        UpdateCommand = (System.Windows.Input.ICommand?)null,
                        CloseWindowActionCommand = (System.Windows.Input.ICommand?)null,
                    });
                if (name == "LongRunningTaskWindow")
                {
                    var ctor = t.GetConstructors().Single(c => c.GetParameters().Length == 5);
                    var progress = Activator.CreateInstance(ctor.GetParameters()[2].ParameterType)!;
                    var task = (Window)ctor.Invoke(["AssetEditor", true, progress, cancel, work.Task]);
                    ((TextBlock)task.FindName("StatusText")).Text = "Converting animations";
                    ((TextBlock)task.FindName("DetailText")).Text = @"animations\campaign\humanoid01\stand\idle.anim";
                    var bar = (ProgressBar)task.FindName("ProgressBar");
                    bar.IsIndeterminate = false;
                    bar.Maximum = 25;
                    bar.Value = 16;
                    return task;
                }
                if (name == "CustomExceptionWindow")
                {
                    var info = new ExceptionInformation
                    {
                        AssetEditorVersion = "0.81", CurrentEditorName = "Kitbash",
                        ExceptionInfo = [new ExceptionInstance("Preview failed to load the model.",
                            Enumerable.Repeat("   at Example.Editor.Preview.LoadAsset(String path)", 18).ToArray())]
                    };
                    return (Window)ActivatorUtilities.CreateInstance(provider, t, info);
                }
                if (name == "ErrorListWindow")
                {
                    var errors = new ErrorList();
                    errors.Error("forest_watch.anim", "File not found in the selected Pack.");
                    errors.Warning("walk.anim", @"Already exists in animations\campaign\humanoid01\animations\walk.anim");
                    errors.Ok("idle.anim", "Saved");
                    return Preview(new { WindowTitle = "Report", ErrorItems = errors.Errors });
                }
                if (name == "SaveWindow")
                    return factory.Create(t);
                if (name == "VertexDebuggerWindow")
                {
                    var vertex = factory.Create(t);
                    var rows = (IList)Property(vertex.DataContext, "VertexList")!;
                    var entry = rows.GetType().GetGenericArguments()[0];
                    for (var i = 0; i < 60; i++)
                    {
                        var value = Activator.CreateInstance(entry);
                        entry.GetProperty("Id")!.SetValue(value, i);
                        rows.Add(value);
                    }
                    return vertex;
                }

                var vm = t.Assembly.GetType(t.Namespace!.Replace(".Views", ".ViewModels") + "." +
                    name.Replace("Window", "ViewModel"), true)!;
                var packs = provider.GetRequiredService<IPackFileService>();
                const string folder = @"animations\campaign\database";
                var model = name switch
                {
                    "AddStatusWindow" => Activator.CreateInstance(vm, [Array.Empty<string>()]),
                    "SaveCampaignBinAsWindow" => Activator.CreateInstance(vm, folder, "forest_watch.bin"),
                    "OpenCampaignBinWindow" => Activator.CreateInstance(vm, packs, folder),
                    _ => Activator.CreateInstance(vm, packs)
                };
                if (name is "OpenCampaignBinWindow" or "BattleFragmentPickerWindow")
                {
                    var open = name == "OpenCampaignBinWindow";
                    var rows = (IList)Property(model, open ? "Files" : "Fragments")!;
                    for (var i = 0; i < 18; i++)
                    {
                        var path = (open ? folder : @"animations\database\battle") +
                            @"\wh3_main_cth\campaign_map\animations\humanoid01\regional_variant\characters\forest_watch_" + i + ".bin";
                        rows.Add(open ? Activator.CreateInstance(rows.GetType().GetGenericArguments()[0], path, null)
                            : new AnimationBinWh3(path));
                    }
                    vm.GetProperty(open ? "SelectedFile" : "SelectedFragment")!.SetValue(model, rows[1]);
                }
                return Preview(model!);

                Window Preview(object data)
                {
                    var window = (Window)Activator.CreateInstance(t)!;
                    window.DataContext = data;
                    return window;
                }
            }
        }
    }
}
