using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using Material.Icons;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// Only format text supplied by AE. File paths, identifiers and numeric values are never written back.
public sealed class BmdDisplay : IValueConverter
{
    internal static readonly BmdDisplay Instance = new();
    internal static string Text(string key) => LocExtension.GetText("Appearance.Bmd." + key);
    internal static string Caption(string key) => Text("Caption." + key);

    private sealed record Kind(string Name, string? Group, string Key, MaterialIconKind Icon);
    private static readonly Kind[] Kinds =
    [
        new("Prop", "Props", "Prop", MaterialIconKind.CubeOutline),
        new("Decal", "Decals", "Decal", MaterialIconKind.StickerOutline),
        new("VFX", "VFX", "VFX", MaterialIconKind.Creation),
        new("Point Light", "Point Lights", "PointLight", MaterialIconKind.LightbulbOutline),
        new("Spot Light", "Spot Lights", "SpotLight", MaterialIconKind.SpotlightBeam),
        new("Sound", "Sounds", "Sound", MaterialIconKind.VolumeHigh),
        new("PolyMesh", "Poly Meshes", "PolyMesh", MaterialIconKind.VectorPolygon),
        new("Light Probe", "Light Probes", "LightProbe", MaterialIconKind.Sphere),
        new("Terrain Hole", "Terrain Holes", "TerrainHole", MaterialIconKind.TriangleOutline),
        new("CSC Info", "Composite Scenes", "CSCInfo", MaterialIconKind.MovieOutline),
        new("BMD", "Referenced BMDs", "BMD", MaterialIconKind.LinkVariant),
        new("Battlefield Building", "Battlefield Buildings", "BattlefieldBuilding", MaterialIconKind.HomeCityOutline),
        new("Battlefield Building Far", "Battlefield Building Fars", "BattlefieldBuildingFar", MaterialIconKind.CityVariantOutline),
        new("Capture Location", "Capture Locations", "CaptureLocation", MaterialIconKind.FlagOutline),
        new("EF Line", "EF Lines", "EFLine", MaterialIconKind.VectorLine),
        new("Go Outline", "Go Outlines", "GoOutline", MaterialIconKind.VectorPolyline),
        new("Non-Terrain Outline", "Non-Terrain Outlines", "NonTerrainOutline", MaterialIconKind.VectorSquare),
        new("Building Projectile Emitter", "Building Projectile Emitters", "BuildingProjectileEmitter", MaterialIconKind.Target),
        new("Zones Template", "Zones Templates", "ZonesTemplate", MaterialIconKind.LayersOutline),
        new("Playable Area", "Playable Areas", "PlayableArea", MaterialIconKind.MapOutline),
        new("Deployment", "Deployments", "Deployment", MaterialIconKind.MapMarkerOutline),
        new("Deployment Zone", null, "DeploymentZone", MaterialIconKind.VectorRectangle),
        new("Deployment Zone Region", null, "DeploymentZoneRegion", MaterialIconKind.VectorPolygon),
        new("Boundary", null, "Boundary", MaterialIconKind.VectorLine),
    ];
    private static readonly Dictionary<string, Kind> Types = Kinds.ToDictionary(k => k.Name);
    private static readonly Dictionary<string, Kind> Groups = Kinds.Where(k => k.Group != null).ToDictionary(k => k.Group!);
    private static readonly HashSet<string> Fields =
    [
        "Type", "Name", "Description", "Version", "BMD String", "Region", "Height Mode",
        "Building Key", "Building Id", "Position Type", "Parent Id", "Uid", "Key", "Location",
        "Radius", "Building Links", "Label", "Purpose", "Vertices", "Triangles", "Outline Points",
        "Lines", "Has Been Set", "Bounding Box", "Flag Version", "Valid North", "Valid South",
        "Valid East", "Valid West", "Category", "Deployment Zones", "Deployment Zone Regions",
        "Orientation", "Snap Facing", "Id", "Boundaries", "Boundary Type", "Points", "First few points",
        "Zones", "Regions", "Objects", "Selected Objects", "Selected Faces", "Selected Vertices",
        "Verts", "Faces",
    ];

    internal static string Group(string header, Func<string, string> local, out MaterialIconKind icon)
    {
        var cut = header.LastIndexOf(" (", StringComparison.Ordinal);
        var group = cut < 0 ? header : header[..cut];
        var kind = Groups.GetValueOrDefault(group);
        icon = kind?.Icon ?? MaterialIconKind.FolderOutline;
        return kind == null ? header : local("Group." + kind.Key) + header[group.Length..];
    }

