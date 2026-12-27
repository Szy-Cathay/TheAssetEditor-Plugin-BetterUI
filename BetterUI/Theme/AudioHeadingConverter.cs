using System.Globalization;
using System.Windows.Data;
using Shared.Ui.Common;

namespace Editors.Appearance.Theme;

public sealed class AudioHeadingConverter : IValueConverter
{
    // AE appends a changing file/pack name to its English captions and escapes
    // underscores for Label access keys. Display the suffix as literal text.
    private static readonly (string Prefix, string Key)[] Headings =
    [
        ("Audio Project Explorer", "Appearance.Audio.Project"),
        ("Audio Files Explorer", "Appearance.Audio.Files"),
        ("Sound Engine", "Appearance.Audio.Engine"),
    ];

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string caption)
            return string.Empty;
        foreach (var (prefix, key) in Headings)
            if (caption == prefix || caption.StartsWith(prefix + " - ", StringComparison.Ordinal) ||
                caption.StartsWith(prefix + " – ", StringComparison.Ordinal))
                return LocExtension.GetText(key) + caption[prefix.Length..].Replace("__", "_");
        return caption;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
