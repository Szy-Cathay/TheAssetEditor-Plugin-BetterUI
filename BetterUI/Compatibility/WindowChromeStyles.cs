using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Serilog;
using Shared.CoreLog;
using Shared.Ui.Common;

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
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(OnMenuOpened));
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

    private static void OnMenuOpened(object sender, RoutedEventArgs args)
    {
        if (_active?.TryGetTarget(out var owner) == true && sender is ContextMenu menu)
            owner.StyleTextMenu(menu);
    }

    private void StyleTextMenu(ContextMenu menu)
    {
        // WPF creates private subclasses for the built-in text editing popup. They skip
        // both implicit styles. Keep its command targets, spell-check entries and gestures.
        if (menu.PlacementTarget is not System.Windows.Controls.Primitives.TextBoxBase ||
            menu.GetType() == typeof(ContextMenu) || menu.GetType().Assembly != typeof(ContextMenu).Assembly)
            return;
        var layout = new LayoutEdits();
        layout.Set(menu, Control.TemplateProperty, styles.Template("ContextMenuChrome"));
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            layout.Set(item, Control.TemplateProperty, styles.CompactMenuItemTemplate);
            layout.Set(item, Control.FontWeightProperty, FontWeights.Normal);
            if (item.Command is RoutedUICommand { OwnerType: var type, Name: var name } &&
                type == typeof(ApplicationCommands) && name is "Cut" or "Copy" or "Paste" or "Undo" or "Redo" or "Delete" or "SelectAll")
                layout.Set(item, HeaderedItemsControl.HeaderProperty, LocExtension.GetText("Appearance.Context." + name));
        }
        menu.Closed += Closed;
        void Closed(object sender, RoutedEventArgs args)
        {
            menu.Closed -= Closed;
            layout.Restore();
        }
    }

    private void Track(Window window)
    {
        if (_windows.ContainsKey(window))
            return;
        var layout = new LayoutEdits();
        try
        {
            TrackFocus(window, layout);
            window.ApplyTemplate();
            var main = window.GetType().FullName == "AssetEditor.Views.MainWindow";
            if (!main)
                styles.DocumentEditors.WatchWindow(window, layout);
            var title = (main ? window.FindName("titlebar") : window.Template?.FindName("titlebar", window)) as Grid;
            if (title != null)
            {
                layout.Set(title, FrameworkElement.MinHeightProperty, 32d);
                layout.Set(title, FrameworkElement.HeightProperty, 32d);
                if (main)
                    layout.OverrideResourceValue(title, Panel.BackgroundProperty, Brushes.Transparent);
                else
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
