using System.Globalization;
using Editors.Appearance.Compatibility;

namespace Test.Appearance;

public partial class ThemeTests
{
    [TestCase("cn")]
    [TestCase("en")]
    [TestCase("fr")]
    public void Music_diagnostics_follow_AE_language_without_changing_identifiers_or_script_text(string language)
    {
        var converter = new MusicText();
        string Display(string value, string field = "Error") =>
            (string)converter.Convert(value, typeof(string), field, CultureInfo.InvariantCulture);
        string Label(string key, params object[] values) =>
            string.Format(_language.Get("Appearance.Music.Validation." + key), values);
        try
        {
            _language.LoadLanguage(language);
            const string prefix = "The edit did not validate, so nothing was changed:\r\n  ";
            const string existing = "'cathay' already has an entry in every requested slot - nothing to add.";
            const string unsupported = "Future validation error (cust_42): keep {1}.";
            const string script = "if (value == \"cathay\")\n  PostSoundEvent(\"music_b_faction_cathay\");\n";
            const string blocked = "'wh_test_sc_01' cannot be copied: ";
            var reasons = new[]
            {
                ("First arm of the chain - it has no scope prologue, so it cannot be copied.", "FirstBranch"),
                ("This arm reuses another arm's body instead of setting anything of its own.", "SharedBranch"),
                ("This arm sets the culture in more than one branch, so a copy would be ambiguous.", "AmbiguousBranch"),
            };
            Assert.Multiple(() =>
            {
                Assert.That(Display(prefix + existing + "\r\n  " + unsupported),
                    Is.EqualTo(Label("Failed") + "\r\n  " + Label("Duplicate", "cathay") + "\r\n  " + unsupported));
                Assert.That(Display("This change does not validate:\n  " + existing, "Preview"),
                    Is.EqualTo(Label("InvalidPreview") + "\n  " + Label("Duplicate", "cathay")));
                Assert.That(Display("Nothing was selected to add."), Is.EqualTo(Label("NoneSelected")));
                Assert.That(Display("No entry in this chain can be copied.", "Preview"), Is.EqualTo(Label("NoSource")));
                Assert.That(Display("'custom_id' is not in this chain. Available: wh_2, wh_3", "Preview"),
                    Is.EqualTo(Label("MissingReference", "custom_id", "wh_2, wh_3")));
                foreach (var (reason, key) in reasons)
                {
                    var expected = Label("Blocked", "wh_test_sc_01", Label(key));
                    Assert.That(Display(blocked + reason, "Preview"), Is.EqualTo(expected));
                    Assert.That(Display("Battle theme (battle_fn_1): " + blocked + reason),
                        Is.EqualTo(Label("Slot", _language.Get("Appearance.Music.Battle"), "battle_fn_1", expected)));
                }
                Assert.That(Display("The preview could not be built: " + unsupported, "Preview"),
                    Is.EqualTo(Label("PreviewFailed", unsupported)));
                Assert.That(Display("(no preview available)", "Preview"), Is.EqualTo(Label("Unavailable")));
                Assert.That(Display("music_fn@13: string variable index 71 out of range."),
                    Is.EqualTo(Label("StringVariable", "music_fn@13", "71")));
                Assert.That(Display("music_fn@9: PICK_ONE_OF selects between 2 options but choice point 5 declares 7."),
                    Is.EqualTo(Label("OptionCount", "music_fn@9", "2", "5", "7")));
                Assert.That(Display("music_fn@17: call to 45 is not the start of any function."),
                    Is.EqualTo(Label("Call", "music_fn@17", "45")));
                Assert.That(Display("MusicDat parse finished with 42 bytes remaining of 106"),
                    Is.EqualTo(Label("UnreadBytes", "42", "106")));
                Assert.That(Display(script, "Preview"), Is.EqualTo(script));
                Assert.That(Display(unsupported), Is.EqualTo(unsupported));
                Assert.That(Display(""), Is.Empty);
            });
        }
        finally
        {
            _language.LoadLanguage("cn");
        }
    }
}
