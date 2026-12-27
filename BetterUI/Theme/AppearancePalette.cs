using System.Windows;
using System.Windows.Media;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;

namespace Editors.Appearance.Theme;

internal sealed class AppearancePalette(bool dark, AppearanceAccent accent)
{
    public bool IsDark { get; } = dark;
    public Color Canvas { get; } = Rgb(dark ? 0x141416u : 0xEAEAECu);
    public Color Panel { get; } = Rgb(dark ? 0x1B1B1Du : 0xF2F2F4u);
    public Color Control { get; } = Rgb(dark ? 0x242428u : 0xFAFAFBu);
    public Color Flyout { get; } = Rgb(dark ? 0x2B2B30u : 0xFFFFFFu);
    public Color Text { get; } = Rgb(dark ? 0xE6E6EAu : 0x242427u);
    public Color Muted { get; } = Rgb(dark ? 0xA1A1AAu : 0x56565Eu);
    public Color Disabled { get; } = Rgb(dark ? 0x6C6C75u : 0x696971u);
    public Color Border { get; } = Rgb(dark ? 0x2E2E34u : 0xD5D5DAu);
    public Color StrongBorder { get; } = Rgb(dark ? 0x45454Eu : 0xA3A3ADu);
    public Color Warning { get; } = Rgb(dark ? 0xFFC38Eu : 0x853B13u);
    public Color Danger { get; } = Rgb(dark ? 0xFFADAAu : 0xA42E39u);
    public Color Focus { get; } = AccentColor(accent, dark);
    public Color Hover => Mix(Mix(Control, Text, 0.06), Focus, 0.03);
    public Color Pressed => Mix(Mix(Control, Text, 0.12), Focus, 0.06);
    public Color Selected => Mix(Mix(Panel, Text, 0.10), Focus, 0.09);

    public static Color AccentColor(AppearanceAccent accent, bool dark) => Rgb((accent, dark) switch
    {
        (AppearanceAccent.Teal, true) => 0x62DCC7u,
        (AppearanceAccent.Teal, false) => 0x08766Cu,
        (AppearanceAccent.Amber, true) => 0xF5C46Bu,
        (AppearanceAccent.Amber, false) => 0x875506u,
        (AppearanceAccent.Violet, true) => 0xC8AEFFu,
        (AppearanceAccent.Violet, false) => 0x6842B6u,
        (AppearanceAccent.Coral, true) => 0xFFAE96u,
        (AppearanceAccent.Coral, false) => 0xA13C2Du,
        (_, true) => 0x83B6FFu,
        _ => 0x215DB5u,
    });

