using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Editors.Appearance.Settings;

public partial class AppearanceWindow : Window
{
    private readonly AppearanceViewModel _viewModel;
    private ResourceDictionary? _paletteResources;
    private bool _committed;

    internal AppearanceWindow(AppearanceViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        UpdatePalette(this, EventArgs.Empty);
        _viewModel.PanelPaletteChanged += UpdatePalette;
        DataContext = viewModel;
        MaxHeight = SystemParameters.WorkArea.Height;
        Height = Math.Min(Height, MaxHeight);
    }

    private void ApplyClick(object sender, RoutedEventArgs args)
    {
        if (!_viewModel.Save())
            return;
        _committed = true;
        Close();
    }

    private void RestoreClick(object sender, RoutedEventArgs args)
    {
        if (!_viewModel.RestoreNative())
            return;
        _committed = true;
        Close();
    }

    private void CloseClick(object sender, RoutedEventArgs args) => Close();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape || e.Handled || PresetPicker.IsDropDownOpen || SampleCombo.IsDropDownOpen)
            return;
        e.Handled = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PanelPaletteChanged -= UpdatePalette;
        if (!_committed)
            _viewModel.Cancel();
        base.OnClosed(e);
    }

    private void UpdatePalette(object? sender, EventArgs args)
    {
        var palette = _viewModel.PanelPalette;
        var colors = new ResourceDictionary
        {
            ["PanelCanvas"] = new SolidColorBrush(palette.Canvas),
            ["PanelSurface"] = new SolidColorBrush(palette.Panel),
            ["PanelFrame"] = new SolidColorBrush(palette.Border),
            ["PanelText"] = new SolidColorBrush(palette.Text),
            ["PanelMuted"] = new SolidColorBrush(palette.Muted),
            ["PanelFocus"] = new SolidColorBrush(palette.Focus),
            ["PanelControl"] = new SolidColorBrush(palette.Control),
            ["PanelHover"] = new SolidColorBrush(palette.Hover),
            ["PanelSelected"] = new SolidColorBrush(palette.Selected),
            ["PanelPrimaryText"] = new SolidColorBrush(palette.IsDark ? palette.Canvas : Colors.White),
        };
        if (_paletteResources == null)
            Resources.MergedDictionaries.Add(colors);
        else
            Resources.MergedDictionaries[Resources.MergedDictionaries.IndexOf(_paletteResources)] = colors;
        _paletteResources = colors;
    }
}
