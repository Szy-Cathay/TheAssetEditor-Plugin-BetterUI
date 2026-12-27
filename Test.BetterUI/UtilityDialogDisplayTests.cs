using System.Globalization;
using System.Windows.Data;
using Editors.Appearance.Compatibility;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes.Wh3;

namespace Test.Appearance;

public class UtilityDialogDisplayTests
{
    private readonly UtilityDialogDisplay _display = new();

    [TestCase("Folder", "Saved under packs - this is a new host message.")]
    [TestCase("Folder", "Custom path - only the file name below is yours to choose.")]
    [TestCase("Severity", "NewSeverity")]
    public void Unknown_host_messages_remain_intact(string mode, string message)
    {
        Assert.That(_display.Convert(message, typeof(string), mode, CultureInfo.InvariantCulture), Is.EqualTo(message));
        Assert.That(_display.ConvertBack(message, typeof(string), mode, CultureInfo.InvariantCulture),
            Is.SameAs(Binding.DoNothing));
    }

    [Test]
    public void Picker_displays_the_original_fragment_path()
    {
        const string path = @"animations\战役\main.bin";
        var fragment = new AnimationBinWh3(path) { Name = "main" };
        Assert.That(_display.Convert(fragment, typeof(string), "Path", CultureInfo.InvariantCulture), Is.EqualTo(path));
        Assert.That(fragment.FileName, Is.EqualTo(path));
    }

    [Test]
    public void Report_columns_keep_minimum_widths_and_give_extra_space_to_details()
    {
        double Width(double available, string mode) =>
            (double)_display.Convert(available, typeof(double), mode, CultureInfo.InvariantCulture);

        Assert.That(Width(0, "ItemName"), Is.GreaterThan(0));
        Assert.That(Width(320, "Details"), Is.GreaterThan(0));
        Assert.That(Width(900, "ErrorType"), Is.EqualTo(Width(1600, "ErrorType")));
        Assert.That(Width(1600, "Details"), Is.GreaterThan(Width(900, "Details")));
        Assert.That(Width(1600, "Details") + Width(1600, "ErrorType") + Width(1600, "ItemName"),
            Is.LessThanOrEqualTo(1600));
    }
}