    public ThemeFrame CreateFrame(HostTheme host, AppearanceSettings settings)
    {
        var colors = host.Colors.Keys.ToDictionary(key => key, ColorFor);
        var brushes = HostTheme.MapBrushes(colors);
        // Keep canvas, workspace, control and popup surfaces distinct irrespective of the host's tone grouping.
        brushes["App.Background"] = Canvas;
        brushes["App.Border"] = Border;
        brushes["Window.Static.Background"] = Panel;
        brushes["Window.Static.Border"] = Border;
        brushes["Window.Static.Foreground"] = Text;
        brushes["TitleBar.Static.Background"] = Panel;
        brushes["TitleBar.Button.Background"] = Panel;
        brushes["TitleBar.Button.Pressed.Foreground"] = Text;
        brushes["TabItem.Static.Background"] = Canvas;
        brushes["Popup.Static.Background"] = Flyout;
        brushes["Popup.Static.Foreground"] = Text;
        brushes["StatusBar.Static.Background"] = Panel;
        brushes["TreeView.Static.Background"] = Panel;
        brushes["ComboBox.Static.Background"] = Control;
        brushes["TextBox.Static.Background"] = Control;
        // The host also uses this shared brush for enabled search and settings placeholders.
        brushes["ABrush.Foreground.Disabled"] = IsDark ? Rgb(0x888891u) : Disabled;
        brushes["ScrollBar.Static.Background"] = Colors.Transparent;
        brushes["ScrollBar.Static.Border"] = Colors.Transparent;
        brushes["ScrollBar.Static.Thumb"] = StrongBorder;
        brushes["ScrollBar.MouseOver.Thumb"] = Mix(StrongBorder, Text, 0.30);
        brushes["SliderThumb.Static.Background"] = Focus;
        brushes["SliderThumb.Static.Border"] = Mix(Focus, Text, 0.22);
        brushes["SliderThumb.MouseOver.Background"] = Mix(Focus, Text, 0.15);
        brushes["SliderThumb.Pressed.Background"] = Mix(Focus, Text, 0.31);
        brushes["SliderThumb.Track.Border"] = StrongBorder;
        brushes["Markdown.Codeblock.Foregrond"] = Text;

        foreach (var key in brushes.Keys.ToArray())
        {
            if (key.StartsWith("TreeViewItem.Selected", StringComparison.Ordinal) ||
                key.StartsWith("Item.Selected", StringComparison.Ordinal) ||
                key.StartsWith("TabItem.Selected", StringComparison.Ordinal) ||
                key.StartsWith("DataGrid.Row.Selected", StringComparison.Ordinal))
            {
                var active = !key.Contains("Inactive", StringComparison.Ordinal);
                if (key.EndsWith(".Background", StringComparison.Ordinal))
                    brushes[key] = active ? Selected : Mix(Panel, Text, 0.07);
                else if (key.EndsWith(".Border", StringComparison.Ordinal))
                    brushes[key] = Colors.Transparent;
            }
        }

        // The original templates are also used by views that captured a keyed style.
        foreach (var key in brushes.Keys.ToArray())
        {
            if (key.Contains(".Border", StringComparison.Ordinal) &&
                (key.StartsWith("Button.", StringComparison.Ordinal) ||
                 key.StartsWith("ToggleButton.", StringComparison.Ordinal) ||
                 key.StartsWith("TextBox.", StringComparison.Ordinal) ||
                 key.StartsWith("ComboBox.", StringComparison.Ordinal) ||
                 key.StartsWith("ComboBoxItem.", StringComparison.Ordinal) ||
                 key is "MenuItem.MouseOver.Border" or "Item.MouseOver.Border" or "TabItem.MouseOver.Border"))
                brushes[key] = Colors.Transparent;
            if (key.StartsWith("ComboBoxItem.ItemsView.", StringComparison.Ordinal) &&
                key.EndsWith(".Background", StringComparison.Ordinal))
                brushes[key] = key.Contains(".Selected", StringComparison.Ordinal) ? Selected : Hover;
        }

        var tokens = CreateMetrics(settings);
        // The host template uses ItemView, whereas ControlColours declares ItemsView.
        foreach (var (key, color) in brushes.Where(pair => pair.Key.StartsWith("ComboBoxItem.ItemsView.", StringComparison.Ordinal)))
            tokens.Add(key.Replace(".ItemsView.", ".ItemView.", StringComparison.Ordinal), new SolidColorBrush(color));
        foreach (var (key, color) in colors)
            tokens.Add(key, color);

        AddBrush(tokens, "Surface.Canvas", Canvas);
        AddBrush(tokens, "Surface.Panel", Panel);
        AddBrush(tokens, "Surface.Card", Rgb(IsDark ? 0x202023u : 0xF8F8FAu));
        AddBrush(tokens, "Surface.Control", Control);
        AddBrush(tokens, "Surface.Flyout", Flyout);
        AddBrush(tokens, "Text", Text);
        AddBrush(tokens, "Muted", Muted);
        AddBrush(tokens, "Disabled", Disabled);
        AddBrush(tokens, "Border", Border);
        AddBrush(tokens, "StrongBorder", StrongBorder);
        AddBrush(tokens, "SplitterEdgeHover", IsDark ? Rgb(0x767680u) : Rgb(0x73737Eu));
        AddBrush(tokens, "Divider", Rgb(IsDark ? 0x28282Eu : 0xDCDCE2u));
        AddBrush(tokens, "Focus", Focus);
        AddBrush(tokens, "FocusInk", Rgb(IsDark ? 0x141416u : 0xFFFFFFu));
        tokens.Add("Appearance.CheckMark", tokens["Appearance.FocusInk"]);
        AddBrush(tokens, "FocusHover", Mix(Focus, Text, 0.12));
        AddBrush(tokens, "Hover", Hover);
        AddBrush(tokens, "Pressed", Pressed);
        AddBrush(tokens, "Selected", Selected);
        AddBrush(tokens, "Warning", Warning);
        AddBrush(tokens, "DirtyDot", Rgb(IsDark ? 0xEFB76Cu : 0xAB6918u));
        AddBrush(tokens, "WorkspaceTabFill", Mix(Panel, Text, IsDark ? 0.055 : 0.08));
        AddBrush(tokens, "AudioWaveformTint", IsDark ? Colors.Transparent : Text);
        AddBrush(tokens, "PackFolder", Rgb(IsDark ? 0xEAC37Au : 0xE2AD49u));
        AddBrush(tokens, "PackFolderEdge", Rgb(IsDark ? 0xF0CB86u : 0xA3701Bu));
        AddBrush(tokens, "PackProject", Rgb(IsDark ? 0x75D6A7u : 0x117249u));
        AddBrush(tokens, "PackModel", Rgb(IsDark ? 0x8AC2FFu : 0x245EABu));
        AddBrush(tokens, "PackTexture", Rgb(IsDark ? 0x72D6AAu : 0x126D47u));
        AddBrush(tokens, "PackAnimation", Rgb(IsDark ? 0xC3A4FFu : 0x7344B4u));
        AddBrush(tokens, "PackMaterial", Rgb(IsDark ? 0xEDCF89u : 0x885A10u));
        AddBrush(tokens, "PackAudio", Rgb(IsDark ? 0xF59CB8u : 0xAC345Fu));
        AddBrush(tokens, "PackScene", Rgb(IsDark ? 0x71D2E5u : 0x146E81u));
        AddBrush(tokens, "Danger", Danger);
        var workspaceAccent = accent == AppearanceAccent.Blue ? Rgb(0x2465D2u) : AccentColor(accent, false);
        AddBrush(tokens, "WorkspaceAccent", workspaceAccent);
        AddBrush(tokens, "WorkspaceHover", Mix(Panel, Focus, IsDark ? 0.17 : 0.11));
        AddBrush(tokens, "SplitterHover", Mix(Border, Focus, 0.47));
        AddBrush(tokens, "CaptionClose", Rgb(0xA83946u));
        AddBrush(tokens, "CaptionClosePressed", Rgb(0x892C38u));
        var code = new CodePalette(IsDark);
        tokens.Add("Appearance.Code.Background", code.Background);
        tokens.Add("Appearance.Code.Text", code.Text);
        tokens.Add("Appearance.Code.LineNumbers", code.LineNumbers);
        AddBrush(tokens, "Code.CurrentLine", Mix(code.Background.Color, Text, IsDark ? 0.055 : 0.05));
        AddBrush(tokens, "Code.Guide", Mix(code.Background.Color, Text, IsDark ? 0.15 : 0.16));
        AddBrush(tokens, "Code.Match", IsDark ? Color.FromArgb(92, 189, 129, 31) : Color.FromArgb(96, 255, 202, 80));
        var selectionBorder = new Pen(new SolidColorBrush(StrongBorder), 1);
        selectionBorder.Freeze();
        tokens.Add("Appearance.Code.SelectionBorder", selectionBorder);
        return new ThemeFrame(tokens, brushes, code);
    }