    internal static string Label(string type, string name, bool title, Func<string, string> local)
    {
        var label = Types.TryGetValue(type, out var kind) ? local("Type." + kind.Key) : type;
        var prefix = type switch
        {
            "Point Light" or "Spot Light" => type + " at ",
            "Terrain Hole" => "Hole at ",
            "Deployment Zone" => "Zone ",
            "Deployment Zone Region" => "Region ",
            _ => null,
        };
        if (prefix != null && name.StartsWith(prefix, StringComparison.Ordinal))
            return label + " " + name[prefix.Length..];
        if (string.IsNullOrEmpty(name) || name == type) return label;
        return title && label.Length != 0 ? label + " · " + name : name;
    }

    private static string Field(string name, Func<string, string> local) =>
        Fields.Contains(name) ? local("Field." + name.Replace(" ", "")) : name;

    internal static string Stats(string text, Func<string, string> local) =>
        Regex.Replace(text, @"(^|  )(Selected Objects|Selected Faces|Selected Vertices|Objects|Verts|Faces):",
            m => m.Groups[1].Value + Field(m.Groups[2].Value, local) + ":");

    private static string Description(string text, Func<string, string> local) =>
        Regex.Replace(text, @"(^|, )(Version|Region|Vertices|Triangles|Points|Zones|Regions|Boundaries|Type|Purpose):",
            m => m.Groups[1].Value + Field(m.Groups[2].Value, local) + ":");

    public sealed record Detail(string Label, string Value);

    internal static IEnumerable<Detail> Details(string text, Func<string, string> local)
    {
        var intro = true;
        foreach (var raw in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.EndsWith(" Details:", StringComparison.Ordinal) && !line[..^9].Contains(':'))
            {
                intro = false;
                continue; // The pinned title already identifies the component.
            }
            var split = line.IndexOf(':');
            if (split < 0)
            {
                var more = Regex.Match(line, @"^\.\.\. and (\d+) more points$");
                var note = more.Success ? string.Format(local("More"), more.Groups[1].Value) :
                    line == "No additional details available for this component type." ? local("NoDetails") : line;
                yield return new(local("ReadOnly"), note);
                continue;
            }
            var key = line[..split];
            var value = line[(split + 1)..].TrimStart();
            if (key == "First few points" || (value.Length == 0 && key is "Name" or "Description")) continue;
            var label = key.StartsWith("Point ", StringComparison.Ordinal) && int.TryParse(key[6..], out _)
                ? string.Format(local("Point"), key[6..]) : Field(key, local);
            if (intro && key == "Description" && value.StartsWith("Version: ", StringComparison.Ordinal) &&
                text.Contains("\n  " + value + "\r", StringComparison.Ordinal)) continue;
            if (intro && key == "Type" && Types.TryGetValue(value, out var kind)) value = local("Type." + kind.Key);
            else if (intro && key == "Description") value = Description(value, local);
            else if ((key == "Has Been Set" || key.StartsWith("Valid ", StringComparison.Ordinal) || key == "Snap Facing") &&
                bool.TryParse(value, out var flag)) value = local(flag ? "Yes" : "No");
            yield return new(label, value);
        }
    }

    private static string Property(object item, string name) => item.GetType().GetProperty(name)?.GetValue(item) as string ?? "";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var mode = parameter as string;
        var absent = value == null || value == DependencyProperty.UnsetValue;
        if (mode == "Empty") return absent ? Visibility.Visible : Visibility.Collapsed;
        if (mode == "Loaded") return absent ? Visibility.Collapsed : Visibility.Visible;
        if (mode == "Rows") return Details(value as string ?? "", Text).ToArray();
        if (mode == "Description") return Description(value as string ?? "", Text);
        if (absent) return mode == "Delete" ? Caption("DeleteTheSelectedElementDelIn") : "";
        if (mode is "Group" or "GroupIcon")
        {
            var group = Group((string)value!, Text, out var glyph);
            return mode == "GroupIcon" ? glyph : group;
        }

        var type = Property(value!, "ElementType");
        if (mode == "Icon") return Types.GetValueOrDefault(type)?.Icon ?? MaterialIconKind.CubeOutline;
        var title = Label(type, Property(value!, "DisplayName"), mode != "Node", Text);
        return mode == "Delete" ? string.Format(Text("DeleteTarget"), title) : title;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
