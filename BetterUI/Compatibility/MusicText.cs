using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Data;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// AE 0.81 supplies these display strings in English even in a localized session.
// Keep the editor's IDs, scripts, validation messages and view models intact.
public sealed partial class MusicText : IValueConverter
{
    private static readonly MusicText Instance = new();

    internal static string Get(string key, params object[] args)
    {
        var format = LocExtension.GetText("Appearance.Music." + key);
        return args.Length == 0 ? format : string.Format(CultureInfo.CurrentCulture, format, args);
    }

    internal static Binding Display(string path) => new(path)
    {
        Mode = BindingMode.OneWay, Converter = Instance, ConverterParameter = path, FallbackValue = "",
    };

    internal static void Translate(LayoutEdits edits, TextBlock text)
    {
        if (BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path is { } path)
            edits.Rebind(text, TextBlock.TextProperty, Display(path));
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value?.ToString() ?? "";
        if (text.Length == 0)
            return "";
        return parameter switch
        {
            "Label" => Get(text),
            "StatusText" => Status(text),
            "Title" or "SelectedEvent.Title" => Slot(text) is { } key ? Get(key) : text,
            "Description" => Slot(text) is { } slot ? Get(slot + "Help") : Get("UnknownSlot", text),
            "SelectedEvent.Note" or "AudioSupportNote" => AudioNote(text),
            "EventText" when text.EndsWith(" (borrowed)", StringComparison.Ordinal) =>
                Get("BorrowedEvent", text[..^" (borrowed)".Length]),
            "Summary" => Summary(text),
            "AudioSummary" => AudioSummary(text),
            "AudioStateHelp" or "SubcultureKeyHelp" => FieldHelp((string)parameter, text),
            "MissingFileWarning" when text.StartsWith("battle_music.dat ") => Get("MissingBattle"),
            "MissingFileWarning" when text.StartsWith("campaign_music.dat ") => Get("MissingCampaign"),
            "EventInfo" => EventInfo(text),
            "Scope" => Get(value is 1 ? "OnePlace" : "Places", value!),
            "Preview" when text == "Fill in the fields above to see what will be inserted." => Get("Fill"),
            "Preview" when text.StartsWith("If left out: ") => Skipped(text),
            "Error" or "Preview" => ValidationText(text),
            _ => text,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static string? Slot(string text) => text switch
    {
        "music_b_faction_" or "Battle theme" => "Battle",
        "music_c_subculture_" or "Campaign map theme" => "Campaign",
        "music_c_ams_" or "Ambient fragments" => "Ambient",
        "music_c_ams_pulse_perc_" or "Enemy pulse - percussion" => "Percussion",
        "music_c_ams_pulse_orch_" or "Enemy pulse - orchestral" => "Orchestral",
        "music_c_ams_pulse_ethnic_" or "Enemy pulse - ethnic" => "Ethnic",
        _ => null,
    };

    private static string FieldHelp(string key, string text)
    {
        const string marker = "For example: ";
        var start = text.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return text;
        var example = text[(start + marker.Length)..];
        return Get(key) + (example is "" or "(that file is not loaded)" ? "" : "  " + Get("Example", example));
    }

    private static string Status(string text)
    {
        if (text == "New music project - add a culture to start") return Get("New");
        if (text == "Build failed") return Get("BuildFailed");
        if (text.StartsWith("Saved ")) return Get("Saved", text[6..]);
        if (text.StartsWith("Removed ")) return Get("Removed", text[8..]);
        if (Regex.Match(text, @"^(\d+) culture\(s\)$") is { Success: true } count)
            return Get("Count", count.Groups[1].Value);
        if (Regex.Match(text, @"^(Added|Updated) (.+) - (\d+) new event\(s\)$") is { Success: true } change)
            return Get(change.Groups[1].Value, change.Groups[2].Value, change.Groups[3].Value);
        if (Regex.Match(text, @"^Built (.+) and the music banks into (.+)$") is { Success: true } build)
            return Get("Built", build.Groups[1].Value, build.Groups[2].Value);
        return text;
    }

    private static string Summary(string text)
    {
        var match = Regex.Match(text, @"^(\d+) own(?:, (\d+) borrowed)?$");
        if (!match.Success) return text;
        return Get("Own", match.Groups[1].Value) +
               (match.Groups[2].Success ? " · " + Get("BorrowCount", match.Groups[2].Value) : "");
    }

    private static string AudioSummary(string text)
    {
        if (text == "borrowed") return Get("Borrowed");
        if (text == "none yet") return Get("None");
        var match = Regex.Match(text, @"^(\d+) wavs?(?:, (\d+) branch(?:es)?)?$");
        if (!match.Success) return text;
        return match.Groups[1].Value + " WAV" +
               (match.Groups[2].Success ? " · " + Get("Branches", match.Groups[2].Value) : "");
    }

    private static string EventInfo(string text)
    {
        if (text == "Choose an existing culture to borrow from.") return Get("Choose");
        if (Regex.Match(text, @"^Reuses '(.+)''s audio - no new Wwise event needed\.$") is { Success: true } reuse)
            return Get("Reuse", reuse.Groups[1].Value);
        if (Regex.Match(text, @"^Needs a new Wwise event named exactly (.+) - the script builds this name ") is { Success: true } exact)
            return Get("Exact", exact.Groups[1].Value);
        if (Regex.Match(text, @"^Needs a new Wwise event named (.+)\.$") is { Success: true } create)
            return Get("Create", create.Groups[1].Value);
        return text;
    }

    private static string AudioNote(string text)
    {
        if (Regex.Match(text, @"^Borrows '(.+)''s music,") is { Success: true } reuse)
            return Get("Reuse", reuse.Groups[1].Value);
        if (text.StartsWith("This event can only select music")) return Get("ExistingOnly");
        if (text.StartsWith("This event's name matches no vanilla")) return Get("UnknownEvent");
        if (text.StartsWith("The tree says which wavs")) return Get("Tree");
        if (text.StartsWith("An adaptive music pulse")) return Get("PulseDetail");
        if (text.StartsWith("Ambient fragments -")) return Get("FragmentDetail");
        if (!text.StartsWith("Audio can be added to this event")) return text;
        if (text.Contains("adaptive music pulse")) return Get("Pulse");
        if (text.Contains("ambient fragments")) return Get("Fragment");
        return Get("Audio");
    }

    private static string Skipped(string text)
    {
        if (text.Contains("no culture has been set")) return Get("NoBattle");
        if (text.Contains("campaign music never changes")) return Get("NoCampaign");
        if (text.Contains("no fragment culture chosen")) return Get("NoAmbient");
        if (text.Contains("music_c_ams_pulse_perc_agnostic")) return Get("NoPercussion");
        if (text.Contains("no agnostic fallback")) return Get("Silent");
        return text;
    }
}
