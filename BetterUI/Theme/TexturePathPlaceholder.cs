using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Editors.Appearance.Theme;

public sealed class TexturePathPlaceholder : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [TextBox input, string { Length: 0 }, not null, false, false] &&
        input.GetBindingExpression(TextBox.TextProperty) is
            { Status: BindingStatus.Active, HasError: false, ResolvedSource: not null, ResolvedSourcePropertyName: "Path" }
            ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
