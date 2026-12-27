using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Shared.GameFormats.AnimationPack;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

public sealed class UtilityDialogDisplay : IValueConverter
{
    internal static string Text(string key) => LocExtension.GetText("Appearance.Utility." + key);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width)
        {
            var item = Math.Clamp(width * 0.32, 126, 380);
            return parameter switch
            {
                "ErrorType" => 136d,
                "ItemName" => item,
                _ => Math.Max(144, width - item - 166)
            };
        }
        if (value is IAnimationBinGenericFormat fragment)
            return fragment.FullPath;
        var text = value as string ?? "";
        if (parameter is "Folder")
        {
            // Only translate the host's known hint. A different host message must survive intact.
            const string start = "Saved under ";
            const string end = " - only the file name below is yours to choose.";
            if (text.StartsWith(start, StringComparison.Ordinal) && text.EndsWith(end, StringComparison.Ordinal))
                return string.Format(culture, Text("Folder"), text[start.Length..^end.Length]);
        }
        if (parameter is "Severity" && text is "Error" or "Warning" or "Ok")
            return Text(text);
        return text;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

internal sealed partial class StandaloneDialogStyles
{
    private static string UtilityText(string key) => UtilityDialogDisplay.Text(key);

    private void UtilityAction(Button button, bool primary = false, double minimum = 104)
    {
        CompactAction(button, primary);
        edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
        edits.Set(button, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(button, FrameworkElement.MinWidthProperty, minimum);
        edits.Set(button, FrameworkElement.HeightProperty, 30d);
    }

    private void UtilityFooter(StackPanel footer, string? caption = null)
    {
        var action = footer.Children.OfType<Button>().First();
        var cancel = footer.Children.OfType<Button>().Last();
        if (caption != null)
            edits.Set(action, ContentControl.ContentProperty, UtilityText(caption));
        edits.Set(cancel, ContentControl.ContentProperty, UtilityText("Cancel"));
        edits.Move(footer, footer, cancel, 0);
        edits.Set(footer, FrameworkElement.MarginProperty, new Thickness(0, 10, 0, 0));
        edits.Set(footer, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        UtilityAction(action, true);
        UtilityAction(cancel);
        edits.Set(cancel, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(action, FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));
    }

    private void CountLabel(Panel parent, BindingBase count)
    {
        var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Normal };
        label.SetBinding(TextBlock.TextProperty, count);
        label.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        edits.Add(parent, label, parent.Children.Count);
    }

    private void EmptyHint(Grid parent, ItemsControl items, string message)
    {
        var empty = new TextBlock
        {
            Text = message, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12), IsHitTestVisible = false
        };
        empty.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        empty.Style = new Style(typeof(TextBlock))
        {
            Triggers = { new DataTrigger
            {
                Binding = new Binding("HasItems") { Source = items }, Value = true,
                Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) }
            } }
        };
        Grid.SetRow(empty, Grid.GetRow(items));
        edits.Add(parent, empty, parent.Children.Count);
    }

    private void CampaignPicker(Window window, Grid root)
    {
        var filter = root.Children.OfType<TextBox>().Single();
        var list = root.Children.OfType<ListBox>().Single();
        var footer = root.Children.OfType<StackPanel>().Single();
        var fragment = list.Name == "FragmentListBox";
        edits.Set(window, Window.TitleProperty, UtilityText(fragment ? "BuildSet" : "OpenSet"));
        edits.Set(window, FrameworkElement.MinWidthProperty, 410d);
        edits.Set(window, FrameworkElement.MinHeightProperty, fragment ? 310d : 230d);
        edits.Set(filter, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 8));
        edits.Set(filter, FrameworkElement.MinHeightProperty, 28d);
        edits.Set(filter, FrameworkElement.TagProperty, UtilityText("Filter"));
        edits.Set(filter, FrameworkElement.ToolTipProperty, UtilityText("Filter"));
        edits.Set(filter, AutomationProperties.NameProperty, UtilityText("Filter"));
        edits.Set(filter, Control.TemplateProperty, theme.Template("AnimationFilterChrome"));

        var card = Card(root, list, "AppearanceCampaignFiles");
        card.Padding = new Thickness(4);
        if (!fragment)
            edits.Set(list, ItemsControl.DisplayMemberPathProperty, "");
        edits.Set(list, ItemsControl.ItemTemplateProperty, theme.DialogDataTemplate(fragment ? "BattleFragment" : "CampaignBin"));
        List(list, theme.DialogTemplate("SettingsNavigationItem"), new Thickness(0, 1, 0, 1));
        EmptyHint(root, list, UtilityText("NoMatches"));
        foreach (var option in root.Children.OfType<CheckBox>())
        {
            edits.Set(option, ContentControl.ContentProperty, UtilityText(Grid.GetRow(option) == 2 ? "Ground" : "Freeze"));
            edits.Set(option, ContentControl.ContentTemplateProperty, theme.DialogDataTemplate("AudioField"));
            edits.Set(option, FrameworkElement.MarginProperty, new Thickness(0, Grid.GetRow(option) == 2 ? 10 : 6, 0, 0));
        }
        UtilityFooter(footer, fragment ? "Generate" : "Open");
        var stats = new StackPanel { Margin = new Thickness(0, 10, 222, 0) };
        Grid.SetRow(stats, Grid.GetRow(footer));
        CountLabel(stats, new Binding("Items.Count") { Source = list, StringFormat = UtilityText("Count") });
        stats.VerticalAlignment = VerticalAlignment.Center;
        edits.Add(root, stats, root.Children.Count);
    }

    private void CampaignEntry(Window window, Grid root)
    {
        edits.Set(window, Window.SizeToContentProperty, SizeToContent.Height);
        edits.Set(window, FrameworkElement.WidthProperty, 460d);
        var label = root.Children.OfType<TextBlock>().Last();
        var status = root.Children.OfType<ComboBox>().SingleOrDefault();
        edits.Set(window, Window.TitleProperty, UtilityText(status != null ? "AddStatus" : "SaveAs"));
        edits.Set(label, TextBlock.TextProperty, UtilityText(status != null ? "StatusName" : "FileName"));
        edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        if (status is { } combo)
        {
            edits.Set(combo, FrameworkElement.MinHeightProperty, 28d);
            edits.Set(combo, FrameworkElement.ToolTipProperty, UtilityText("StatusHint"));
            var help = new TextBlock { Text = UtilityText("StatusHint"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            help.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            Grid.SetRow(help, 2);
            edits.Add(root, help, root.Children.Count);
        }
        else
        {
            var folder = root.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 0);
            edits.Rebind(folder, TextBlock.TextProperty, new Binding("FolderHint")
            {
                Mode = BindingMode.OneWay, Converter = new UtilityDialogDisplay(), ConverterParameter = "Folder"
            });
            edits.Set(folder, UIElement.OpacityProperty, 1d);
            edits.Resource(folder, TextBlock.ForegroundProperty, "Appearance.Muted");
            edits.Set(root.Children.OfType<TextBox>().Single(), FrameworkElement.MinHeightProperty, 28d);
        }
        UtilityFooter(root.Children.OfType<StackPanel>().Single(), status != null ? "Add" : "Save");
    }
}
