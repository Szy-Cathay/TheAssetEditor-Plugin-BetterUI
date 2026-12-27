using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Editors.Appearance.Compatibility;
using Shared.Ui.Common;

namespace Editors.Appearance.Theme;

// AE owns the commands and the per-document binding proxy on the header grid.
// Use that very same menu for the padding around the header.
public sealed class WorkspaceTabBorder : Border
{
    public WorkspaceTabBorder() => Loaded += (_, _) =>
    {
        ContextMenu = EditorSurfaceStyles.Descendants(this).OfType<Grid>()
            .FirstOrDefault(grid => grid.ContextMenu != null)?.ContextMenu;
    };
}

public sealed class IsContextMenu : IValueConverter
{
    public object Convert(object value, Type type, object parameter, CultureInfo culture) => value is ContextMenu;
    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class NodeMenuLabel : IValueConverter
{
    public object Convert(object value, Type type, object parameter, CultureInfo culture)
    {
        var key = value switch
        {
            "Import" => "Import", "Create" => "Create", "Export" => "Export", "Open" => "Open",
            "Reports" => "Reports", "Advanced Import" => "AdvancedImport", "Advanced Export" => "AdvancedExport",
            "Export as Terry project" => "Terry", "Export as WebM" => "WebM", "Export as IVF" => "IVF",
            "Generate Rmv to Text" => "RmvReport",
            "Make Editable" => "Editable", "Ungroup" => "Ungroup", "Lock" => "Lock", "Unlock" => "Unlock",
            "Invert Selection" => "Invert", "Select Similarly Named" => "Similar", "Remove" => "Remove",
            _ => null,
        };
        return key == null ? value : LocExtension.GetText("Appearance.Context." + key);
    }

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
}
