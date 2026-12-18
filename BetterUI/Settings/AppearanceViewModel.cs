using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Theme;
using Shared.Core.Services;
using Shared.Core.Settings;

namespace Editors.Appearance.Settings;

internal sealed class AppearanceViewModel : ObservableObject
{
    private readonly AppearanceTheme _theme;
    private readonly AppearanceSettings _live;
    private readonly AppearanceSettings _edited;
    private readonly AppearanceSettings _opening;
    private readonly AppearanceSettings _before;
    private bool _previewed;
    private readonly LocalizationManager _strings;
    private AppearanceSettings _draft;
    private string _status = "";
    private string? _detail;
    private bool _darkPanel = true;
    private AppearanceAccent _panelAccent = AppearanceAccent.Blue;

    public AppearanceViewModel(AppearanceTheme theme, AppearanceSettings live, AppearanceSettings edited, LocalizationManager strings)
    {
        _theme = theme;
        _live = live;
        _before = live with { };
        _edited = edited;
        _strings = strings;
        _opening = theme.Current with { };
        _draft = edited.Normalized();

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
    public bool CanEdit => _edited.SchemaVersion <= AppearanceSettings.CurrentSchemaVersion;
    public string Status => _status;
    public string? Detail => _detail;
    public string ScaleLabel => $"{FontScale}%";
    internal AppearancePalette PanelPalette => new(_darkPanel, _panelAccent);
    internal event EventHandler? PanelPaletteChanged;
    public string Compatibility => string.Format(Text("Compatibility"),
        _theme.HostVersion?.ToString(3) ?? Text("UnknownHost"), HostTheme.BaselineVersion, HostTheme.BaselineCommit[..8]);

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
        if (!CanEdit)
            return;

        var result = _theme.Apply(next);
        if (result.Success)
        {
            _draft = next;
            _edited.CopyFrom(next);
            _previewed = true;
        }
        OnPropertyChanged(property);
        if (property == nameof(FontScale))
            OnPropertyChanged(nameof(ScaleLabel));
        ShowResult(result);
    }

    public void RestoreNative() => Enabled = false;

    // The host applies its working copy to the live object only on Save.
    public void Finish()
    {
        if (!_previewed)
            return;
        _previewed = false;
        var target = _live == _before ? _opening : _live.Normalized();
        if (_theme.Current != target)
            _theme.Apply(target);
    }

    private void ShowResult(AppearanceResult result)
    {
        var dark = _theme.Current.Enabled ? result.IsDark : HostTheme.ActiveTheme == ThemeType.DarkTheme;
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
        }), CanEdit ? result.Detail : Text("Status.NewerSettings"));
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
