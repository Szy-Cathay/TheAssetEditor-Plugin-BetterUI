using System.Text.Json;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;
using Shared.Core.Services;
using Shared.Core.Settings;

namespace Editors.Appearance.Settings;

internal sealed class AppearanceViewModel : ObservableObject
{
    private readonly AppearanceTheme _theme;
    private readonly ApplicationSettingsService _store;
    private readonly LocalizationManager _strings;
    private readonly ILogger _logger = Logging.Create<AppearanceViewModel>();
    private AppearanceSettings _opening;
    private AppearanceSettings _draft;
    private string _status = "";
    private string? _detail;
    private bool _darkPanel = true;
    private AppearanceAccent _panelAccent = AppearanceAccent.Blue;

    public AppearanceViewModel(AppearanceTheme theme, ApplicationSettingsService store, LocalizationManager strings)
    {
        _theme = theme;
        _store = store;
        _strings = strings;
        _opening = theme.Current with { };
        _draft = store.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id).Normalized();

        Presets = Enum.GetValues<AppearancePreset>().Select(value => new Choice<AppearancePreset>(value, Text($"Preset.{value}"))).ToArray();
        Densities = Enum.GetValues<AppearanceDensity>().Select(value => new Choice<AppearanceDensity>(value, Text($"Density.{value}"))).ToArray();
        Accents = Enum.GetValues<AppearanceAccent>().Select(value =>
        {
            var brush = new SolidColorBrush(AppearancePalette.AccentColor(value, dark: true));
            brush.Freeze();
            return new AccentChoice(value, Text($"Accent.{value}"), brush);
        }).ToArray();

        ShowResult(theme.LastResult);
    }

    public IReadOnlyList<Choice<AppearancePreset>> Presets { get; }
    public IReadOnlyList<Choice<AppearanceDensity>> Densities { get; }
    public IReadOnlyList<AccentChoice> Accents { get; }
    public string[] SampleChoices => [Text("Preview.FilterOne"), Text("Preview.FilterTwo")];
    public string Status => _status;
    public string? Detail => _detail;
    public string ScaleLabel => $"{FontScale}%";
    internal AppearancePalette PanelPalette => new(_darkPanel, _panelAccent);
    internal event EventHandler? PanelPaletteChanged;
    public string Compatibility => string.Format(Text("Compatibility"),
        _theme.HostVersion?.ToString(3) ?? Text("UnknownHost"), HostTheme.SupportedVersion, HostTheme.Baseline[..8]);

    public bool Enabled
    {
        get => _draft.Enabled;
        set => Change(_draft with { Enabled = value }, nameof(Enabled));
    }

    public AppearancePreset Preset
    {
        get => _draft.Preset;
        set => Change(_draft with { Preset = value }, nameof(Preset));
    }

    public AppearanceAccent Accent
    {
        get => _draft.Accent;
        set => Change(_draft with { Accent = value }, nameof(Accent));
    }

    public AppearanceDensity Density
    {
        get => _draft.Density;
        set => Change(_draft with { Density = value }, nameof(Density));
    }

    public int FontScale
    {
        get => _draft.FontScale;
        set => Change(_draft with { FontScale = value }, nameof(FontScale));
    }

    public string Text(string key) => _strings.Get($"Appearance.{key}");

    private void Change(AppearanceSettings next, string property)
    {
        next = next.Normalized();
        if (_draft == next)
            return;
        _draft = next;
        OnPropertyChanged(property);
        if (property == nameof(FontScale))
            OnPropertyChanged(nameof(ScaleLabel));
        ShowResult(_theme.Apply(next));
    }

    public bool Save() => Commit(_draft);
    public bool RestoreNative()
    {
        var native = _draft with { Enabled = false };
        var result = _theme.Apply(native);
        ShowResult(result);
        if (!result.Success)
            return false;

        _draft = native;
        _opening = _theme.Current with { };
        OnPropertyChanged(nameof(Enabled));
        return Commit(native);
    }
    public void Cancel() => ShowResult(_theme.Apply(_opening));

    private bool Commit(AppearanceSettings next)
    {
        AppearanceSettings? settings = null;
        AppearanceSettings? before = null;
        try
        {
            if (!_store.AllowSettingsUpdate)
            {
                SetStatus(Text("Status.SaveUnavailable"), null);
                return false;
            }
            settings = _store.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id);
            before = settings with { };
            if (settings.SchemaVersion > AppearanceSettings.CurrentSchemaVersion ||
                _store.CurrentSettings.Plugins.TryGetValue(AppearancePlugin.Id, out var section) &&
                section.Deserialize<AppearanceSettings>() is { SchemaVersion: > AppearanceSettings.CurrentSchemaVersion })
            {
                SetStatus(Text("Status.NewerSettings"), null);
                return false;
            }
            var applied = _theme.Apply(next);
            ShowResult(applied);
            if (!applied.Success)
                return false;

            settings.CopyFrom(next);
            settings.SchemaVersion = AppearanceSettings.CurrentSchemaVersion;
            _store.Save();
            return true;
        }
        catch (Exception error)
        {
            if (settings != null && before != null)
                settings.CopyFrom(before);
            _theme.Apply(_opening);
            _logger.Here().Error(error, "Could not save appearance settings");
            SetStatus(Text("Status.SaveFailed"), error.Message);
            return false;
        }
    }

    private void ShowResult(AppearanceResult result)
    {
        var dark = _theme.Current.Enabled ? result.IsDark : ThemesController.CurrentTheme == ThemeType.DarkTheme;
        if (dark != _darkPanel || _panelAccent != _theme.Current.Accent)
        {
            _darkPanel = dark;
            _panelAccent = _theme.Current.Accent;
            PanelPaletteChanged?.Invoke(this, EventArgs.Empty);
        }
        SetStatus(Text(result.State switch
        {
            AppearanceState.Native => "Status.Native",
            AppearanceState.Failed => "Status.ApplyFailed",
            _ => result.IsDark ? "Status.Dark" : "Status.Light",
        }), result.Detail);
    }

    private void SetStatus(string status, string? detail)
    {
        _status = status;
        _detail = detail;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Detail));
    }

    public sealed record Choice<T>(T Value, string Label);
    public sealed record AccentChoice(AppearanceAccent Value, string Label, Brush Swatch);
}
