using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Editors.Appearance.Theme;

internal sealed class KeyboardFocusAppearance : INotifyPropertyChanged
{
    private InputManager? _input;
    private DispatcherOperation? _reset;
    private bool _navigating;
    public bool ShowRing { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Attach()
    {
        if (_input != null)
            return;
        _input = InputManager.Current;
        _input.PreProcessInput += Input;
    }

    public void Restore()
    {
        if (_input != null)
            _input.PreProcessInput -= Input;
        _input = null;
        _reset?.Abort();
        _reset = null;
        _navigating = false;
        Show(false);
    }

    private void Input(object sender, PreProcessInputEventArgs args)
    {
        var input = args.StagingItem.Input;
        if (input.RoutedEvent == Mouse.PreviewMouseDownEvent ||
            input.RoutedEvent == Stylus.PreviewStylusDownEvent ||
            input.RoutedEvent == UIElement.PreviewTouchDownEvent)
        {
            _navigating = false;
            // WPF keeps its existing adorner when a click leaves focus on the same element.
            Show(false);
        }
        else if (input is KeyEventArgs key && key.RoutedEvent == Keyboard.PreviewKeyDownEvent)
        {
            _navigating = key.Key is Key.Tab or Key.Left or Key.Up or Key.Right or Key.Down or Key.System;
            _reset?.Abort();
            if (_navigating)
                _reset = _input!.Dispatcher.InvokeAsync(() => _navigating = false, DispatcherPriority.Input);
        }
        else if (input.RoutedEvent == Keyboard.GotKeyboardFocusEvent)
        {
            Show(_navigating);
        }
    }

    private void Show(bool show)
    {
        if (ShowRing == show)
            return;
        ShowRing = show;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowRing)));
    }
}
