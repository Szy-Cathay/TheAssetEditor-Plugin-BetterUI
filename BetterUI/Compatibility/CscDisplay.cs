using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using Material.Icons;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// Display-only conversion. AE uses the literal mode strings as selection keys and serializes them.
public sealed class CscDisplay : IValueConverter, IMultiValueConverter
{
    internal static readonly CscDisplay Instance = new();
    internal static string Text(string key) => LocExtension.GetText("Appearance.Csc." + key);
    internal static string Caption(string key) => Text("Caption." + key);

    private static readonly Dictionary<string, (string Key, MaterialIconKind Icon)> Kinds = new()
    {
        ["Model"] = ("Caption.Model", MaterialIconKind.CubeOutline),
        ["VariantModel"] = ("Caption.VariantModel", MaterialIconKind.CubeScan),
        ["Vfx"] = ("Caption.VFX", MaterialIconKind.Creation),
        ["Sfx"] = ("Caption.SFX", MaterialIconKind.VolumeHigh),
        ["Animation"] = ("Caption.Animation", MaterialIconKind.MovieOpenOutline),
        ["AnimationNodeTransform"] = ("AnimationNodeTransform", MaterialIconKind.Bone),
        ["Camera"] = ("Caption.Camera", MaterialIconKind.CameraOutline),
        ["PointLight"] = ("Caption.PointLight", MaterialIconKind.LightbulbOutline),
        ["SpotLight"] = ("Caption.SpotLight", MaterialIconKind.SpotlightBeam),
        ["Prefab"] = ("Caption.Prefab", MaterialIconKind.PackageVariant),
        ["Composite Scene"] = ("Caption.CompositeScene", MaterialIconKind.LayersOutline),
        ["Group"] = ("Group", MaterialIconKind.FolderOutline),
        ["SoundSphere"] = ("SoundSphere", MaterialIconKind.SurroundSound),
        ["CameraShake"] = ("CameraShake", MaterialIconKind.CameraBurst),
        ["Unknown"] = ("Unknown", MaterialIconKind.FileOutline),
    };

    private static string Kind(string name)
    {
        var label = name switch { "RootRef" => "Composite Scene", "Locator" => "Group", _ => name };
        return Kinds.TryGetValue(label, out var item) ? Text(item.Key).TrimEnd('.', '…') : name;
    }

