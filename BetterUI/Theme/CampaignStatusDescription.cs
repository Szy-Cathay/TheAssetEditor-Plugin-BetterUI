using System.Globalization;
using System.Windows.Data;
using Shared.Ui.Common;

namespace Editors.Appearance.Theme;

public sealed class CampaignStatusDescription : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string name || name.Length == 0) return "";
        const string prefix = "status_stance_";
        if (name.StartsWith(prefix, StringComparison.Ordinal) && name[prefix.Length..] is
            "march" or "ambush" or "raid" or "camp" or "muster" or "siege" or "blockade" or
            "channeling" or "set_camp_raiding" or "tunneling" or "raise_dead")
            return string.Format(culture, Text("Stance"), Text(name[prefix.Length..]));

        return Text(name switch
        {
            "global" or "status_normal" or "status_battle" or "status_deploy" or
            "status_battle_attacker" or "status_battle_defender" or "status_out_of_ap_normal" => name,
            _ => "Custom",
        });
    }

    private static string Text(string key) => LocExtension.GetText("Appearance.Campaign." + key);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
