using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Shapes;

namespace Editors.Appearance.Theme;

public sealed class HeaderIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Image or Path || value?.GetType().Namespace == "Material.Icons.WPF";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
