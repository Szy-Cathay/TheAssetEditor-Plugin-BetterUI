using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Compatibility;

namespace Editors.Appearance.Theme;

internal sealed class ThemeOverlay
{
    private readonly ThemeBrushState _state;
    private ThemeFrame? _frame;

    public ResourceDictionary Dictionary { get; } = new();
    public ResourceDictionary HostControls { get; }
    public ThemeStyles Styles { get; }

    public ThemeOverlay(HostTheme host)
    {
        HostControls = host.Controls;
        _state = new ThemeBrushState(host.NativeBrushes);
        foreach (var key in host.NativeBrushes.Keys)
        {
            // A view may capture this brush with StaticResource and outlive the dictionary.
            var brush = new SolidColorBrush();
            BindingOperations.SetBinding(brush, SolidColorBrush.ColorProperty,
                new Binding($"[{key}]") { Source = _state, Mode = BindingMode.OneWay });
            Dictionary.Add(key, brush);
        }
        Dictionary.MergedDictionaries.Add(new ResourceDictionary());
        Styles = new ThemeStyles(host, _state);
        Styles.Install(Dictionary);
    }

    public void Apply(ThemeFrame frame, IReadOnlyDictionary<string, Color> nativeBrushes)
    {
        try
        {
            Dictionary.MergedDictionaries[0] = frame.Tokens;
            _state.Update(frame.BrushColors, active: true);
            Styles.KeyboardFocus.Attach();
            Styles.CodeEditors.Apply(frame.Code);
            if (_frame == null)
                Styles.PackLabels.Attach();
        }
        catch
        {
            if (_frame is { } previous)
            {
                Dictionary.MergedDictionaries[0] = previous.Tokens;
                _state.Update(previous.BrushColors, active: true);
                Styles.CodeEditors.Apply(previous.Code);
            }
            else
            {
                Restore(nativeBrushes);
            }
            throw;
        }
        _frame = frame;
    }

    public void Restore(IReadOnlyDictionary<string, Color> nativeBrushes)
    {
        Styles.KeyboardFocus.Restore();
        Styles.ViewportGrids.Restore();
        Styles.Windows.Restore();
        Styles.VisualEditors.Restore();
        Styles.DocumentEditors.Restore();
        Styles.Splitters.Restore();
        Styles.PackLabels.Restore();
        Styles.CodeEditors.Restore();
        _state.Update(nativeBrushes, active: false);
        _frame = null;
    }
}

internal sealed class ThemeBrushState(IReadOnlyDictionary<string, Color> colors) : INotifyPropertyChanged
{
    private IReadOnlyDictionary<string, Color> _colors = colors;
    public Color this[string key] => _colors[key];
    public bool IsActive { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(IReadOnlyDictionary<string, Color> values, bool active)
    {
        _colors = values;
        var changed = IsActive != active;
        IsActive = active;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        if (changed)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsActive)));
    }
}
