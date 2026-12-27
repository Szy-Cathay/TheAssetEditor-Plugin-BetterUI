using System.Collections.Specialized;
using System.Windows;
using System.Windows.Threading;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;
using Serilog;
using Shared.CoreLog;
using Shared.Core.Settings;

namespace Editors.Appearance.Theme;

internal enum AppearanceState { Native, Applied, Failed }

internal sealed record AppearanceResult(AppearanceState State, bool IsDark, string? Detail = null)
{
    public bool Success => State != AppearanceState.Failed;
}

internal sealed class AppearanceTheme : IDisposable
{
    private readonly ILogger _logger = Logging.Create<AppearanceTheme>();
    private readonly Func<Version?> _version;
    private Application? _application;
    private INotifyCollectionChanged? _notifications;
    private DispatcherOperation? _refresh;
    private HostTheme? _host;
    private ThemeOverlay? _overlay;
    private HostWindowStyles? _windowStyles;

    public AppearanceSettings Current { get; private set; } = new() { Enabled = false };
    public AppearanceResult LastResult { get; private set; } = new(AppearanceState.Native, true);
    public Version? HostVersion => _version();

    public AppearanceTheme() : this(HostTheme.RunningVersion) { }
    internal AppearanceTheme(Func<Version?> version) => _version = version;

    public AppearanceResult Apply(AppearanceSettings requested)
    {
        var app = Application.Current;
        if (app is null || app.Dispatcher.HasShutdownStarted)
            return LastResult = new AppearanceResult(AppearanceState.Failed, IsDark(requested), "The WPF application is unavailable.");

        try
        {
            return LastResult = app.Dispatcher.CheckAccess()
                ? ApplyOnDispatcher(app, requested.Normalized())
                : app.Dispatcher.Invoke(() => ApplyOnDispatcher(app, requested.Normalized()));
        }
        catch (Exception error)
        {
            _logger.Here().Error(error, "Could not apply AssetEditor appearance");
            return LastResult = new AppearanceResult(AppearanceState.Failed, IsDark(Current), error.Message);
        }
    }

    private AppearanceResult ApplyOnDispatcher(Application app, AppearanceSettings requested)
    {
        var merged = app.Resources.MergedDictionaries;
        if (!requested.Enabled)
        {
            Restore(app);
            Current = requested;
            return new AppearanceResult(AppearanceState.Native, HostTheme.ActiveTheme == ThemeType.DarkTheme);
        }

        if (_application is null)
        {
            _application = app;
            _notifications = merged as INotifyCollectionChanged;
            if (_notifications != null)
                _notifications.CollectionChanged += OnResourcesChanged;
        }

        var host = HostTheme.Capture(app.Resources, HostTheme.ActiveTheme);
        var dark = IsDark(requested);
        var frame = new AppearancePalette(dark, requested.Accent).CreateFrame(host, requested);
        var current = _overlay;

        var currentIndex = current != null ? IndexOf(merged, current.Dictionary) : -1;
        if (current != null && currentIndex >= 0)
        {
            if (!ReferenceEquals(current.HostControls, host.Controls))
                throw new InvalidOperationException("The host control dictionary was replaced while the theme was active.");
            var relocate = currentIndex != merged.Count - 1;
            try
            {
                if (relocate)
                {
                    merged.RemoveAt(currentIndex);
                    merged.Add(current.Dictionary);
                }
                current.Apply(frame, host.NativeBrushes);
            }
            catch
            {
                if (relocate)
                {
                    Remove(merged, current.Dictionary);
                    merged.Insert(currentIndex, current.Dictionary);
                }
                throw;
            }
        }
        else
        {
            var candidate = current != null && ReferenceEquals(current.HostControls, host.Controls)
                ? current : new ThemeOverlay(host);
            var windowStyles = new HostWindowStyles(app.MainWindow, candidate.Styles);
            try
            {
                candidate.Apply(frame, host.NativeBrushes);
                merged.Add(candidate.Dictionary);
                candidate.Styles.DocumentEditors.Attach();
                candidate.Styles.Windows.Attach(app);
                candidate.Styles.Splitters.Attach(app);
                candidate.Styles.VisualEditors.Attach(app);
                candidate.Styles.ViewportGrids.Attach(app);
                windowStyles.Attach();
            }
            catch
            {
                windowStyles.Restore();
                candidate.Restore(host.NativeBrushes);
                Remove(merged, candidate.Dictionary);
                throw;
            }
            _overlay = candidate;
            _windowStyles = windowStyles;
        }

        _host = host;
        Current = requested;
        return new AppearanceResult(AppearanceState.Applied, dark);
    }

    private static bool IsDark(AppearanceSettings settings) => settings.Preset switch
    {
        AppearancePreset.FollowAe => HostTheme.ActiveTheme == ThemeType.DarkTheme,
        AppearancePreset.PaperLight => false,
        _ => true,
    };

    private void Restore(Application app)
    {
        if (_overlay == null || _host == null)
            return;

        var merged = app.Resources.MergedDictionaries;
        if (!HostDictionariesMatch(merged))
        {
            try
            {
                _host = HostTheme.Capture(app.Resources, HostTheme.ActiveTheme);
            }
            catch (Exception error)
            {
                _logger.Here().Warning(error, "Using the last verified native brushes while removing the appearance overlay");
            }
        }
        _windowStyles?.Restore();
        _windowStyles = null;
        _overlay.Restore(_host.NativeBrushes);
        Remove(merged, _overlay.Dictionary);
    }

    private void OnResourcesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (!Current.Enabled || _host == null || _application is not { } app || app.Dispatcher.HasShutdownStarted)
            return;
        var merged = app.Resources.MergedDictionaries;
        if (HostDictionariesMatch(merged))
            return;
        if (_refresh?.Status == DispatcherOperationStatus.Pending)
            return;

        // SetTheme replaces several dictionaries in succession. Check the completed resource list.
        _refresh = app.Dispatcher.InvokeAsync(() =>
        {
            if (Current.Enabled && !Apply(Current).Success)
                Apply(Current with { Enabled = false });
        }, DispatcherPriority.Background);
    }

    private bool HostDictionariesMatch(IList<ResourceDictionary> merged) =>
        _host != null && merged.Count >= 4 && ReferenceEquals(merged[0], _host.Palette) &&
        ReferenceEquals(merged[1], _host.ControlColors) && ReferenceEquals(merged[2], _host.Controls) &&
        ReferenceEquals(merged[3], _host.Converters);

    private static int IndexOf(IList<ResourceDictionary> merged, ResourceDictionary dictionary)
    {
        for (var index = merged.Count - 1; index >= 0; index--)
            if (ReferenceEquals(merged[index], dictionary))
                return index;
        return -1;
    }

    private static void Remove(IList<ResourceDictionary> merged, ResourceDictionary dictionary)
    {
        var index = IndexOf(merged, dictionary);
        if (index >= 0)
            merged.RemoveAt(index);
    }

    public void Dispose()
    {
        if (_notifications != null)
            _notifications.CollectionChanged -= OnResourcesChanged;
        _refresh?.Abort();
        if (_application is { } app && app.Dispatcher.CheckAccess())
            Restore(app);
        _notifications = null;
        _application = null;
    }
}
