using System.Windows;
using System.Windows.Controls;
using Shared.Core.ToolCreation;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CaptureMusicDat(string theme, EditorInfo info, IEditorManager manager, BindingTrace trace)
    {
        foreach (var language in new[] { "en", "fr", "cn" })
        foreach (var page in new[] { "Empty", "Instructions", "Partial" })
        {
            IEditorInterface? editor = null;
            var name = $"MusicDat-{page}-{language}";
            Capture(theme, name, info.View.FullName!, _ =>
            {
                _language.LoadLanguage(language);
                editor = manager.Create(info.Id);
                CaptureSurface.Pump();
                var root = VisibleView("MusicDatEditorView");
                IEnumerable<FrameworkElement> Visible() => CaptureSurface.Elements(root).Where(item => item.IsVisible);
                bool Shows(string value) => Visible().OfType<TextBlock>().Any(t => t.Text == value);
                string Label(string key, params object[] values) => string.Format(_language.Get("Appearance.MusicDat." + key), values);
                if (!Shows(Label("Empty")) || Shows(Label("Stats", 0, 0)) ||
                    Visible().Any(item => item is DataGrid || item.Name == "AppearanceDocumentToolDivider"))
                    throw new InvalidOperationException("Empty music viewer should only show the open tool and the localized prompt.");
                if (page == "Empty")
                {
                    _runtimeChecks.Add(new NativeLayoutResult(theme, name, []));
                    return _main;
                }

                void Load(string name, string expected)
                {
                    _fixtures.LoadDocument(info, editor, name);
                    CaptureSurface.Pump();
                    if (Shows(Label("Empty")) || !Shows(expected))
                        throw new InvalidOperationException($"Stale script state after loading {name}. Expected {expected}.");
                }

                Load("MusicDat", Label("Stats", 3, 13));
                var tabs = NativeLayoutSnapshot.Logical(root).OfType<TabControl>().ToArray();
                var code = Visible().OfType<TextBox>().Single();
                var help = Visible().OfType<Expander>().Single();
                if (!Shows(Label("Selected", "battle_start")) || !code.IsReadOnly || help.IsExpanded ||
                    code.GetRectFromCharacterIndex(code.GetCharacterIndexFromLineIndex(1)).Top - code.GetRectFromCharacterIndex(0).Top < 17)
                    throw new InvalidOperationException("Unexpected function title, read-only disclosure or pseudocode line spacing.");
                help.IsExpanded = true;
                CaptureSurface.Pump();
                if (!Shows(Label("PseudocodeHelp")))
                    throw new InvalidOperationException("Missing localized pseudocode help.");
                if (page == "Partial")
                {
                    Load("MusicDat-Zero", Label("Stats", 0, 0));
                    Load("MusicDat-Partial", Label("Stats", 2, 3) + "  ·  " + Label("Partial", 1));
                    if (!Shows(Label("Selected", "Update")) || !Shows("▶ Update") ||
                        Visible().OfType<TextBlock>().Any(t => t.FontWeight >= FontWeights.SemiBold) ||
                        !Visible().OfType<TextBlock>().Any(t => t.Text.StartsWith("unused_", StringComparison.Ordinal) &&
                            t.TextTrimming == TextTrimming.CharacterEllipsis && t.ToolTip is string tip && tip.Contains(t.Text)))
                        throw new InvalidOperationException("Engine entry point formatting or full function name tooltip is missing.");
                }
                else
                {
                    if (Visible().OfType<ScrollViewer>().Any(s => s.Name == "AppearanceInspectorTabScroll" && s.ScrollableWidth > 0))
                        throw new InvalidOperationException("The default music script tab strip overflows.");
                    tabs[0].SelectedIndex = 3;
                    CaptureSurface.Pump();
                    var rows = Visible().OfType<DataGridRow>().Where(row => row.ContextMenu != null).ToArray();
                    var command = editor.GetType().GetProperty("FindInAudioExplorerCommand")!.GetValue(editor);
                    if (rows.Length < 2 || command == null)
                        throw new InvalidOperationException("String constants lost the Audio Explorer menu or command.");
                    foreach (var row in rows.Take(2))
                    {
                        var menu = row.ContextMenu;
                        menu.PlacementTarget = row;
                        try
                        {
                            CaptureSurface.Pump();
                            var item = menu.Items.OfType<MenuItem>().Single();
                            if (!ReferenceEquals(item.Command, command) || item.CommandParameter != row.DataContext)
                                throw new InvalidOperationException("Audio Explorer lookup has a missing command or stale row.");
                        }
                        finally { menu.ClearValue(ContextMenu.PlacementTargetProperty); }
                    }
                    tabs[0].SelectedIndex = 4;
                    tabs[1].SelectedIndex = 1;
                    CaptureSurface.Pump();
                    var instructions = Visible().OfType<Expander>().Single();
                    if (instructions.IsExpanded || !Shows(Label("ArgCount", 1)))
                        throw new InvalidOperationException("Missing localized argument count or independent instruction disclosure.");
                    instructions.IsExpanded = true;
                    CaptureSurface.Pump();
                    if (!Shows(Label("InstructionsHelp")) || !Visible().OfType<DataGrid>().Any(g => g.IsReadOnly && g.Items.Count == 6))
                        throw new InvalidOperationException("Missing instruction help or decoded rows.");
                }
                _runtimeChecks.Add(new NativeLayoutResult(theme, name, []));
                return _main;
            }, null, trace, expectedView: info.View, after: () =>
            {
                try
                {
                    SetEnabled(false);
                    var root = VisibleView("MusicDatEditorView");
                    var nodes = NativeLayoutSnapshot.Logical(root).ToArray();
                    var restored = nodes.OfType<TextBlock>().Any(t =>
                        t.GetBindingExpression(TextBlock.TextProperty)?.ParentBinding.Path.Path == "StatusText") &&
                        !nodes.Any(item => item.Name.StartsWith("Appearance", StringComparison.Ordinal)) &&
                        nodes.OfType<TabControl>().SelectMany(t => t.Items.OfType<TabItem>()).Count() == 7;
                    _nativeChecks.Add(new NativeLayoutResult(theme, name, restored ? [] : ["Script tabs, status or layout not restored."]));
                }
                finally
                {
                    if (editor != null) manager.CloseTool(editor);
                    _language.LoadLanguage("cn");
                    CaptureSurface.Pump();
                    SetEnabled(true);
                }
            });
        }
    }
}
