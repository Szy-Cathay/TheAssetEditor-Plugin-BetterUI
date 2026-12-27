using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Shared.Ui.Common;

namespace Editors.Appearance.Theme;

public sealed class KeyframeDisplay : IValueConverter
{
    // Scope the simpler card and tab headers to this inspector, including its scene cards.
    public static readonly DependencyProperty IsInspectorProperty = DependencyProperty.RegisterAttached(
        "IsInspector", typeof(bool), typeof(KeyframeDisplay),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetIsInspector(DependencyObject obj) => (bool)obj.GetValue(IsInspectorProperty);
    public static void SetIsInspector(DependencyObject obj, bool value) => obj.SetValue(IsInspectorProperty, value);

    internal static string Label(string key) => LocExtension.GetText("Appearance.Keyframe." + key);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string ?? "";
        if (parameter is "Duration")
        {
            // Use the same culture as AE's float.TryParse. Never write this string back.
            return float.TryParse(text, out var seconds) && float.IsFinite(seconds)
                ? seconds.ToString("F3", CultureInfo.CurrentCulture) : text;
        }
        if (parameter is not ("Names" or "Bones"))
        {
            var help = parameter as string ?? "";
            if (text.Length == 0) return help.Length == 0 ? null! : help;
            return help.Length == 0 ? text : text + Environment.NewLine + help;
        }

        // AE already filters animroot and reports the current names in selection order.
        if (text.Length == 0 || text == LocExtension.GetText("AnimationKeyframeEditor.SelectedBones.Off"))
            return parameter is "Names" ? null! : Label("Off");
        if (text == LocExtension.GetText("AnimationKeyframeEditor.SelectedBones.None"))
            return parameter is "Names" ? null! : Label("None");
        if (parameter is "Names") return text;
        var count = text.Split(", ", StringSplitOptions.RemoveEmptyEntries).Length;
        return count == 1 ? Label("Selected") : string.Format(culture, Label("Multiple"), count);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
