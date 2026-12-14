using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Shared.Core.Settings;

namespace Editors.Appearance.Compatibility;

internal sealed class HostTheme
{
    public const string Baseline = "c4e82b8c1e552ff5e7cadd789fe5c1e48e2cbfbd";
    public static readonly Version SupportedVersion = new(0, 80, 0);
    private static readonly Lazy<BrushMap> Map = new(LoadMap);

    public ResourceDictionary Palette { get; }
    public ResourceDictionary ControlColors { get; }
    public ResourceDictionary Controls { get; }
    public ResourceDictionary Converters { get; }
    public IReadOnlyDictionary<string, Color> Colors { get; }
    public IReadOnlyDictionary<string, Color> NativeBrushes { get; }
    public bool IsDark { get; }

    private HostTheme(IList<ResourceDictionary> merged, ThemeType currentTheme)
    {
        Palette = merged[0];
        ControlColors = merged[1];
        Controls = merged[2];
        Converters = merged[3];
        IsDark = currentTheme == ThemeType.DarkTheme;
        Colors = Palette.Keys.OfType<string>()
            .Where(key => key.StartsWith("AColour.", StringComparison.Ordinal))
            .ToDictionary(key => key, key => Palette[key] is Color color
                ? color : throw new InvalidDataException($"Invalid host color {key}."));

        if (Colors.Count != 101 || Palette.Count != Colors.Count + Map.Value.PaletteBrushes.Count ||
            ControlColors.Count != Map.Value.ControlBrushes.Count)
            throw new InvalidDataException("The host's palette resource counts changed.");

        ValidateBrushes(Palette, Map.Value.PaletteBrushes.Keys);
        ValidateBrushes(ControlColors, Map.Value.ControlBrushes.Keys);
        NativeBrushes = MapBrushes(Colors);
    }

    // Settings can specify a theme for the next launch. Follow the palette actually on screen.
    public static ThemeType ActiveTheme => Application.Current?.Resources.MergedDictionaries.FirstOrDefault() is { } palette &&
        HasSource(palette, "/ColourDictionaries/LightTheme.xaml") ? ThemeType.LightTheme : ThemeType.DarkTheme;

    public static Version? RunningVersion() => AppDomain.CurrentDomain.GetAssemblies()
        .Select(assembly => assembly.GetName())
        .FirstOrDefault(name => name.Name == "AssetEditor")?.Version;

    public static HostTheme Capture(ResourceDictionary resources, Version? version, ThemeType currentTheme)
    {
        if (version is null || version.Major != SupportedVersion.Major ||
            version.Minor != SupportedVersion.Minor || version.Build != SupportedVersion.Build)
            throw new NotSupportedException($"AssetEditor {version?.ToString() ?? "unknown"} is outside the verified appearance baseline.");

        var merged = resources.MergedDictionaries;
        if (merged.Count < 4 ||
            !HasSource(merged[0], $"/ColourDictionaries/{currentTheme}.xaml") ||
            !HasSource(merged[1], "/Themes/ControlColours.xaml") ||
            !HasSource(merged[2], "/Themes/Controls.xaml") ||
            !HasSource(merged[3], "/Common/ValueConverters/CommonConverters.xaml"))
            throw new InvalidDataException("The host theme dictionaries changed or are in an unexpected order.");

        return new HostTheme(merged, currentTheme);
    }

    public static Dictionary<string, Color> MapBrushes(IReadOnlyDictionary<string, Color> colors)
    {
        var values = new Dictionary<string, Color>(StringComparer.Ordinal);
        foreach (var (key, source) in Map.Value.PaletteBrushes.Concat(Map.Value.ControlBrushes))
        {
            // The baseline has one unresolved AColour reference in its markdown code brush.
            values.Add(key, source switch
            {
                "Transparent" or "AColour.AColour.Foreground.Static" => System.Windows.Media.Colors.Transparent,
                _ => colors.TryGetValue(source, out var value)
                    ? value : throw new InvalidDataException($"Host brush {key} uses an unknown color {source}."),
            });
        }
        return values;
    }

    private static bool HasSource(ResourceDictionary dictionary, string suffix)
    {
        var source = dictionary.Source?.OriginalString.Replace('\\', '/');
        return source != null && ("/" + source.TrimStart('/')).EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateBrushes(ResourceDictionary dictionary, IEnumerable<string> keys)
    {
        foreach (var key in keys)
            if (!dictionary.Contains(key) || dictionary[key] is not SolidColorBrush)
                throw new InvalidDataException($"Host brush {key} is missing or changed type.");
    }

    private static BrushMap LoadMap()
    {
        // Values come from the brush declarations of the pinned host dictionaries.
        using var stream = typeof(HostTheme).Assembly.GetManifestResourceStream("Editors.Appearance.Theme.HostBrushMap.json")
            ?? throw new InvalidDataException("The appearance brush map is missing.");
        return JsonSerializer.Deserialize<BrushMap>(stream)
            ?? throw new InvalidDataException("The appearance brush map is empty.");
    }

    private sealed record BrushMap(Dictionary<string, string> PaletteBrushes, Dictionary<string, string> ControlBrushes);
}
