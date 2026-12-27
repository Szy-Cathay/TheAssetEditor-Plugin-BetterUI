using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ICSharpCode.AvalonEdit;

namespace Test.Appearance.Renderer;

internal static class PaletteAudit
{
    public static IEnumerable<string> Scan(FrameworkElement root, IEnumerable<FrameworkElement> nodes, bool dark)
    {
        foreach (var element in nodes)
        {
            if (!element.IsVisible || element.RenderSize.Width < 2 || element.RenderSize.Height < 2 ||
                LayoutAudit.VisibleBounds(element, root) is not { IsEmpty: false } visible)
                continue;

            if (dark && SolidPaint(element) is { } paint && paint.Color.A > 230 && paint.Opacity > 0.9 &&
                visible.Width >= 38 && visible.Height >= 11)
            {
                var light = Luminance(paint.Color);
                var area = visible.Width * visible.Height;
                var (r, g, b) = (paint.Color.R, paint.Color.G, paint.Color.B);
                var neutral = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) <= 32;
                if (neutral && (light >= 0.72 && area >= 620 || light >= 0.33 && area >= 18000))
                    yield return $"BrightSurface {Describe(element)} {paint.Color} {visible.Width:F0}×{visible.Height:F0}";
            }

            if (dark && element is Border { TemplatedParent: GroupBox, BorderBrush: SolidColorBrush { Color.A: > 230 } stroke } border &&
                border.BorderThickness != default && visible.Width >= 70 && Luminance(stroke.Color) >= 0.66)
                yield return $"BrightGroupFrame {Describe(element)} {stroke.Color}";

            if (element.IsEnabled && TextSample(element) is { } sample &&
                Background(element, sample.OnOwnSurface) is { } background)
            {
                var ratio = Contrast(sample.Foreground, background, element.Opacity);
                if (ratio < sample.Minimum)
                    yield return $"LowTextContrast {Describe(element)} '{Ellipsize(sample.Text)}' {ratio:F2}:1 " +
                        $"(fg={sample.Foreground.Color}, bg={background})";
            }

            if (element is TextEditor { Background: SolidColorBrush codeBackground } editor &&
                editor.TextArea.TextView.VisualLinesValid)
            {
                foreach (var foreground in editor.TextArea.TextView.VisualLines.SelectMany(line => line.Elements)
                    .Select(part => part.TextRunProperties.ForegroundBrush).OfType<SolidColorBrush>().DistinctBy(brush => brush.Color))
                {
                    var ratio = Contrast(foreground, codeBackground.Color, editor.Opacity);
                    if (ratio < 4.5)
                        yield return $"LowSyntaxContrast {Describe(element)} {ratio:F2}:1 (fg={foreground.Color}, bg={codeBackground.Color})";
                }
                if (editor.ShowLineNumbers && editor.LineNumbersForeground is SolidColorBrush lineNumbers &&
                    Contrast(lineNumbers, codeBackground.Color, 1) < 4.5)
                    yield return $"LowLineNumberContrast {Describe(element)} (fg={lineNumbers.Color}, bg={codeBackground.Color})";
            }
        }
    }

    private static TextPaint? TextSample(FrameworkElement element) => element switch
    {
        TextBlock { Text: var text, Foreground: SolidColorBrush brush } when !string.IsNullOrWhiteSpace(text) =>
            new(text, brush, false, 3),
        TextBox { Text: var text, Foreground: SolidColorBrush brush } when !string.IsNullOrWhiteSpace(text) =>
            new(text, brush, true, 3),
        TextEditor { Foreground: SolidColorBrush brush } => new("code editor", brush, true, 4.5),
        _ => null,
    };

    private static Color? Background(FrameworkElement element, bool onOwnSurface)
    {
        if (element.Name == "AppearanceKitbashStats")
            return CaptureSurface.SceneBehind(element);
        for (var current = onOwnSurface ? element : VisualTreeHelper.GetParent(element);
             current is FrameworkElement frame; current = VisualTreeHelper.GetParent(frame))
        {
            if (SolidPaint(frame) is { Color.A: 255, Opacity: > 0.99 } brush)
                return brush.Color;
        }
        return null;
    }

    private static SolidColorBrush? SolidPaint(FrameworkElement element) => SurfacePaint(element) switch
    {
        SolidColorBrush solid => solid,
        VisualBrush { Visual: Panel { Background: SolidColorBrush solid } } => solid,
        _ => null,
    };

    private static Brush? SurfacePaint(FrameworkElement element) => element switch
    {
        Border border => border.Background,
        Panel panel => panel.Background,
        Rectangle rectangle => rectangle.Fill,
        TextBox box => ((box.Template?.FindName("Chrome", box) ?? box.Template?.FindName("border", box)) as Border)?.Background
            ?? box.Background,
        TextEditor editor => editor.Background,
        Window window => window.Background,
        _ => null,
    };

    private static string Describe(FrameworkElement element)
    {
        var type = element.GetType().Name;
        if (!string.IsNullOrEmpty(element.Name))
            type += "." + element.Name;
        if (element.TemplatedParent is Control control)
            type += $"[{control.GetType().Name}]";
        return type;
    }

    private static string Ellipsize(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        return firstLine.Length > 65 ? firstLine[..65] + "…" : firstLine;
    }

    internal static double Contrast(SolidColorBrush foreground, Color background, double opacity)
    {
        var color = foreground.Color;
        var alpha = color.A / 255d * foreground.Opacity * opacity;
        var rendered = Color.FromRgb(Composite(color.R, background.R), Composite(color.G, background.G), Composite(color.B, background.B));
        var lighter = Luminance(rendered);
        var darker = Luminance(background);
        return (Math.Max(lighter, darker) + 0.05) / (Math.Min(lighter, darker) + 0.05);

        byte Composite(byte text, byte surface) => (byte)Math.Round(text * alpha + surface * (1 - alpha));
    }

    private static double Luminance(Color color) =>
        0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

    private static double Linear(byte channel)
    {
        var value = channel / 255d;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private sealed record TextPaint(string Text, SolidColorBrush Foreground, bool OnOwnSurface, double Minimum);
}
