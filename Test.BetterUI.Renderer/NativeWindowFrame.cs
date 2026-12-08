using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace Test.Appearance.Renderer;

internal static class NativeWindowFrame
{
    public static BitmapSource Composite(Window window, BitmapSource wpf)
    {
        if (window.WindowStyle == WindowStyle.None || window.AllowsTransparency || WindowChrome.GetWindowChrome(window) != null)
            return wpf;

        var handle = new WindowInteropHelper(window).Handle;
        var origin = new NativePoint();
        if (!GetWindowRect(handle, out var outer) || !GetClientRect(handle, out var inner) || !ClientToScreen(handle, ref origin))
            throw new InvalidOperationException("Could not measure the native window frame.");

        var x = origin.X - outer.Left;
        var y = origin.Y - outer.Top;
        var fullWidth = outer.Right - outer.Left;
        var fullHeight = outer.Bottom - outer.Top;
        var clientWidth = inner.Right - inner.Left;
        var clientHeight = inner.Bottom - inner.Top;
        if (fullWidth == clientWidth && fullHeight == clientHeight)
            return wpf;
        if (fullWidth <= 0 || fullHeight <= 0 || fullWidth > 3840 || fullHeight > 3000 ||
            clientWidth <= 0 || clientHeight <= 0 || x < 0 || y < 0)
            throw new InvalidOperationException("The native frame returned invalid dimensions.");

        var frame = ReadFrame(handle, fullWidth, fullHeight);
        var dpi = VisualTreeHelper.GetDpi(window);
        // The WPF bitmap starts at the client origin. Keep the native title bar and resize frame.
        var client = new RenderTargetBitmap(clientWidth, clientHeight, dpi.PixelsPerInchX, dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        client.Render(window);
        var visual = new DrawingVisual();
        using (var draw = visual.RenderOpen())
        {
            draw.DrawImage(frame, new Rect(0, 0, fullWidth, fullHeight));
            draw.DrawImage(client, new Rect(x, y, clientWidth, clientHeight));
        }
        var composed = new RenderTargetBitmap(fullWidth, fullHeight, 96, 96, PixelFormats.Pbgra32);
        composed.Render(visual);
        return composed;
    }

    private static BitmapSource ReadFrame(nint window, int width, int height)
    {
        var header = new BitmapHeader
        {
            Size = (uint)Marshal.SizeOf<BitmapHeader>(),
            Width = width,
            Height = -height,
            Planes = 1,
            BitsPerPixel = 32,
        };
        var device = CreateCompatibleDC(IntPtr.Zero);
        if (device == IntPtr.Zero)
            throw new InvalidOperationException("Could not create a device context for window capture.");

        var bitmap = IntPtr.Zero;
        var previous = IntPtr.Zero;
        try
        {
            bitmap = CreateDIBSection(device, ref header, 0, out var pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || pixels == IntPtr.Zero)
                throw new InvalidOperationException("Could not create the native window bitmap.");
            previous = SelectObject(device, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1) || !PrintWindow(window, device, 0))
                throw new InvalidOperationException("Windows did not paint the native window frame.");

            var stride = checked(width * 4);
            var data = new byte[checked(stride * height)];
            Marshal.Copy(pixels, data, 0, data.Length);
            return BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, data, stride);
        }
        finally
        {
            if (previous != IntPtr.Zero && previous != new IntPtr(-1))
                SelectObject(device, previous);
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
            DeleteDC(device);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitsPerPixel;
        public uint Compression, ImageSize;
        public int HorizontalResolution, VerticalResolution;
        public uint ColoursUsed, ImportantColours;
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref NativePoint point);
    [DllImport("user32.dll")] private static extern bool PrintWindow(nint window, nint device, uint flags);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint device);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint device, ref BitmapHeader header, uint usage,
        out nint pixels, nint section, uint offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint device, nint item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint device);
}
