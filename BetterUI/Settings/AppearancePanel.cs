using System.Windows;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;
using Shared.Core.Services;
using Shared.Core.Settings;

namespace Editors.Appearance.Settings;

internal sealed class AppearancePanel(AppearanceTheme theme, ApplicationSettingsService settings, LocalizationManager strings)
{
    private readonly ILogger _logger = Logging.Create<AppearancePanel>();
    private AppearanceWindow? _window;

    public void Show()
    {
        try
        {
            if (_window != null)
            {
                if (_window.WindowState == WindowState.Minimized)
                    _window.WindowState = WindowState.Normal;
                _window.Activate();
                return;
            }

            var window = new AppearanceWindow(new AppearanceViewModel(theme, settings, strings))
            {
                Owner = Application.Current.MainWindow,
            };
            window.Closed += (_, _) => _window = null;
            _window = window;
            window.Show();
        }
        catch (Exception error)
        {
            _window = null;
            _logger.Here().Error(error, "Could not open the appearance panel");
            MessageBox.Show(strings.Get("Appearance.Status.PanelFailed"), AppearancePlugin.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
