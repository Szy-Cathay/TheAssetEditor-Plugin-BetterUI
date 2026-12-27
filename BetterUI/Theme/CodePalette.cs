using System.Windows.Media;

namespace Editors.Appearance.Theme;

internal sealed class CodePalette(bool dark)
{
    public SolidColorBrush Background { get; } = Brush(dark ? 0x18181B : 0xFBFBFC);
    public SolidColorBrush Text { get; } = Brush(dark ? 0xE6E6EA : 0x242427);
    public SolidColorBrush LineNumbers { get; } = Brush(dark ? 0xA1A1AA : 0x62626D);

    private readonly SolidColorBrush _red = Brush(dark ? 0xF4A6AF : 0x923744);
    private readonly SolidColorBrush _amber = Brush(dark ? 0xE9BE8A : 0x7C4D1E);
    private readonly SolidColorBrush _green = Brush(dark ? 0xA6D5B3 : 0x286548);
    private readonly SolidColorBrush _teal = Brush(dark ? 0x90D5D0 : 0x246467);
    private readonly SolidColorBrush _blue = Brush(dark ? 0xA7C3FF : 0x294F96);
    private readonly SolidColorBrush _violet = Brush(dark ? 0xD4B6F0 : 0x6A4388);

    private readonly SolidColorBrush _comment = Brush(dark ? 0x93AF91 : 0x49734B);

    // These are the native XML definition's colours, before our generic hue mapping.
    public SolidColorBrush MapXml(Color color) =>
        color == Colors.DarkMagenta ? _blue :
        color == Colors.Red ? _teal :
        color == Colors.Blue ? _amber :
        color == Colors.Green ? _comment :
        color == Colors.Teal ? _violet : MapSyntax(color);

    public SolidColorBrush MapSyntax(Color color)
    {
        var max = Math.Max(color.R, Math.Max(color.G, color.B));
        var min = Math.Min(color.R, Math.Min(color.G, color.B));
        var chroma = max - min;
        if (chroma < 18)
            return max is < 40 or > 220 ? Text : LineNumbers;

        var hue = max == color.R ? (color.G - color.B) / (double)chroma
            : max == color.G ? 2 + (color.B - color.R) / (double)chroma
            : 4 + (color.R - color.G) / (double)chroma;
        hue = (hue + 6) % 6 * 60;
        return hue switch
        {
            < 20 or >= 340 => _red,
            < 70 => _amber,
            < 160 => _green,
            < 203 => _teal,
            < 255 => _blue,
            _ => _violet,
        };
    }

    private static SolidColorBrush Brush(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }
}