    internal static ResourceDictionary CreateMetrics(AppearanceSettings settings)
    {
        var font = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        var textSize = 12 * settings.FontScale / 100d;
        var (button, row, input, height) = settings.Density switch
        {
            AppearanceDensity.Compact => (new Thickness(4, 1, 4, 1), new Thickness(4, 1, 4, 1), new Thickness(4, 1, 4, 1), 19d),
            AppearanceDensity.Comfortable => (new Thickness(9, 4, 9, 4), new Thickness(5, 3, 5, 3), new Thickness(6, 4, 6, 4), 26d),
            _ => (new Thickness(6, 2, 6, 2), new Thickness(4, 2, 4, 2), new Thickness(5, 2, 5, 2), 22d),
        };
        var comfortable = settings.Density == AppearanceDensity.Comfortable;
        var tabVertical = settings.Density == AppearanceDensity.Compact ? 3d : 4d;
        return new ResourceDictionary
        {
            ["Appearance.Font"] = font,
            ["Appearance.TextSize"] = textSize,
            ["Appearance.StatusVersionSize"] = textSize + 1,
            ["Appearance.PaneHeadingSize"] = textSize + 2,
            ["Appearance.ControlHeight"] = height,
            ["Appearance.RowHeight"] = Math.Max(17, height - 2),
            ["Appearance.SearchHeight"] = Math.Max(height + 6, textSize + 12),
            ["Appearance.PackRowHeight"] = Math.Max(height, textSize + 6),
            ["Appearance.ButtonPadding"] = button,
            ["Appearance.InputPadding"] = input,
            ["Appearance.NumericPadding"] = new Thickness(3, 1, 3, 1),
            ["Appearance.MenuPadding"] = new Thickness(7, row.Top, 7, row.Bottom),
            ["Appearance.MainMenuPadding"] = new Thickness(11, tabVertical, 11, tabVertical),
            ["Appearance.RowPadding"] = row,
            ["Appearance.TabPadding"] = new Thickness(10, tabVertical, 8, tabVertical),
            ["Appearance.ToolPadding"] = new Thickness(3, row.Top, 3, row.Bottom),
            // The 3D inspectors fit several independent tool sections into one narrow column.
            ["Appearance.Inspector.ButtonPadding"] = comfortable ? new Thickness(6, 2, 6, 2) : button,
            ["Appearance.Inspector.InputPadding"] = comfortable ? new Thickness(5, 2, 5, 2) : input,
            ["Appearance.Inspector.ControlHeight"] = comfortable ? 22d : height,
            ["Appearance.ScrollSize"] = comfortable ? 11d : 9d,
            [SystemFonts.MenuFontFamilyKey] = font,
            [SystemFonts.MenuFontSizeKey] = textSize,
            [SystemFonts.StatusFontFamilyKey] = font,
            [SystemFonts.StatusFontSizeKey] = textSize,
        };
    }

