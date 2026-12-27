using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Material.Icons;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class StandaloneDialogStyles
{
    private static string AudioText(string key) => LocExtension.GetText("Appearance.AudioDialog." + key);

    private void AudioDialog(Window window, Grid root, string action, string[] fields)
    {
        var form = root.Children.OfType<Grid>().Single();
        var rows = form.Children.OfType<Grid>().OrderBy(Grid.GetRow).ToArray();
        var labels = rows.SelectMany(row => row.Children.OfType<Label>().OrderBy(Grid.GetRow)).ToArray();
        var footer = root.Children.OfType<StackPanel>().Single();
        var buttons = footer.Children.OfType<Button>().ToArray();
        if (labels.Length != fields.Length || buttons.Length != 2 || rows.Any(row => row.ColumnDefinitions.Count < 2))
            return;

        edits.Set(window, Window.TitleProperty, AudioText(action + "Title"));
        edits.Set(window, Window.SizeToContentProperty, SizeToContent.Height);
        edits.Set(window, Control.FontWeightProperty, FontWeights.Normal);
        var hint = root.Children.OfType<TextBlock>().SingleOrDefault();
        if (hint == null)
        {
            hint = new TextBlock();
            edits.Add(root, hint, 0);
        }
        edits.Set(hint, TextBlock.TextProperty, AudioText(action + "Hint"));
        edits.Set(hint, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        edits.Set(hint, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 10));
        edits.Resource(hint, TextBlock.ForegroundProperty, "Appearance.Muted");

        // Share the measured label width even across the separate output and source groups.
        edits.Set(form, Grid.IsSharedSizeScopeProperty, true);
        edits.Set(form, FrameworkElement.MarginProperty, new Thickness(0));
        for (var i = 0; i < labels.Length; i++)
        {
            var label = labels[i];
            edits.Set(label, ContentControl.ContentProperty, AudioText(fields[i]));
            edits.Set(label, ContentControl.ContentTemplateProperty, theme.DialogDataTemplate("AudioField"));
            edits.Set(label, Control.FontWeightProperty, FontWeights.Normal);
            edits.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            edits.Set(label, FrameworkElement.MaxWidthProperty, action == "Create" ? 148d : 196d);
            edits.Set(label, Control.PaddingProperty, new Thickness(0, 0, 14, 0));
        }

        var split = action is "Merge" or "Convert";
        AddGroup(0, split ? 2 : rows.Length);
        if (split)
            AddGroup(2, rows.Length - 2);

        foreach (var row in rows)
        {
            var column = row.ColumnDefinitions[0];
            edits.Set(column, ColumnDefinition.WidthProperty, GridLength.Auto);
            edits.Set(column, ColumnDefinition.SharedSizeGroupProperty, "AudioLabels");
            foreach (var input in row.Children.OfType<TextBox>())
            {
                edits.Set(input, Control.PaddingProperty, new Thickness(7, 2, 7, 2));
                edits.Set(input, FrameworkElement.MinHeightProperty, 26d);
                if (!input.IsReadOnly)
                    continue;

                // Keep the original TextBox, selection, and unabridged two-way value for copying.
                edits.Set(input, Control.TemplateProperty, theme.DialogTemplate("AudioPath"));
                edits.Bind(input, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = input });
                edits.Set(input, ToolTipService.ShowOnDisabledProperty, true);
            }
            if (row.Children.OfType<Button>().SingleOrDefault() is { } browse)
            {
                var name = AudioText("Browse") + " " + row.Children.OfType<Label>().Single().Content;
                edits.Set(browse, AutomationProperties.NameProperty, name);
                edits.Set(browse, FrameworkElement.ToolTipProperty, name);
                edits.Set(browse, ContentControl.ContentProperty, KitbashStyles.Icon(MaterialIconKind.FolderOpenOutline, 15));
                edits.Set(browse, FrameworkElement.MarginProperty, new Thickness(6, 0, 0, 0));
                edits.Set(browse, Control.PaddingProperty, new Thickness(0));
                edits.Set(browse, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
                edits.Resource(browse, Control.BackgroundProperty, "Appearance.Surface.Control");
            }
            if (row.Children.OfType<ComboBox>().SingleOrDefault() is { } language)
            {
                var template = theme.DialogDataTemplate("AudioLanguage");
                edits.Set(language, ItemsControl.ItemTemplateProperty, template);
                // ComboBox caches its selected template before the window's Loaded event.
                // Refresh only the presenter. Changing SelectedItem here would write to AE.
                if (language.Template?.FindName("SelectionSite", language) is ContentPresenter site)
                    edits.Set(site, ContentPresenter.ContentTemplateProperty, template);
            }
            if (row.Children.OfType<CheckBox>().SingleOrDefault() is { } wwise)
            {
                edits.Set(wwise, ContentControl.ContentProperty, AudioText("ReadStates"));
                edits.Set(wwise, FrameworkElement.ToolTipProperty, row.Children.OfType<Label>().Single().ToolTip);
            }
            if (row.Children.OfType<ListBox>().SingleOrDefault() is { } banks)
                AudioBanks(row, banks);
        }

        edits.Set(footer, FrameworkElement.MarginProperty, new Thickness(0, 10, 0, 0));
        edits.Move(footer, footer, buttons[1], 0);
        foreach (var button in buttons)
        {
            var primary = button == buttons[0];
            CompactAction(button, primary);
            edits.Set(button, ContentControl.ContentProperty, AudioText(primary ? action : "Cancel"));
            edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
            edits.Set(button, FrameworkElement.MinWidthProperty, 104d);
            edits.Set(button, FrameworkElement.WidthProperty, 104d);
            edits.Set(button, FrameworkElement.HeightProperty, 30d);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(primary ? 8 : 0, 0, 0, 0));
        }

        void AddGroup(int first, int count)
        {
            var card = new AnimationEditorForms(theme, edits).Card();
            card.IsHitTestVisible = false;
            card.Margin = new Thickness(0, first == 0 ? 0 : 8, 0, 0);
            Grid.SetRow(card, first);
            Grid.SetRowSpan(card, count);
            edits.Add(form, card, 0);
            for (var i = first; i < first + count; i++)
            {
                var top = i == first ? 12 + card.Margin.Top : 8;
                edits.Set(rows[i], FrameworkElement.MarginProperty, new Thickness(12, top, 12, i == first + count - 1 ? 12 : 0));
            }
        }
    }

    private void AudioBanks(Grid row, ListBox banks)
    {
        // SelectionMode.Extended highlights rows independently of the host's checkboxes.
        var count = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        count.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        count.SetBinding(TextBlock.TextProperty, new MultiBinding
        {
            StringFormat = AudioText("Checked"),
            Bindings = { new Binding("SelectedModdedSoundBanks.Count"), new Binding("ModdedSoundBanks.Count") }
        });
        Grid.SetRow(count, 1);
        Grid.SetColumn(count, 1);
        edits.Add(row, count, row.Children.Count);

        var listRow = new RowDefinition { Height = GridLength.Auto };
        row.RowDefinitions.Add(listRow);
        edits.OnRestore(() => row.RowDefinitions.Remove(listRow));
        edits.Set(banks, Grid.RowProperty, 2);
        edits.Set(banks, Grid.ColumnProperty, 0);
        edits.Set(banks, Grid.ColumnSpanProperty, 2);
        edits.Set(banks, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 0));
        edits.Set(banks, FrameworkElement.MinHeightProperty, 112d);
        edits.Set(banks, FrameworkElement.MaxHeightProperty, Math.Clamp(SystemParameters.WorkArea.Height - 265, 112, 340));
        edits.Set(banks, ItemsControl.ItemTemplateProperty, theme.DialogDataTemplate("AudioBankRow"));
        List(banks, theme.DialogTemplate("SettingsNavigationItem"), new Thickness(0, 1, 0, 1));

        var empty = new TextBlock
        {
            Text = AudioText("Empty"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
            IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 6, 10, 0)
        };
        empty.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        empty.Style = new Style(typeof(TextBlock))
        {
            Triggers = { new DataTrigger
            {
                Binding = new Binding("HasItems") { Source = banks }, Value = true,
                Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) }
            } }
        };
        Grid.SetRow(empty, 2);
        Grid.SetColumnSpan(empty, 2);
        edits.Add(row, empty, row.Children.Count);
    }
}
