using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Test.Appearance.Renderer;

internal static class OffscreenInput
{
    private static readonly Assembly InputAssembly = typeof(InputManager).Assembly;
    private static readonly Type MouseReport = InputAssembly.GetType("System.Windows.Input.RawMouseInputReport", true)!;
    private static readonly Type KeyboardReport = InputAssembly.GetType("System.Windows.Input.RawKeyboardInputReport", true)!;
    private static readonly Type KeyboardActions = InputAssembly.GetType("System.Windows.Input.RawKeyboardActions", true)!;
    private static readonly Type EventArgsType = InputAssembly.GetType("System.Windows.Input.InputReportEventArgs", true)!;
    private static readonly Type MouseActions = InputAssembly.GetType("System.Windows.Input.RawMouseActions", true)!;
    private static readonly object Foreground = Enum.Parse(InputAssembly.GetType("System.Windows.Input.InputMode", true)!, "Foreground");
    private static readonly RoutedEvent PreviewInputReport = (RoutedEvent)typeof(InputManager)
        .GetField("PreviewInputReportEvent", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;

    public static void Click(FrameworkElement element, double? x = null) => ClickButton(element, x, 1);

    public static void RightClick(FrameworkElement element) => ClickButton(element, null, 2);

    private static void ClickButton(FrameworkElement element, double? x, int button)
    {
        var source = Source(element);
        var client = ClientPoint(element, source, x);
        // WPF's HWND provider rejects mouse messages when the physical mouse is elsewhere.
        // Stage raw input on this test dispatcher without moving the system pointer.
        ReportMouse(source, client, "Activate, AbsoluteMove");
        var state = new byte[256];
        if (!GetKeyboardState(state))
            throw new InvalidOperationException("Cannot read the test thread's keyboard state.");
        var original = state[button];
        try
        {
            state[button] = (byte)(original | 0x80);
            SetKeyboardState(state);
            ReportMouse(source, client, $"Button{button}Press");
            state[button] = (byte)(original & 0x7F);
            SetKeyboardState(state);
            ReportMouse(source, client, $"Button{button}Release");
        }
        finally
        {
            state[button] = original;
            SetKeyboardState(state);
        }

    }

    public static void MoveTo(FrameworkElement element) =>
        MoveTo(element, new Point(element.ActualWidth / 2, element.ActualHeight / 2));

    public static void MoveTo(FrameworkElement element, Point local)
    {
        var source = Source(element);
        var point = element.TranslatePoint(local, (UIElement)source.RootVisual);
        ReportMouse(source, source.CompositionTarget!.TransformToDevice.Transform(point), "Activate, AbsoluteMove");
        if (!element.IsMouseOver && ((UIElement)source.RootVisual).InputHitTest(point) is UIElement hit &&
            (ReferenceEquals(hit, element) || hit.IsDescendantOf(element)))
            typeof(MouseDevice).GetMethod("ChangeMouseOver", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(Mouse.PrimaryDevice, [hit, Environment.TickCount]);
    }

    public static void Hover(ComboBoxItem item, System.Windows.Controls.Primitives.Popup popup, Window owner)
    {
        _ = Source(owner);
        if (!popup.IsOpen || popup.Child is not FrameworkElement root || !item.IsDescendantOf(root) ||
            PresentationSource.FromVisual(item) is not HwndSource source)
            throw new InvalidOperationException("The hover target is not inside the open test popup.");
        ReportMouse(source, ClientPoint(item, source), "Activate, AbsoluteMove");
        if (item.IsMouseOver)
            return;
        // Offscreen popups are outside Win32's global hit test. Feed the real WPF hit
        // target to the mouse device so its normal IsMouseOver propagation stays in use.
        var point = item.TranslatePoint(new Point(item.ActualWidth / 2, item.ActualHeight / 2), root);
        if (root.InputHitTest(point) is not UIElement hit || (hit != item && !hit.IsDescendantOf(item)))
            throw new InvalidOperationException("The hover point did not hit the expected dropdown item.");
        typeof(MouseDevice).GetMethod("ChangeMouseOver", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(Mouse.PrimaryDevice, [hit, Environment.TickCount]);
    }

    private static Point ClientPoint(FrameworkElement element, HwndSource source, double? x = null)
    {
        var point = element.TranslatePoint(new Point(x ?? element.ActualWidth / 2,
            element.ActualHeight / 2), (UIElement)source.RootVisual);
        return source.CompositionTarget!.TransformToDevice.Transform(point);
    }

    private static void ReportMouse(HwndSource source, Point client, string action)
    {
        var raw = Activator.CreateInstance(MouseReport, Foreground, Environment.TickCount, source,
            Enum.Parse(MouseActions, action), (int)client.X, (int)client.Y, 0, IntPtr.Zero)!;
        var args = (InputEventArgs)Activator.CreateInstance(EventArgsType, Mouse.PrimaryDevice, raw)!;
        args.RoutedEvent = PreviewInputReport;
        InputManager.Current.ProcessInput(args);
    }

    public static void KeyPress(FrameworkElement target, Key key)
    {
        var source = Source(target);
        var virtualKey = KeyInterop.VirtualKeyFromKey(key);
        Report("Activate");
        Report("KeyDown");
        Report("KeyUp");

        void Report(string action)
        {
            var raw = Activator.CreateInstance(KeyboardReport, source, Foreground, Environment.TickCount,
                Enum.Parse(KeyboardActions, action), 0, false, false, virtualKey, IntPtr.Zero)!;
            var args = (InputEventArgs)Activator.CreateInstance(EventArgsType, Keyboard.PrimaryDevice, raw)!;
            args.RoutedEvent = PreviewInputReport;
            InputManager.Current.ProcessInput(args);
        }
    }

    public static bool HasFocusRing(FrameworkElement element) =>
        AdornerLayer.GetAdornerLayer(element)?.GetAdorners(element)?.Any(adorner =>
            HasFocusBorder(adorner)) == true;

    private static bool HasFocusBorder(DependencyObject element)
    {
        if (element is Border { Name: "AppearanceKeyboardFocusRing", BorderThickness.Left: > 0, IsVisible: true })
            return true;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            if (HasFocusBorder(VisualTreeHelper.GetChild(element, i)))
                return true;
        return false;
    }

    private static HwndSource Source(FrameworkElement element)
    {
        var source = (HwndSource?)PresentationSource.FromVisual(element) ??
            throw new InvalidOperationException("The input target has no WPF presentation source.");
        if (Window.GetWindow(element) is not { Left: < -10000, Top: < -10000, ShowActivated: false })
            throw new InvalidOperationException("Input is restricted to the offscreen test window.");
        return source;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState([Out] byte[] state);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] state);

}
