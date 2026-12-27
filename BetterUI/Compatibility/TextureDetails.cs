using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// AE supplies a text report, not the texture itself. Preserve unknown fields and skip
// sections that the image loader did not return (including non-DDS textures).
internal static class TextureReport
{
    internal sealed record Section(string Key, List<(string Label, string Value)> Fields);

    public static List<Section> Read(string report, Func<string, string> translate)
    {
        var sections = new List<Section>();
        var current = new Section("Basic", []);
        using var reader = new System.IO.StringReader(report);
        while (reader.ReadLine() is { } line)
        {
            var text = line.Trim();
            if (text.Length == 0)
                continue;
            if (text is "Header" or "PixelFormat" or "Header10")
            {
                current = new Section(text, []);
                continue;
            }

            if (current.Fields.Count == 0)
                sections.Add(current);
            var split = text.IndexOf(':');
            if (split < 0)
            {
                current.Fields.Add(("", text));
                continue;
            }
            var field = text[..split].Trim();
            var key = field switch
            {
                "Stored format" => "StoredFormat",
                "Decoded format" => "DecodedFormat",
                "MipMapCount" => "MipMaps",
                "Width" or "Height" or "BitsPerPixel" or "Compressed" or "IsDdsImage" or "Depth" or
                "Caps" or "Caps2" or "Caps3" or "Caps4" or "ABitMask" or "BBitMask" or "FourCC" or
                "GBitMask" or "PixelFormatFlags" or "RBitMask" or "RGBBitCount" or "Size" or
                "DxgiFormat" or "ResourceDimension" or "MiscFlag" or "ArraySize" or "MiscFlags2" => field,
                _ => null,
            };
            // Some AE versions omit the closing quote on Caps and MiscFlag.
            var value = text[(split + 1)..].Trim().Trim('\'');
            if (field is "Compressed" or "IsDdsImage" && bool.TryParse(value, out var flag))
                value = translate(flag ? "Yes" : "No");
            current.Fields.Add((key == null ? field : translate(key), value));
        }
        return sections;
    }

    public static string CopyText(IEnumerable<Section> sections, Func<string, string> translate)
    {
        var text = new StringBuilder();
        foreach (var section in sections)
        {
            if (text.Length > 0)
                text.AppendLine();
            text.AppendLine(translate(section.Key));
            foreach (var (label, value) in section.Fields)
            {
                if (label.Length > 0)
                    text.Append(label).Append('\t');
                text.AppendLine(value);
            }
        }
        return text.ToString().TrimEnd();
    }
}

internal sealed partial class StandaloneDialogStyles
{
    private static string TextureLabel(string key) => LocExtension.GetText("Appearance.VisualEditors." + key);

    private bool TextureDetails(Window window, UserControl details)
    {
        if (details.DataContext is not string report || details.Content is not Grid root ||
            root.Children.OfType<TextBox>().FirstOrDefault() is not { } original)
            return false;
        var sections = TextureReport.Read(report, TextureLabel);
        if (sections.Count == 0)
            return false;

        edits.Set(window, Window.TitleProperty, TextureLabel("Details"));
        edits.Set(window, FrameworkElement.MinWidthProperty, 340d);
        edits.Set(window, FrameworkElement.MinHeightProperty, 240d);
        var panel = new DockPanel { Name = "AppearanceTextureDetails", Margin = new Thickness(14) };
        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        panel.Children.Add(footer);
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) };
        status.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        var copy = new Button { Content = TextureLabel("CopyAll"), Name = "AppearanceTextureCopy", FontWeight = FontWeights.Normal };
        DockPanel.SetDock(copy, Dock.Right);
        footer.Children.Add(copy);
        footer.Children.Add(status);
        new AnimationEditorForms(theme, edits).Primary(copy, 30, FontWeights.Normal);
        copy.MinWidth = 104;
        copy.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(TextureReport.CopyText(sections, TextureLabel));
                status.Text = TextureLabel("Copied");
            }
            catch (ExternalException) { status.Text = TextureLabel("CopyFailed"); }
        };

        var cards = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Template = theme.AnimationTemplate("SidebarScrollViewer"), Padding = new Thickness(0, 0, 11, 0),
        };
        panel.Children.Add(scroll);
        foreach (var section in sections)
        {
            var card = new AnimationEditorForms(theme, edits).Card("AppearanceTexture" + section.Key);
            card.Margin = new Thickness(0, cards.Children.Count == 0 ? 0 : 8, 0, 0);
            card.Padding = new Thickness(8, 6, 8, 6);
            var table = TextureFields(section);
            var header = TextureLabel(section.Key);
            if (section.Key == "Basic")
            {
                var body = new StackPanel();
                body.Children.Add(new TextBlock { Text = header, FontWeight = FontWeights.Normal, Margin = new Thickness(5, 3, 0, 3) });
                body.Children.Add(table);
                card.Child = body;
            }
            else
                card.Child = new Expander { Template = theme.DialogTemplate("MusicDisclosure"),
                    Header = header, IsExpanded = section.Key == "Header", Content = table, FontWeight = FontWeights.Normal };
            cards.Children.Add(card);
        }
        edits.Replace(root, original, panel);
        return true;
    }

    private Grid TextureFields(TextureReport.Section section)
    {
        var grid = new Grid { Margin = new Thickness(5, 4, 5, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        foreach (var (label, value) in section.Fields)
        {
            var index = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 22 });
            var caption = new TextBlock
            {
                Text = label, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Normal,
                Margin = new Thickness(0, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center,
            };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            var field = new TextBox
            {
                Text = value, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Normal,
                Template = theme.DialogTemplate("TextureValue"), MinHeight = 0, Margin = new Thickness(0, 2, 0, 2),
                VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(0),
            };
            field.SetResourceReference(Control.ForegroundProperty, "Appearance.Text");
            System.Windows.Automation.AutomationProperties.SetName(field, label);
            Grid.SetRow(caption, index);
            Grid.SetRow(field, index);
            Grid.SetColumn(field, 1);
            grid.Children.Add(caption);
            grid.Children.Add(field);
        }
        return grid;
    }
}
