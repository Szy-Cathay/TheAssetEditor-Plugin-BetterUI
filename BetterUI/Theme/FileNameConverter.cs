using System.Globalization;
using System.IO;
using System.Windows.Data;

namespace Editors.Appearance.Theme;

public sealed class FileNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string { Length: > 0 } path ? Path.GetFileName(path) : parameter as string ?? string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