    // AE falls back to a raw group identifier for unnamed elements. Do not translate actual
    // assets or custom headers even if their names happen to look like a built-in identifier.
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var name = values[0] as string ?? "";
        if (values[1] is not string kind || !string.IsNullOrEmpty(values[2] as string) ||
            !string.IsNullOrEmpty(values[3] as string) || name.IndexOf("] ", StringComparison.Ordinal) is not > 0)
            return name;
        var end = name.IndexOf(']') + 1;
        var fallback = kind switch
        {
            "Camera" => "camera", "PointLight" => "point_light", "SpotLight" => "spot_light",
            "Group" => "group", "Composite Scene" => "root_ref", "Model" or "VariantModel" => "model",
            "Vfx" => "vfx", "Sfx" => "sfx", "Animation" => "animation", "Prefab" => "prefab",
            _ => null,
        };
        if (name[(end + 1)..] != fallback) return name;
        return parameter is "Inspector" ? name[..end] + " " + Kind(kind) : name[..end];
    }

    public object[] ConvertBack(object value, Type[] targets, object parameter, CultureInfo culture) =>
        targets.Select(_ => Binding.DoNothing).ToArray();

    private static string Channel(string name)
    {
        var axis = name.Length > 2 && name[^2] == ' ' && "XYZRGB".Contains(name[^1]);
        var field = axis ? name[..^2] : name;
        var key = field switch
        {
            "Scale" or "Weight" => "Caption." + field,
            "Position" or "Rotation" => field,
            "camera_fov" => "Fov", "camera_roll" => "Roll", "camera_near_distance" => "Near",
            "camera_far_distance" => "Far", "camera_focal_depth" => "Depth", "camera_focal_width" => "Width",
            "camera_focal_falloff_near" => "NearFalloff", "camera_focal_falloff_far" => "FarFalloff",
            "camera_kernal_radius_foreground" => "Foreground", "camera_kernal_radius_background" => "Background",
            "camera_pivot_distance" => "Pivot",
            "point_light_colour" or "spot_light_colour" => "Colour",
            "point_light_intensity" or "spot_light_intensity" => "Caption.Intensity",
            "point_light_range" => "Range", "spot_light_length" => "Length",
            "spot_light_inner_angle" => "Caption.Inner", "spot_light_outer_angle" => "Caption.Outer",
            "point_light_scatter_diameter" or "spot_light_scatter_diameter" => "Scatter",
            "game_time_multiplier" => "GameTime", "scene_time_multiplier" => "SceneTime",
            _ => null,
        };
        if (field.StartsWith("param ", StringComparison.Ordinal)) return Text("Param") + name[5..];
        return key == null ? name : Text(key) + (axis ? name[^2..] : "");
    }

    private static string Status(string s)
    {
        const string undo = "This change can't be undone: the scene could not be written (";
        if (s.StartsWith(undo, StringComparison.Ordinal) && s.EndsWith(')'))
            return string.Format(Text("UndoError"), s[undo.Length..^1]);
        if (s.StartsWith("Saved ", StringComparison.Ordinal)) return string.Format(Text("Saved"), s[6..]);
        var match = Regex.Match(s, @"^(\d+) elements, ROOT v(\d+), duration ([\d.,]+)s( \(manifest not editable .+\))?$");
        if (match.Success)
            return string.Format(Text("Summary"), match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value)
                + (match.Groups[4].Success ? " · " + Text("Warning") : "");
        match = Regex.Match(s, @"^Added (\w+) element \[(-?\d+)\](?: under \[(-?\d+)\])?$");
        if (match.Success)
            return string.Format(Text(match.Groups[3].Success ? "Under" : "Added"), Kind(match.Groups[1].Value),
                match.Groups[2].Value, match.Groups[3].Value);
        match = Regex.Match(s, @"^\[(-?\d+)\] (?:attached to \[(-?\d+)\]|detached \(top level\))$");
        if (match.Success)
            return string.Format(Text(match.Groups[2].Success ? "Attached" : "Detached"), match.Groups[1].Value, match.Groups[2].Value);
        return s switch
        {
            "Nested elements live inside their carrier's record and cannot be deleted individually" => Text("NestedDelete"),
            "Elements of a referenced scene are display-only - edit the referenced .csc instead" => Text("External"),
            "Elements of a referenced scene are display-only and cannot be re-parented" => Text("ReferenceParent"),
            "Nested elements are bound to their carrier record and cannot be re-parented" => Text("NestedParent"),
            "Cannot reparent: would create a cycle" => Text("Cycle"),
            "The manifest could not be parsed, so elements can't be added, deleted or moved in this scene" => Text("Manifest"),
            _ => s,
        };
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var s = value as string ?? "";
        return parameter switch
        {
            "Empty" => value == null ? Visibility.Visible : Visibility.Collapsed,
            "Loaded" => value == null ? Visibility.Collapsed : Visibility.Visible,
            "Camera" => value is true ? "SceneToolSelected" : "",
            "Icon" => Kinds.TryGetValue(s, out var item) ? item.Icon : MaterialIconKind.FileOutline,
            "Kind" => Kind(s),
            "Root" => s == "Root" ? Text("Root") : s,
            "Duration" => string.Format(culture, Text("Duration"), value),
            "Type" => string.Format(Text("Type"), Kind(s)),
            "Asset" => s switch { "Event 1 (start)" => Text("StartEvent"), "Effect name" => Text("Effect"),
                "Asset" => Text("Asset"), _ => s },
            "Reason" when s.StartsWith("Part of a referenced scene", StringComparison.Ordinal) => Text("External"),
            "Reason" when s.StartsWith("Legacy record layout", StringComparison.Ordinal) => Text("Legacy"),
            "Mode" when s is "duration" or "pulse" or "infinite" or "free" or "map_zero_y_to_terrain" or
                "map_zero_y_to_terrain_and_align" or "align_to_terrain" => Text(s),
            "Channel" => Channel(s),
            "Status" => Status(s),
            _ => s,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
