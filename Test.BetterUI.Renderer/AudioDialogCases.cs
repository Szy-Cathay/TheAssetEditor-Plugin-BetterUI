using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    // Opt in with -Batch3B -Case AudioDialogs. No project commands or file pickers are invoked.
    private static readonly (string Case, string Type, bool Extra)[] AudioDialogs =
    [
        ("NewAudioProjectWindow", "Editors.Audio.AudioEditor.Presentation.NewAudioProject.NewAudioProjectWindow", true),
        ("AudioProjectConverterWindow", "Editors.Audio.AudioProjectConverter.AudioProjectConverterWindow", true),
        ("AudioProjectMergerWindow", "Editors.Audio.AudioProjectMerger.AudioProjectMergerWindow", true),
        ("DialogueEventMergerWindow", "Editors.Audio.DialogueEventMerger.DialogueEventMergerWindow", true),
    ];

    private static void PopulateAudioDialog(Window window)
    {
        var model = window.DataContext;
        void Field(string key, object value) => model.GetType().GetProperty(key)!.SetValue(model, value);
        const string path = @"audio\audio_projects\example_campaign\localisation\shared_dialogue\campaign_voiceover\regional_subculture\wh3_main_cth\";
        switch (window.GetType().Name)
        {
            case "NewAudioProjectWindow":
                Field("AudioProjectFileName", "campaign_voice");
                Field("AudioProjectDirectory", path);
                break;
            case "AudioProjectConverterWindow":
                Field("AudioProjectName", "campaign_voice");
                Field("VOActorSubstring", "wh3_main_vo_actor_cth, wh3_main_vo_actor_ksl");
                Field("WemsDirectoryPath", @"D:\Samples\wem");
                Field("BnksDirectoryPath", @"D:\Samples\bnk");
                Field("IsUsingWwiseProject", true);
                Field("SoundbanksInfoXmlPath", @"D:\Samples\GeneratedSoundBanks\Windows\SoundbanksInfo.xml");
                break;
            case "AudioProjectMergerWindow":
                Field("MergedAudioProjectName", "campaign_voice");
                Field("OutputDirectoryPath", @"audio\audio_projects");
                Field("BaseAudioProjectPath", path + "base.aproj");
                Field("MergingAudioProjectPath", path + "second.aproj");
                break;
            case "DialogueEventMergerWindow":
                Field("SoundBankSuffix", "test");
                break;
        }
    }

    private static void CheckAudioDialog(Window window, List<string> issues)
    {
        var root = (Grid)window.Content;
        var fields = CaptureSurface.Elements(root).Where(e => e.IsVisible).ToArray();
        var actions = root.Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
        if (actions.Length != 2 || actions[0].RenderSize != actions[1].RenderSize ||
            actions.Any(b => b.Command == null) ||
            BindingOperations.GetBinding(actions[1], UIElement.IsEnabledProperty)?.Path.Path != "IsOkButtonEnabled")
            issues.Add("Expected matching Cancel and primary actions with the original commands and validation.");
        if (fields.OfType<TextBlock>().Any(t => t.FontWeight != FontWeights.Normal))
            issues.Add("Audio dialog has bold text.");
        var paths = fields.OfType<TextBox>().Where(t => t.IsReadOnly).ToArray();
        if (paths.Any(p => p.ToolTip as string != p.Text || p.GetBindingExpression(TextBox.TextProperty) == null ||
            !CaptureSurface.Elements(p).OfType<TextBlock>().Any(t => t.Text == System.IO.Path.GetFileName(p.Text.TrimEnd('\\')) ||
                t.Text == System.IO.Path.GetFileName(p.Text.TrimEnd('\\')) + "\\")))
            issues.Add("A read-only path lost its leaf name, full tooltip or binding.");
        if (fields.OfType<ComboBox>().SingleOrDefault() is { } language &&
            (language.Template.FindName("SelectionSite", language) is not ContentPresenter face ||
             face.ContentTemplate != language.ItemTemplate || !Equals(language.SelectedItem, Property(window.DataContext, "SelectedLanguage"))))
            issues.Add("The selected language and its display template disagree.");
        if (fields.OfType<ListBox>().SingleOrDefault() is not { } list)
            return;

        var banks = (IList)Property(window.DataContext, "ModdedSoundBanks")!;
        if (banks.Count != 0 || !fields.OfType<TextBlock>().Any(t => t.Text.Contains("for_merging")))
            issues.Add("Expected an empty bank list with a hint.");
        var type = banks.GetType().GetGenericArguments()[0];
        banks.Add(Activator.CreateInstance(type, [@"audio\wwise\a_for_merging.bnk", true])!);
        banks.Add(Activator.CreateInstance(type, [@"audio\wwise\b_for_merging.bnk", false])!);
        list.SelectedIndex = 1;
        CaptureSurface.Pump();
        var boxes = CaptureSurface.Elements(list).OfType<CheckBox>().ToArray();
        if (boxes.Length != 2 || list.SelectionMode != SelectionMode.Extended || !HasCount("1 / 2"))
            issues.Add("Highlighting an unchecked bank must not change the checked count.");
        else
        {
            boxes[0].SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            CaptureSurface.Pump();
            if (!HasCount("0 / 2") || actions[1].IsEnabled)
                issues.Add("Unchecking the last bank did not update the count and Generate action.");
            boxes[1].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            CaptureSurface.Pump();
            if (!HasCount("1 / 2") || !actions[1].IsEnabled)
                issues.Add("Checking a bank did not enable generation.");
        }
        banks.RemoveAt(1);
        banks.RemoveAt(0);
        CaptureSurface.Pump();

        bool HasCount(string value) => CaptureSurface.Elements(root).OfType<TextBlock>().Any(t => t.Text.Contains(value));
    }
}
