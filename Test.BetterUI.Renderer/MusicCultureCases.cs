using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Shared.Core.ToolCreation;
using Shared.GameFormats.MusicDat;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    // A minimal in-memory comparison chain per slot lets the real wizard discover
    // its rows, reference candidates and examples without requiring game packs.
    private static MusicDatFile CultureScript(params string[] prefixes)
    {
        var file = new MusicDatFile { Version = 1, Intrinsics = [new() { Name = "Post SoundEvent", ParameterCount = 1 }] };
        foreach (var prefix in prefixes)
        {
            file.Functions.Add(new() { Name = prefix + "test", CodeOffset = (uint)file.Instructions.Count });
            foreach (var state in new[] { "empire", "bretonnia", "cathay" })
            {
                var index = (uint)file.StringConstants.Count;
                file.StringConstants.Add(prefix == "music_b_faction_" ? state : "wh_test_sc_" + state);
                file.StringConstants.Add(prefix + state);
                // Restore scope, compare the key, skip this arm on mismatch, post its event.
                var next = (uint)file.Instructions.Count + 16;
                file.Instructions.AddRange([6, 0, 46, index, 47, 0, 1, 4, next, 0, 46, index + 1, 43, 0, 2, 0]);
            }
            file.Instructions.Add(0);
        }
        return file;
    }

    private void CaptureMusicCultures(string theme, EditorInfo info, BindingTrace trace)
    {
        var assembly = info.View.Assembly;
        var dialog = assembly.GetType("Editors.MusicProjectEditor.Views.AddCultureWizardWindow", true)!;
        var model = assembly.GetType("Editors.MusicProjectEditor.ViewModels.AddCultureWizardViewModel", true)!;
        foreach (var language in new[] { "en", "fr", "cn" })
        foreach (var edit in new[] { false, true })
        foreach (var validation in new[] { false, true })
        {
            DialogLayoutSnapshot? baseline = null;
            var name = $"MusicProject-{(edit ? "Edit" : "Add")}-{language}" + (validation ? "-Validation" : "");
            var nativeTitle = edit ? "Edit Culture - wood_elves" : "Add Culture";
            Capture(theme, name, dialog.FullName!, _ =>
            {
                _language.LoadLanguage(language);
                var vm = Activator.CreateInstance(model, CultureScript("music_b_faction_"),
                    CultureScript("music_c_subculture_", "music_c_ams_", "music_c_ams_pulse_perc_",
                        "music_c_ams_pulse_orch_", "music_c_ams_pulse_ethnic_"))!;
                var slots = (IList)model.GetProperty("Slots")!.GetValue(vm)!;
                if (slots.Count != 6) throw new InvalidOperationException($"Expected six slots. Got {slots.Count}.");
                if (edit)
                {
                    model.GetProperty("AudioState")!.SetValue(vm, "wood_elves");
                    model.GetProperty("SubcultureKey")!.SetValue(vm, "wh_dlc05_sc_wef_wood_elves");
                    var first = slots[0]!;
                    first.GetType().GetProperty("UseExistingAudio")!.SetValue(first, true);
                }
                var window = (Window)Activator.CreateInstance(dialog)!;
                window.Title = nativeTitle;
                window.DataContext = vm;
                baseline = new DialogLayoutSnapshot(window);
                return window;
            }, null, trace, after: () =>
            {
                _language.LoadLanguage("cn");
                SetEnabled(true);
            }, inspect: window =>
            {
                var issues = new List<string>();
                var restored = new List<string>();
                for (var cycle = 0; cycle < 2; cycle++)
                {
                    var nodes = CaptureSurface.Elements(window).ToArray();
                    var cards = nodes.OfType<Border>().Where(b => b.Name == "MusicSlotCard").ToArray();
                    var submit = nodes.OfType<Button>().Single(b => b.IsDefault);
                    var cancel = nodes.OfType<Button>().Single(b => b.IsCancel);
                    var title = edit ? string.Format(_language.Get("Appearance.Music.EditCulture"), "wood_elves") :
                        _language.Get("Appearance.Music.AddCulture");
                    if (window.Title != title || cards.Length != 6 || cards.Any(b => b.CornerRadius != new CornerRadius(8)))
                        issues.Add($"Missing localized title or card layout ({window.Title}, {cards.Length} cards).");
                    if (submit.IsEnabled != edit || submit.RenderSize != cancel.RenderSize || submit.ActualHeight != 30 ||
                        submit.TranslatePoint(default, window).X <= cancel.TranslatePoint(default, window).X ||
                        submit.Content as string != _language.Get("Appearance.Music." + (edit ? "Save" : "Add")) ||
                        !BindingOperations.IsDataBound(submit, UIElement.IsEnabledProperty))
                        issues.Add("Invalid footer size, command, order or CanApply binding.");
                    if (nodes.OfType<TextBlock>().Any(t => t.IsVisible &&
                        (t.FontWeight >= FontWeights.SemiBold || t.FontStyle == FontStyles.Italic || t.Text.Contains("Appearance.Music."))))
                        issues.Add("Unexpected bold, italic or untranslated label.");
                    var check = nodes.OfType<CheckBox>().First(c =>
                        BindingOperations.GetBinding(c, ToggleButton.IsCheckedProperty)?.Path.Path == "UseExistingAudio");
                    var picker = nodes.OfType<ComboBox>().First();
                    if (picker.IsVisible != edit || picker.Items.Count < 2 || (edit && picker.SelectedItem == null) ||
                        check.Content as string != _language.Get("Appearance.Music.Borrow"))
                        issues.Add("Invalid localized reference picker or default selection.");
                    check.SetCurrentValue(ToggleButton.IsCheckedProperty, !edit);
                    CaptureSurface.Pump();
                    if (picker.IsVisible == edit) issues.Add("Borrow toggle did not change picker visibility.");
                    check.SetCurrentValue(ToggleButton.IsCheckedProperty, edit);
                    CaptureSurface.Pump();
                    SetEnabled(false);
                    restored.AddRange(baseline!.Verify(window));
                    if (window.Title != nativeTitle) restored.Add("Original title was not restored.");
                    SetEnabled(true);
                }
                if (validation)
                    CheckMusicValidation(window, edit, issues, restored);
                else if (edit)
                {
                    var expanders = CaptureSurface.Elements(window).OfType<Expander>().ToArray();
                    expanders.Single(x => x.Name == "AppearanceMusicHelp").IsExpanded = true;
                    expanders.First(x => x.Name != "AppearanceMusicHelp").IsExpanded = true;
                    CaptureSurface.Pump();
                    var preview = CaptureSurface.Elements(window).OfType<TextBox>().Single(t => t.IsReadOnly && t.IsVisible);
                    // The wizard debounces input and then computes previews asynchronously.
                    var timeout = System.Diagnostics.Stopwatch.StartNew();
                    while (preview.Text.Length == 0 && timeout.Elapsed < TimeSpan.FromSeconds(3))
                    {
                        System.Threading.Thread.Sleep(20);
                        CaptureSurface.Pump();
                    }
                    if (preview.Text.Length == 0 || !CaptureSurface.Elements(window).OfType<TextBlock>().Any(t =>
                        t.IsVisible && t.Text.Contains("bretonnia") && t.Text.Contains("Wwise")))
                        issues.Add("The advanced preview or the borrowed event did not update.");
                }
                _runtimeChecks.Add(new NativeLayoutResult(theme, name, issues.Distinct().ToArray()));
                _nativeChecks.Add(new NativeLayoutResult(theme, name, restored.Distinct().ToArray()));
            });
        }
    }

    private void CheckMusicValidation(Window window, bool edit, List<string> issues, List<string> restored)
    {
        var vm = window.DataContext;
        var model = vm.GetType();
        var message = CaptureSurface.Elements(window).OfType<TextBlock>().Single(text =>
            BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path == "Error");
        var submit = CaptureSurface.Elements(window).OfType<Button>().Single(b => b.IsDefault);
        var state = edit ? "wood_elves" : "cathay";
        var key = edit ? "wh_test_sc_cathay" : "ca";
        var duplicate = _language.Get("Appearance.Music.Validation.Duplicate");
        var reason = string.Format(duplicate, edit ? key : state);
        var expected = _language.Get("Appearance.Music.Validation.Failed") + "\n  " + reason;

        // Exercise AE's own validator on in-memory copies. No command writes to a pack.
        if (TryApply(state, key) || message.Text != expected || !message.IsVisible || !submit.IsEnabled ||
            model.GetProperty("EditedBattle")!.GetValue(vm) != null || model.GetProperty("EditedCampaign")!.GetValue(vm) != null)
            issues.Add($"Unexpected duplicate handling: {message.Text}");
        var original = (string)model.GetProperty("Error")!.GetValue(vm)!;
        SetEnabled(false);
        if (message.Text != original || !original.StartsWith("The edit did not validate, so nothing was changed:"))
            restored.Add("The original host error binding or value was not preserved.");
        SetEnabled(true);
        if (message.Text != expected) issues.Add("Enabling BetterUI did not translate the existing error.");
        if (TryApply("cathay", "wh_test_sc_cathay") || message.Text !=
            _language.Get("Appearance.Music.Validation.Failed") + "\n  " + string.Format(duplicate, "cathay") +
            "\n  " + string.Format(duplicate, "wh_test_sc_cathay"))
            issues.Add("Battle and campaign validation errors lost their order or identifiers.");
        if (!TryApply("wood_elves", "wh_test_sc_wood_elves") || message.Text.Length != 0)
            issues.Add("A valid culture should clear the previous error.");
        if (TryApply(state, key) || message.Text != expected)
            issues.Add("Repeated validation failed to update the error text.");

        var expanders = CaptureSurface.Elements(window).OfType<Expander>().Where(x => x.Name != "AppearanceMusicHelp").ToArray();
        var slot = expanders[edit ? 1 : 0];
        slot.IsExpanded = true;
        CaptureSurface.Pump();
        var preview = CaptureSurface.Elements(slot).OfType<TextBox>().Single(t => t.IsReadOnly);
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        var previewError = _language.Get("Appearance.Music.Validation.InvalidPreview") + "\n  " + reason;
        while (preview.Text != previewError && timeout.Elapsed < TimeSpan.FromSeconds(3))
        {
            System.Threading.Thread.Sleep(20);
            CaptureSurface.Pump();
        }
        if (preview.Text != previewError) issues.Add($"Unexpected preview diagnostic: {preview.Text}");
        slot.IsExpanded = edit;
        CaptureSurface.Pump();

        bool TryApply(string audioState, string subculture)
        {
            model.GetProperty("AudioState")!.SetValue(vm, audioState);
            model.GetProperty("SubcultureKey")!.SetValue(vm, subculture);
            var result = (bool)model.GetMethod("TryApply")!.Invoke(vm, null)!;
            CaptureSurface.Pump();
            return result;
        }
    }
}
