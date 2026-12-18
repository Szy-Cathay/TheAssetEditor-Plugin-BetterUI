using System.Text.Json;
using System.Text.Json.Serialization;

namespace Editors.Appearance.Settings;

[JsonConverter(typeof(JsonStringEnumConverter<AppearancePreset>))]
public enum AppearancePreset { SlateDark, PaperLight, FollowAe }

[JsonConverter(typeof(JsonStringEnumConverter<AppearanceAccent>))]
public enum AppearanceAccent { Blue, Teal, Amber, Violet, Coral }

[JsonConverter(typeof(JsonStringEnumConverter<AppearanceDensity>))]
public enum AppearanceDensity { Compact, Standard, Comfortable }

public sealed record AppearanceSettings
{
    public const int CurrentSchemaVersion = 1;
    public const int MinimumScale = 90;
    public const int MaximumScale = 125;
    public const int ScaleStep = 5;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public bool Enabled { get; set; } = true;
    public AppearancePreset Preset { get; set; } = AppearancePreset.SlateDark;
    public AppearanceAccent Accent { get; set; } = AppearanceAccent.Blue;
    public AppearanceDensity Density { get; set; } = AppearanceDensity.Standard;
    public int FontScale { get; set; } = 100;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? OtherFields { get; set; }

    internal AppearanceSettings Normalized() => this with
    {
        Enabled = Enabled && SchemaVersion <= CurrentSchemaVersion,
        Preset = Enum.IsDefined(Preset) ? Preset : AppearancePreset.SlateDark,
        Accent = Enum.IsDefined(Accent) ? Accent : AppearanceAccent.Blue,
        Density = Enum.IsDefined(Density) ? Density : AppearanceDensity.Standard,
        FontScale = (int)Math.Round(Math.Clamp(FontScale, MinimumScale, MaximumScale) / (double)ScaleStep) * ScaleStep,
    };

    internal void CopyFrom(AppearanceSettings settings)
    {
        SchemaVersion = settings.SchemaVersion;
        Enabled = settings.Enabled;
        Preset = settings.Preset;
        Accent = settings.Accent;
        Density = settings.Density;
        FontScale = settings.FontScale;
    }
}
