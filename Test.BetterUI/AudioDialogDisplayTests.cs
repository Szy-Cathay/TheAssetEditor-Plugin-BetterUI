using System.Globalization;
using System.Windows.Data;
using Editors.Appearance.Compatibility;

namespace Test.Appearance;

public class AudioDialogDisplayTests
{
    private readonly AudioDialogDisplay _display = new();

    [TestCase(@"audio\audio_projects\base_project.aproj", "base_project.aproj")]
    [TestCase(@"audio\audio_projects\second_project.aproj", "second_project.aproj")]
    [TestCase(@"D:\Wwise\Windows\SoundbanksInfo.xml", "SoundbanksInfo.xml")]
    [TestCase("audio/wwise/配音_for_merging.bnk", "配音_for_merging.bnk")]
    [TestCase(@"D:\Audio\English(UK)\", @"English(UK)\")]
    [TestCase("mix.v2.bnk", "mix.v2.bnk")]
    [TestCase("", "")]
    public void Path_keeps_the_last_segment_and_preserves_the_original(string path, string expected)
    {
        string Part(string mode) => (string)_display.Convert(path, typeof(string), mode, CultureInfo.InvariantCulture);
        Assert.That(Part("Leaf"), Is.EqualTo(expected));
        Assert.That(Part("Parent") + Part("Leaf"), Is.EqualTo(path));
    }

    [Test]
    public void New_languages_remain_visible_and_display_values_never_write_back()
    {
        Assert.That(_display.Convert("FutureLanguage", typeof(string), "Language", CultureInfo.InvariantCulture),
            Is.EqualTo("FutureLanguage"));
        Assert.That(_display.ConvertBack("Chinese", typeof(string), "Language", CultureInfo.InvariantCulture),
            Is.SameAs(Binding.DoNothing));
    }
}
