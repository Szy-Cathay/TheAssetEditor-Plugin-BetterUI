using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Editors.Appearance.Theme;

public sealed class ComboEditorPadding : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Thickness inset ? new Thickness(Math.Max(0, inset.Left - 2), inset.Top, inset.Right, inset.Bottom) : new Thickness();

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
