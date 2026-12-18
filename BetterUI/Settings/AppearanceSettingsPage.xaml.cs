using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Editors.Appearance.Theme;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Services;
using Shared.Ui.Common;

namespace Editors.Appearance.Settings;

public partial class AppearanceSettingsPage : UserControl
{
    private AppearanceViewModel? _model;
    private Window? _owner;

    public AppearanceSettingsPage()
    {
        InitializeComponent();
        DataContextChanged += OnSettingsChanged;
        Loaded += OnLoaded;
    }

    private void OnSettingsChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is not AppearanceSettings edited || Application.Current is not IAssetEditorMain app)
            return;

        var services = app.ServiceProvider;
        _model = new AppearanceViewModel(services.GetRequiredService<AppearanceTheme>(),
            services.GetRequiredService<AppearanceSettings>(), edited, services.GetRequiredService<LocalizationManager>());
        // Keep the host-provided settings copy as the page DataContext.
        PanelRoot.DataContext = _model;
        _model.PanelPaletteChanged += UpdatePalette;
        UpdatePalette(this, EventArgs.Empty);
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        // A tab switch or a change to the host template can unload and reload this page.
        if (_owner == null && Window.GetWindow(this) is { } window)
        {
            _owner = window;
            window.Closed += OnWindowClosed;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs args)
    {
        _owner!.Closed -= OnWindowClosed;
        _owner = null;
        if (_model is not { } model)
            return;
        model.PanelPaletteChanged -= UpdatePalette;
        // The host's Click handler closes Settings before WPF invokes the Save command.
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(model.Finish));
    }

    private void RestoreClick(object sender, RoutedEventArgs args) => _model?.RestoreNative();

    private void UpdatePalette(object? sender, EventArgs args)
    {
        var palette = _model!.PanelPalette;
        Resources["PanelSurface"] = new SolidColorBrush(palette.Panel);
        Resources["PanelFrame"] = new SolidColorBrush(palette.Border);
        Resources["PanelText"] = new SolidColorBrush(palette.Text);
        Resources["PanelMuted"] = new SolidColorBrush(palette.Muted);
        Resources["PanelFocus"] = new SolidColorBrush(palette.Focus);
        Resources["PanelControl"] = new SolidColorBrush(palette.Control);
        Resources["PanelHover"] = new SolidColorBrush(palette.Hover);
        Resources["PanelSelected"] = new SolidColorBrush(palette.Selected);
    }
}
