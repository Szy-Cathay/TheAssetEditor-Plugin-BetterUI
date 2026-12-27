using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameWorld.Core.WpfWindow;
using Microsoft.Xna.Framework.Graphics;

namespace Test.Appearance.Renderer;

internal static class CaptureSurface
{
    private static readonly FieldInfo RenderTargetField = typeof(D3D11Host)
        .GetField("_cachedRenderTarget", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingFieldException(typeof(D3D11Host).FullName, "_cachedRenderTarget");

    internal static RenderTarget2D SceneTarget(D3D11Host viewport) =>
        (RenderTarget2D?)RenderTargetField.GetValue(viewport) ?? throw new InvalidOperationException("No scene target.");

    // The readout overlays the D3D image, not the workspace's theme brush.
    internal static Color SceneBehind(FrameworkElement readout)
    {
        var scene = Elements(readout.Parent).OfType<D3D11Host>().Single();
        var target = (RenderTarget2D)RenderTargetField.GetValue(scene)!;
        var position = readout.TranslatePoint(new Point(), scene);
        var sample = new Microsoft.Xna.Framework.Rectangle(
            (int)(position.X * target.Width / scene.ActualWidth), (int)(position.Y * target.Height / scene.ActualHeight),
            (int)(readout.ActualWidth * target.Width / scene.ActualWidth), (int)(readout.ActualHeight * target.Height / scene.ActualHeight));
        var pixels = new uint[sample.Width * sample.Height];
        target.GetData(0, sample, pixels, 0, pixels.Length);
        // Inspect the bright end of the background, excluding thin grid and axis lines.
        var pixel = pixels.OrderBy(x => (x >> 16 & 255) * 2126 + (x >> 8 & 255) * 7152 + (x & 255) * 722)
            .ElementAt(pixels.Length * 95 / 100);
        return Color.FromRgb((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
    }

    public static void ShowOffscreen(Window window, double? width = null, double? height = null)
    {
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -24000;
        window.Top = -24000;
        if (width is { } w)
            window.Width = w;
        if (height is { } h)
            window.Height = h;
        if (width != null || height != null)
            window.SizeToContent = SizeToContent.Manual;
        window.Show();
        Pump();
    }

    public static void ShowDialogOffscreen(Window window)
    {
        // General determines the actual dialog size before the host freezes it on ContentRendered.
        // Other pages captured directly have no General layout pass to size them.
        if (window.GetType().Name == "SettingsWindow" && DialogCases.SettingsTabs(window).Outer.SelectedIndex > 0)
        {
            window.MaxHeight = Math.Max(window.MaxHeight, 700);
            ShowOffscreen(window, 960, 700);
        }
        else
        {
            ShowOffscreen(window);
        }
    }

    public static void Pump()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(45) };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
    }

    public static IEnumerable<FrameworkElement> Elements(DependencyObject parent)
    {
        if (parent is FrameworkElement element)
            yield return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            foreach (var child in Elements(VisualTreeHelper.GetChild(parent, index)))
                yield return child;
    }

    public static (int Width, int Height, string[] Viewports) Save(Window window, FrameworkElement[] nodes, string destination,
        Window? backdrop = null, (FrameworkElement Element, Point Origin)? popup = null)
    {
        var viewports = new List<string>();
        var complete = Draw(window, nodes, viewports);
        if (popup is { } open)
        {
            var surface = new DrawingVisual();
            using (var canvas = surface.RenderOpen())
            {
                canvas.DrawImage(complete, new Rect(0, 0, complete.PixelWidth, complete.PixelHeight));
                canvas.DrawRectangle(new VisualBrush(open.Element) { AutoLayoutContent = false }, null,
                    new Rect(open.Origin, open.Element.RenderSize));
            }
            var image = new RenderTargetBitmap(complete.PixelWidth, complete.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(surface);
            complete = image;
        }
        if (backdrop != null)
        {
            var main = Draw(backdrop, Elements(backdrop).ToArray(), viewports);
            var surface = new DrawingVisual();
            using (var canvas = surface.RenderOpen())
            {
                canvas.DrawImage(main, new Rect(0, 0, main.PixelWidth, main.PixelHeight));
                canvas.DrawImage(complete, new Rect((main.PixelWidth - complete.PixelWidth) / 2,
                    (main.PixelHeight - complete.PixelHeight) / 2, complete.PixelWidth, complete.PixelHeight));
            }
            var screen = new RenderTargetBitmap(main.PixelWidth, main.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            screen.Render(surface);
            complete = screen;
        }
        WritePng(complete, destination);
        return (complete.PixelWidth, complete.PixelHeight, viewports.ToArray());
    }

    public static void SaveCloseup(Window window, FrameworkElement[] nodes, Rect area, string destination,
        FrameworkElement? popup = null, Point popupOrigin = default, int magnification = 1)
        => WritePng(TakeCloseup(window, nodes, area, popup, popupOrigin, magnification), destination);

    public static BitmapSource TakeCloseup(Window window, FrameworkElement[] nodes, Rect area,
        FrameworkElement? popup = null, Point popupOrigin = default, int magnification = 1)
    {
        var left = Math.Max(Math.Floor(area.Left), 0);
        var top = Math.Max(Math.Floor(area.Top), 0);
        var right = Math.Min(Math.Ceiling(area.Right), window.ActualWidth);
        var bottom = Math.Min(Math.Ceiling(area.Bottom), window.ActualHeight);
        var crop = new Rect(left, top, right - left, bottom - top);
        var viewports = new List<string>();
        var bitmap = Draw(window, nodes, viewports, crop, popup, popupOrigin, magnification);
        if (viewports.Any(message => !message.StartsWith("GPU", StringComparison.Ordinal)))
            throw new InvalidOperationException(string.Join(Environment.NewLine, viewports));
        return bitmap;
    }

    public static void WritePng(BitmapSource complete, string destination)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(complete));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var stream = File.Create(destination);
        encoder.Save(stream);
    }

    private static BitmapSource Draw(Window window, FrameworkElement[] nodes, List<string> viewports, Rect? crop = null,
        FrameworkElement? popup = null, Point popupOrigin = default, int magnification = 1)
    {
        window.UpdateLayout();
        var width = (int)Math.Ceiling(window.ActualWidth);
        var height = (int)Math.Ceiling(window.ActualHeight);
        if (width <= 0 || height <= 0 || width > 3840 || height > 3000)
            throw new InvalidOperationException($"Invalid offscreen window size {width}×{height}.");

        var overrides = new List<(D3D11Host View, ImageSource Original)>();
        try
        {
            foreach (var viewport in nodes.OfType<D3D11Host>().Where(viewport => viewport.IsVisible))
            {
                // RenderTargetBitmap uses software composition. Copy the pixels of the real scene
                // target into its WPF Image for this capture, then restore the live D3DImage.
                if (viewport.Source is not ImageSource source || RenderTargetField.GetValue(viewport) is not RenderTarget2D target)
                {
                    viewports.Add("Missing live scene render target");
                    continue;
                }
                try
                {
                    var pixels = new uint[target.Width * target.Height];
                    target.GetData(pixels);
                    var scene = BitmapSource.Create(target.Width, target.Height, 96, 96, PixelFormats.Bgr32, null, pixels, target.Width * 4);
                    overrides.Add((viewport, source));
                    viewport.SetCurrentValue(Image.SourceProperty, scene);
                    viewports.Add($"GPU render-target readback {target.Width}×{target.Height}");
                }
                catch (Exception exception)
                {
                    viewports.Add($"Scene readback failed: {exception.GetBaseException().Message}");
                }
            }

            if (crop is { } area)
            {
                var surface = new DrawingVisual();
                using (var draw = surface.RenderOpen())
                {
                    draw.PushTransform(new ScaleTransform(magnification, magnification));
                    draw.PushTransform(new TranslateTransform(-area.X, -area.Y));
                    Paint(window, new Rect(0, 0, width, height));
                    if (popup != null)
                        Paint(popup, new Rect(popupOrigin, popup.RenderSize));
                    draw.Pop();
                    draw.Pop();

                    void Paint(FrameworkElement source, Rect position) =>
                        draw.DrawRectangle(new VisualBrush(source)
                        {
                            ViewboxUnits = BrushMappingMode.Absolute,
                            Viewbox = new Rect(new Point(), source.RenderSize),
                            Stretch = Stretch.Fill,
                            AutoLayoutContent = false,
                        }, null, position);
                }

                var zoom = new RenderTargetBitmap((int)Math.Ceiling(area.Width * 2 * magnification),
                    (int)Math.Ceiling(area.Height * 2 * magnification),
                    192, 192, PixelFormats.Pbgra32);
                zoom.Render(surface);
                return zoom;
            }

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);
            return NativeWindowFrame.Composite(window, bitmap);
        }
        finally
        {
            foreach (var (view, original) in overrides)
                view.SetCurrentValue(Image.SourceProperty, original);
        }
    }
}
