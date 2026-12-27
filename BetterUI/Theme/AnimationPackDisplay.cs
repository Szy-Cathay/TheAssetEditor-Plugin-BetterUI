using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes.Wh3;
using Shared.Ui.Common;

namespace Editors.Appearance.Theme;

public sealed class AnimationPackDisplay : IValueConverter
{
    internal static string Label(string key) => LocExtension.GetText("Appearance.AnimationPack." + key);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (parameter is "Name" or "Extension" && value is not string)
            return "";
        if (value is string path)
            return parameter switch
            {
                "Name" => Path.GetFileNameWithoutExtension(path),
                "Extension" => Path.GetExtension(path),
                "Caption" when path == "Animation Pack Editor" => Label("Title"),
                _ => path,
            };

        var kind = value switch
        {
            null => "Empty",
            IAnimationPackFile { IsUnknownFile: true } => "Unsupported",
            AnimationBin or AnimationBinWh3 => "Set",
            AnimationFragmentFile => "Fragment",
            _ => "Unsupported",
        };
        var editable = kind is "Set" or "Fragment";
        return parameter switch
        {
            "Editor" => editable ? Visibility.Visible : Visibility.Collapsed,
            "Hint" => editable ? "" : Label(kind),
            _ => kind,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
