using System.Globalization;
using System.Windows.Data;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

public sealed class AudioDialogDisplay : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value?.ToString() ?? "";
        if (parameter is "Language")
            return text is "Chinese" or "EnglishUK" or "FrenchFrance" or "German" or "Italian" or "Polish"
                or "Russian" or "SpanishSpain" or "Sfx" ? LocExtension.GetText("Appearance.AudioDialog." + text) : text;

        // Pack paths can use either separator. Keep a trailing slash with the final folder.
        var end = text.AsSpan().TrimEnd(@"\/").LastIndexOfAny('\\', '/') + 1;
        return parameter switch
        {
            "Leaf" => text[end..],
            "Parent" => text[..end],
            _ => text
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
