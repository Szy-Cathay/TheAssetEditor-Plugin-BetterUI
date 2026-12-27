using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Editors.Appearance.Compatibility;

internal sealed partial class StandaloneDialogStyles
{
    private void MusicCulture(Window window, Grid root)
    {
        const string editPrefix = "Edit Culture - ";
        var editing = window.Title.StartsWith(editPrefix, StringComparison.Ordinal);
        var title = editing ? MusicText.Get("EditCulture", window.Title[editPrefix.Length..]) : MusicText.Get("AddCulture");
        if (BindingOperations.IsDataBound(window, Window.TitleProperty))
            edits.SubstituteBinding(window, Window.TitleProperty, title);
        else
            edits.Set(window, Window.TitleProperty, title);

        var fields = root.Children.OfType<Grid>().Single();
        foreach (var field in fields.Children.OfType<TextBlock>())
        {
            if (Grid.GetColumn(field) == 0)
                edits.Set(field, TextBlock.TextProperty, MusicText.Get(Grid.GetRow(field) == 0 ? "State" : "Key"));
            else
            {
                MusicText.Translate(edits, field);
                edits.Set(field, UIElement.OpacityProperty, 1d);
                edits.Resource(field, TextBlock.ForegroundProperty, "Appearance.Muted");
                edits.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, Grid.GetRow(field) == 1 ? 8 : 0));
            }
        }

        MusicText.Translate(edits, root.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 0));
        var note = root.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 2);
        var messages = root.Children.OfType<StackPanel>().Single(p => Grid.GetRow(p) == 4);
        var help = messages.Children.OfType<TextBlock>().First();
        var error = messages.Children.OfType<TextBlock>().Last();
        MusicText.Translate(edits, error);
        edits.Set(messages, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(error, FrameworkElement.MarginProperty, new Thickness(0));

        // Only help is collapsible. The host's warning, error and CanApply stay live.
        var paragraphs = new StackPanel();
        var instructions = new Expander
        {
            Name = "AppearanceMusicHelp", Header = MusicText.Get("Help"),
            Template = theme.DialogTemplate("MusicDisclosure"), Margin = new Thickness(0, 4, 0, 6),
            Content = new ScrollViewer
            {
                MaxHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = paragraphs,
            },
        };
        Grid.SetRow(instructions, 2);
        edits.Add(root, instructions, root.Children.IndexOf(note));
        edits.Move(root, paragraphs, note, 0);
        edits.Move(messages, paragraphs, help, 1);
        edits.Set(note, TextBlock.FontStyleProperty, FontStyles.Normal);
        foreach (var paragraph in new[] { note, help })
        {
            edits.SubstituteBinding(paragraph, TextBlock.TextProperty, MusicText.Get(paragraph == note ? "Wwise" : "Project"));
            edits.Set(paragraph, UIElement.OpacityProperty, 1d);
            edits.Resource(paragraph, TextBlock.ForegroundProperty, "Appearance.Muted");
            edits.Set(paragraph, FrameworkElement.MarginProperty, new Thickness(18, 2, 6, 4));
        }

        var scroll = root.Children.OfType<ScrollViewer>().Single();
        Scroll(scroll, new Thickness(0, 0, 10, 0));
        var slots = (ItemsControl)scroll.Content;
        edits.Set(slots, ItemsControl.ItemTemplateProperty, theme.DialogDataTemplate("MusicCultureSlot"));

        var footer = root.Children.OfType<StackPanel>().Single(p => Grid.GetRow(p) == 5);
        var submit = footer.Children.OfType<Button>().Single(b => b.IsDefault);
        var cancel = footer.Children.OfType<Button>().Single(b => b.IsCancel);
        edits.Move(footer, footer, cancel, 0);
        edits.Set(footer, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
        edits.Set(cancel, ContentControl.ContentProperty, MusicText.Get("Cancel"));
        edits.Set(submit, ContentControl.ContentProperty, MusicText.Get(editing ? "Save" : "Add"));
        FooterButton(cancel, false);
        FooterButton(submit, true, new Thickness(8, 0, 0, 0));
    }
}