    private Color ColorFor(string key)
    {
        var parts = key.Split('.');
        return parts[1] switch
        {
            "Foreground" => parts[2] switch { "Deeper" => Muted, "Disabled" => Disabled, _ => Text },
            "Glyph" => parts[2] switch { "Disabled" => Disabled, "MouseOver" => Focus, _ => Text },
            "ColourfulGlyph" => parts[2] switch { "Disabled" => Disabled, "MouseDown" => Mix(Focus, Text, 0.22), _ => Focus },
            "AccentTone1" or "AccentTone2" or "AccentTone3" => parts[2] == "Border"
                ? StrongBorder
                : parts[1] switch { "AccentTone1" => Hover, "AccentTone2" => Selected, _ => Pressed },
            _ => Tone(parts),
        };
    }

    private Color Tone(string[] parts)
    {
        var tone = parts[1] switch
        {
            "Tone1" => Canvas,
            "Tone2" => Mix(Canvas, Panel, 0.60),
            "Tone3" => Panel,
            "Tone4" => Mix(Panel, Control, 0.70),
            "Tone5" => Control,
            "Tone6" => Mix(Control, Flyout, 0.38),
            "Tone7" => Flyout,
            "Tone8" => Mix(Flyout, Text, 0.14),
            "Tone9" => Mix(Flyout, Text, 0.24),
            _ => throw new InvalidOperationException($"Unmapped host tone {parts[1]}."),
        };
        var basis = parts[2] == "Border" ? Mix(Border, tone, 0.22) : tone;
        return parts[3] switch
        {
            "MouseOver" => Mix(Mix(basis, Text, 0.06), Focus, 0.03),
            "MouseDown" => Mix(Mix(basis, Text, 0.10), Focus, 0.05),
            "Selected" when parts.Length == 5 => Mix(basis, Text, 0.06),
            "Selected" => Mix(Mix(basis, Text, 0.08), Focus, 0.08),
            "Disabled" => Mix(basis, Panel, 0.42),
            _ => basis,
        };
    }

    private static void AddBrush(ResourceDictionary tokens, string key, Color value)
    {
        var brush = new SolidColorBrush(value);
        brush.Freeze();
        tokens.Add("Appearance." + key, brush);
    }

    private static Color Rgb(uint value) => Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);

    internal static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount),
        (byte)Math.Round(from.G + (to.G - from.G) * amount),
        (byte)Math.Round(from.B + (to.B - from.B) * amount));
}

internal sealed record ThemeFrame(ResourceDictionary Tokens, IReadOnlyDictionary<string, Color> BrushColors, CodePalette Code);
