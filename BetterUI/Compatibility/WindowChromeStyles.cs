using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

internal sealed class WindowChromeStyles(ThemeStyles styles)
{
    private static WeakReference<WindowChromeStyles>? _active;
    private readonly ILogger _logger = Logging.Create<WindowChromeStyles>();
    private readonly Dictionary<Window, LayoutEdits> _windows = [];

    static WindowChromeStyles()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.UnloadedEvent, new RoutedEventHandler(OnUnloaded));
    }

    public void Attach(Application app)
    {
        _active = new(this);
        foreach (Window window in app.Windows)
            if (window.IsLoaded)
                Track(window);
    }

    public void Restore()
    {
        if (_active?.TryGetTarget(out var owner) == true && ReferenceEquals(owner, this))
            _active = null;
        foreach (var layout in _windows.Values)
            layout.Restore();
        _windows.Clear();
    }

    private static void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is Window window && _active?.TryGetTarget(out var owner) == true)
            owner.Track(window);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (sender is Window window && _active?.TryGetTarget(out var owner) == true &&
            owner._windows.Remove(window, out var layout))
            layout.Restore();
    }

    private void Track(Window window)
    {
        if (_windows.ContainsKey(window))
            return;
        var layout = new LayoutEdits();
        try
        {
            TrackFocus(window, layout);
            if (window.GetType().FullName == "Editors.Appearance.Settings.AppearanceWindow")
            {
                _windows.Add(window, layout);
                return;
            }
            if (window.GetType().FullName == StandaloneDialogStyles.Mapping &&
                window.TryFindResource("CustomWindowStyle") is Style dialogStyle)
                layout.OverrideResourceValue(window, FrameworkElement.StyleProperty, dialogStyle);
            window.ApplyTemplate();
            var main = window.GetType().FullName == "AssetEditor.Views.MainWindow";
            if (!main)
                styles.DocumentEditors.WatchWindow(window, layout);
            var title = (main ? window.FindName("titlebar") : window.Template?.FindName("titlebar", window)) as Grid;
            if (title != null)
            {
                layout.Set(title, FrameworkElement.MinHeightProperty, 32d);
                layout.Set(title, FrameworkElement.HeightProperty, 32d);
                layout.Resource(title, Panel.BackgroundProperty, "TitleBar.Static.Background");
                var buttons = title.Children.OfType<Button>().ToArray();
                for (var index = 0; index < buttons.Length; index++)
                {
                    var button = buttons[index];
                    if (button.Style is { } original)
                    {
                        var captionStyle = new Style(typeof(Button), original);
                        captionStyle.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Appearance.Text")));
                        layout.Set(button, FrameworkElement.StyleProperty, captionStyle);
                    }
                    layout.Set(button, Control.TemplateProperty, styles.WorkspaceTemplate(index == buttons.Length - 1 ? "CaptionClose" : "CaptionButton"));
                    layout.Set(button, Control.BackgroundProperty, Brushes.Transparent);
                    layout.Set(button, Control.BorderThicknessProperty, new Thickness(0));
                    if (button.Content is "?")
                        layout.Set(button, Control.FontWeightProperty, FontWeights.Normal);
                }
            }

            if (!main && !new StandaloneDialogStyles(styles, layout).Apply(window) && window.Content is FrameworkElement content)
            {
                var margin = content.Margin;
                layout.Set(content, FrameworkElement.MarginProperty, new Thickness(
                    Math.Max(8, margin.Left), Math.Max(8, margin.Top), Math.Max(8, margin.Right), Math.Max(8, margin.Bottom)));
            }
            if (window.GetType().FullName == "Editors.Audio.AudioEditor.Presentation.NewAudioProject.NewAudioProjectWindow")
                layout.Set(window, Window.SizeToContentProperty, SizeToContent.Height);
            _windows.Add(window, layout);
        }
        catch (Exception error)
        {
            layout.Restore();
            _logger.Here().Error(error, "Could not update the chrome of {Window}", window.GetType().FullName);
        }
    }

    private void TrackFocus(Window window, LayoutEdits layout)
    {
        var current = new LayoutEdits();
        KeyboardFocusChangedEventHandler preview = (_, args) =>
        {
            current.Restore();
            if (args.NewFocus is Control control && !ReferenceEquals(control.FocusVisualStyle, styles.KeyboardFocusVisual))
                current.Set(control, FrameworkElement.FocusVisualStyleProperty, styles.KeyboardFocusVisual);
        };
        window.AddHandler(Keyboard.PreviewGotKeyboardFocusEvent, preview, handledEventsToo: true);
        layout.OnRestore(() =>
        {
            window.RemoveHandler(Keyboard.PreviewGotKeyboardFocusEvent, preview);
            current.Restore();
        });
    }
}
