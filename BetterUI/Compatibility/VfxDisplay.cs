using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using Material.Icons;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// Convert the host's display strings only. Node keys, selection and XML values stay native.
public sealed class VfxDisplay : IValueConverter, IMultiValueConverter
{
    internal static readonly VfxDisplay Instance = new();

    internal static string Text(string key) => LocExtension.GetText("Appearance.Vfx." + key);

    private static string Format(string key, params object[] fields) =>
        string.Format(CultureInfo.CurrentCulture, Text(key), fields);

    private static string Label(string? kind, string label) => kind switch
    {
        "Effect" or "Emitters" or "References" or "ShaderLibrary" or "EditorData" or "Stack" => Text(kind),
        "Chain" => label.Contains("draws nothing", StringComparison.Ordinal) ? Format("Inactive", Text(kind)) : Text(kind),
        "Override" when label.EndsWith(" (off)", StringComparison.Ordinal) => Format("Off", label[..^6]),
        _ => label,
    };

    private static MaterialIconKind Icon(string? kind) => kind switch
    {
        "Effect" => MaterialIconKind.Creation,
        "Emitters" or "References" => MaterialIconKind.FolderOutline,
        "Emitter" => MaterialIconKind.Fire,
        "Chain" => MaterialIconKind.SourceBranch,
        "Modifier" => MaterialIconKind.Tune,
        "Stack" => MaterialIconKind.LayersOutline,
        "Reference" => MaterialIconKind.LinkVariant,
        "Override" => MaterialIconKind.PencilOutline,
        "ShaderLibrary" => MaterialIconKind.CodeTags,
        "EditorData" => MaterialIconKind.Table,
        _ => MaterialIconKind.CubeOutline,
    };

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var kind = values[0]?.ToString();
        if (parameter is "HasContent")
            return values[1] is int count && (count > 0 || kind is "Emitters" or "Emitter" or "Chain" or
                "Modifier" or "Stack" or "Reference" or "References" or "Override") ? Visibility.Visible : Visibility.Collapsed;
        if (values[1] is not string name)
            return "";
        var label = Label(kind, name);
        return parameter is "Title" ? Format("Title", label) : label;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value?.ToString() ?? "";
        return parameter switch
        {
            "Icon" => Icon(text),
            "Tier" => Tier(text),
            "Range" => Format("Range", text.Replace(" to ", " – ", StringComparison.Ordinal)),
            "HasNote" => string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible,
            "Empty" => IsEmpty(text) ? Visibility.Visible : Visibility.Collapsed,
            "Error" => IsEmpty(text) ? "" : text,
            _ => Message(text, Text),
        };
    }

    private static bool IsEmpty(string text) => text.StartsWith("No file is open.", StringComparison.Ordinal);
    private static string Tier(string name) => name is "Ultra" or "High" or "Medium" ? Text(name) : name;

    // Match known diagnostics, retaining identifiers, asset paths and unfamiliar messages verbatim.
    internal static string Message(string text, Func<string, string> local)
    {
        string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, local(key), args);
        if (text == "this tier") return local("Current");
        if (text == "from Ultra") return local("FromUltra");
        if (text == "Pick a key to delete; a channel keeps at least one") return local("PickKey");
        if (text == "Reading vanilla effects") return local("Reading");
        if (text == "A new effect: pick Emitters to add one. Save asks where it goes.") return local("NewHint");
        if (text == "The vanilla effects are still being read; a new emitter is made from them") return local("Wait");
        if (text.StartsWith("Saved ", StringComparison.Ordinal)) return F("Saved", text[6..]);
        if (text.StartsWith("Could not read the vanilla effects: ", StringComparison.Ordinal))
            return F("ReadFailed", text["Could not read the vanilla effects: ".Length..]);
        if (Match(@"^Read (\d+) vanilla effects$") is { Success: true } read)
            return F("Read", read.Groups[1].Value);
        if (Match(@"^(.+: )no behaviour chain block at this quality tier, so nothing to draw$") is { Success: true } chain)
            return chain.Groups[1].Value + local("MissingChain");
        if (Match(@"^(.+: )its RigidData names no model, so there is nothing to draw$") is { Success: true } model)
            return model.Groups[1].Value + local("MissingModel");
        if (Match(@"^(.+: )the chain has no ps_texture, so nothing is drawn: in vanilla only sound carriers lack one$") is { Success: true } noTexture)
            return noTexture.Groups[1].Value + local("MissingTexture");
        if (Match(@"^(.+: )(emitter type|scene_view_type) (.+) is not drawn$") is { Success: true } unsupported)
        {
            var type = unsupported.Groups[2].Value == "emitter type" ? local("EmitterType") : "scene_view_type";
            return unsupported.Groups[1].Value + F("NoDisplay", type + " " + unsupported.Groups[3].Value);
        }
        if (Match(@"^(.+) is not a valid (.+), so the key keeps (.+)$") is { Success: true } key)
            return F("BadKey", key.Groups[1].Value, key.Groups[2].Value, key.Groups[3].Value);
        if (Match(@"^(.+) did not open: (.+)$") is { Success: true } failed)
            return F("OpenFailed", failed.Groups[1].Value, failed.Groups[2].Value);
        if (Match(@"^(.+: )referenced effect (.+) not found, skipped$") is { Success: true } reference)
            return reference.Groups[1].Value + F("MissingRef", reference.Groups[2].Value);
        if (Match(@"^(?:(.+: )(texture|rigid model) )?(.+) is not in the loaded packs$") is { Success: true } missing)
        {
            var prefix = missing.Groups[2].Success ? missing.Groups[1].Value +
                local(missing.Groups[2].Value == "texture" ? "Texture" : "Model") + " · " : "";
            return prefix + F("MissingFile", missing.Groups[3].Value);
        }
        if (Match(@"^(.+) is not in the loaded packs, or does not read$") is { Success: true } file)
            return F("UnknownRef", file.Groups[1].Value);
        if (Match(@"^(.+) added at Ultra; High and Medium inherit it, having no value of their own to keep$") is { Success: true } added)
            return F("Inherit", added.Groups[1].Value);
        if (Match(@"^(.+) is this effect; a reference to itself would loop$") is { Success: true } self)
            return F("Self", self.Groups[1].Value);
        if (Match(@"^(.+) renamed (.+); a reference to this effect from another file still names .+$") is { Success: true } rename)
            return F("Changed", rename.Groups[1].Value, rename.Groups[2].Value);
        if (Match(@"^(.+) left alone: its block has a different number of (.+), so which one matches is unknown$") is { Success: true } skip)
            return F("Skipped", string.Join(", ", skip.Groups[1].Value.Split(" and ").Select(Tier)), skip.Groups[2].Value);
        return text;

        Match Match(string pattern) => Regex.Match(text, pattern, RegexOptions.NonBacktracking);
    }

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
