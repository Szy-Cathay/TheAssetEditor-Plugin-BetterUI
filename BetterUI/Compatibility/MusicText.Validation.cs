using System.Text.RegularExpressions;

namespace Editors.Appearance.Compatibility;

public sealed partial class MusicText
{
    // AE reports validation failures as a single string, both on submit and in
    // the per-slot preview. Never translate individual lines of a script.
    private static string ValidationText(string text)
    {
        const string submit = "The edit did not validate, so nothing was changed:";
        const string preview = "This change does not validate:";
        const string failed = "The preview could not be built: ";
        if (text.StartsWith(failed, StringComparison.Ordinal))
            return Get("Validation.PreviewFailed", Problem(text[failed.Length..]));

        var end = text.IndexOf('\n');
        if (end < 0)
            return Problem(text);
        var heading = text[..end].TrimEnd('\r') switch
        {
            submit => "Validation.Failed",
            preview => "Validation.InvalidPreview",
            _ => null,
        };
        if (heading == null)
            return text;

        var lines = text.Split('\n');
        lines[0] = Get(heading) + (lines[0].EndsWith('\r') ? "\r" : "");
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            var start = line.Length - line.TrimStart(' ', '\t').Length;
            var body = line[start..].TrimEnd('\r');
            lines[i] = line[..start] + Problem(body) + line[(start + body.Length)..];
        }
        return string.Join('\n', lines);
    }

    private static string Problem(string text)
    {
        // Submit prepends the slot and the function name to the same reference
        // problems that PreviewSlot returns on their own.
        if (Regex.Match(text, @"\A(.+?) \(([^()]+)\): (.+)\z", RegexOptions.NonBacktracking) is { Success: true } context)
        {
            var message = context.Groups[3].Value;
            if (ReferenceProblem(message) is { } translated)
            {
                var title = context.Groups[1].Value;
                return Get("Validation.Slot", Slot(title) is { } key ? Get(key) : title, context.Groups[2].Value, translated);
            }
        }
        if (ReferenceProblem(text) is { } reference)
            return reference;

        foreach (var (pattern, key) in Diagnostics.Rules)
        {
            var match = pattern.Match(text);
            if (match.Success)
                return Get("Validation." + key, match.Groups.Skip<Group>(1).Select(g => g.Value).ToArray());
        }
        return text;
    }

    private static string? ReferenceProblem(string text)
    {
        if (text == "No entry in this chain can be copied.")
            return Get("Validation.NoSource");
        if (!text.StartsWith('\''))
            return null;
        if (Regex.Match(text, @"\A'(.+)' is not in this chain\. Available: (.*)\z") is { Success: true } missing)
            return Get("Validation.MissingReference", missing.Groups[1].Value, missing.Groups[2].Value);
        if (Regex.Match(text, @"\A'(.+)' cannot be copied: (.+)\z") is not { Success: true } blocked)
            return null;
        var reason = blocked.Groups[2].Value switch
        {
            "First arm of the chain - it has no scope prologue, so it cannot be copied." => Get("Validation.FirstBranch"),
            "This arm reuses another arm's body instead of setting anything of its own." => Get("Validation.SharedBranch"),
            "This arm sets the culture in more than one branch, so a copy would be ambiguous." => Get("Validation.AmbiguousBranch"),
            var other => other,
        };
        return Get("Validation.Blocked", blocked.Groups[1].Value, reason);
    }

    // Match whole messages only. Captures are identifiers, addresses or counts
    // taken verbatim from AE. Unknown diagnostics pass through unchanged.
    private static class Diagnostics
    {
        internal static readonly (Regex Pattern, string Key)[] Rules =
        [
            Rule(@"'(.+)' already has an entry in every requested slot - nothing to add\.", "Duplicate"),
            Rule(@"Nothing was selected to add\.", "NoneSelected"),
            Rule(@"\(could not re-locate this slot in a copy of the file\)", "SlotMissing"),
            Rule(@"\(could not re-locate the function after the edit\)", "FunctionMissing"),
            Rule(@"\(no preview available\)", "Unavailable"),
            Rule(@"(.+): does not disassemble into whole instructions\.", "Incomplete"),
            Rule(@"(.+@\d+): jump to (\d+) is not an instruction boundary in this function\.", "Jump"),
            Rule(@"(.+@\d+): call to (\d+) is not the start of any function\.", "Call"),
            Rule(@"(.+@\d+): trigger index (\d+) out of range\.", "Trigger"),
            Rule(@"(.+@\d+): variable index (\d+) out of range\.", "Variable"),
            Rule(@"(.+@\d+): string variable index (\d+) out of range\.", "StringVariable"),
            Rule(@"(.+@\d+): string constant index (\d+) out of range\.", "StringConstant"),
            Rule(@"(.+@\d+): intrinsic index (\d+) out of range\.", "Intrinsic"),
            Rule(@"choice point table has (\d+) entries but the code contains (\d+) PICK_ONE_OF instructions\.", "ChoiceCount"),
            Rule(@"(.+@\d+): PICK_ONE_OF names choice point (-?\d+), but it is the (\d+) th in bytecode order and the id has to match that position\.", "ChoiceId"),
            Rule(@"(.+@\d+): PICK_ONE_OF selects between (\d+) options but choice point (-?\d+) declares (\d+)\.", "OptionCount"),
            Rule(@"Refusing to edit code: these functions do not disassemble exactly, so their instruction boundaries are unknown and relocation would corrupt them: (.+)", "UnsafeEdit"),
            Rule(@"Address (-?\d+) is not an instruction boundary\.(?: \(Parameter 'atAddress'\))?", "BadAddress"),
            Rule(@"MusicDat parse finished with (\d+) bytes remaining of (\d+)", "UnreadBytes"),
            Rule(@"MusicDat string at offset (\d+) claims (\d+) bytes, but only (\d+) remain", "TruncatedString"),
        ];

        private static (Regex, string) Rule(string pattern, string key) =>
            (new Regex(@"\A" + pattern + @"\z", RegexOptions.NonBacktracking), key);
    }
}
