using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using Shared.Ui.BaseDialogs;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class StandaloneDialogStyles
{
    // AE uses its shared selection dialog with this literal title for Copy Material.
    private const string CopyMaterialTitle = "Select mesh to copy material from";

    private void ToolAction(Button button, double height = 26, bool primary = false)
    {
        CompactAction(button, primary);
        edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
        edits.Set(button, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center);
        edits.Set(button, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        edits.Set(button, FrameworkElement.HeightProperty, height);
        if (primary)
            edits.Resource(button, Control.ForegroundProperty, "Appearance.CheckMark");
    }

    private void FooterButton(Button button, bool primary, Thickness margin = default)
    {
        ToolAction(button, 30, primary);
        edits.Set(button, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(button, FrameworkElement.MinWidthProperty, 104d);
        edits.Set(button, FrameworkElement.MarginProperty, margin);
        edits.Set(button, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        if (primary && string.IsNullOrEmpty(button.Name))
            edits.Set(button, FrameworkElement.NameProperty, "AppearanceDialogPrimary");
    }

    private void SpaceMappingButtons(StackPanel actions)
    {
        foreach (var row in actions.Children.OfType<Grid>())
        {
            edits.Set(row, FrameworkElement.MarginProperty, new Thickness(-3, row == actions.Children[0] ? 0 : 6, -3, 0));
            foreach (var button in row.Children.OfType<Button>())
            {
                ToolAction(button);
                edits.Set(button, FrameworkElement.MarginProperty, new Thickness(3, 0, 3, 0));
            }
        }
    }

    private void FitParameters(Grid form)
    {
        // Retain the host's ShowTransformSection binding on the outer grid.
        var fields = form.Children.Cast<FrameworkElement>().ToArray();
        edits.Set(form, FrameworkElement.MarginProperty, new Thickness(0, SettingsGap, 0, 0));
        foreach (var row in form.RowDefinitions)
            edits.Set(row, RowDefinition.HeightProperty, GridLength.Auto);
        var pair = new Grid();
        pair.ColumnDefinitions.Add(new ColumnDefinition());
        pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SettingsGap) });
        pair.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumnSpan(pair, form.ColumnDefinitions.Count);
        edits.Add(form, pair, 0);
        Card(form, pair, "AppearanceFitParameters").Padding = new Thickness(10, 7, 10, 7);
        var left = Section(0);
        var right = Section(2);
        var actions = new Grid();
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetRow(actions, 3);
        Grid.SetColumnSpan(actions, 2);
        right.Children.Add(actions);

        foreach (var field in fields)
        {
            int row = Grid.GetRow(field);
            if (field is Border || Grid.GetColumn(field) == 1)
            {
                edits.Collapse(field);
                continue;
            }
            if (field is Button button)
            {
                edits.Move(form, actions, button, actions.Children.Count);
                ToolAction(button);
                edits.Set(button, Grid.RowProperty, 0);
                edits.Set(button, Grid.ColumnProperty, row == 8 ? 0 : 1);
                edits.Set(button, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                edits.Set(button, FrameworkElement.MarginProperty, row == 8 ? new Thickness(0, 0, 3, 0) : new Thickness(3, 0, 0, 0));
                continue;
            }
            var group = row < 5 ? left : right;
            edits.Move(form, group, field, group.Children.Count);
            edits.Set(field, Grid.RowProperty, row < 5 ? row - 1 : row - 6);
            edits.Set(field, Grid.ColumnProperty, field is TextBlock ? 0 : 1);
            edits.Set(field, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            edits.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 0, field is TextBlock ? 12 : 0, 0));
            if (field is TextBlock text)
            {
                Trim(text);
                edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Muted");
            }
            else if (field is not CheckBox)
                FitInput(field);
        }

        Grid Section(int column)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 4; i++)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 32 });
            Grid.SetColumn(grid, column);
            pair.Children.Add(grid);
            return grid;
        }
    }

    private void FitInput(FrameworkElement field)
    {
        edits.Set(field, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(field, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        foreach (var input in Nodes(field).OfType<TextBox>())
        {
            edits.Set(input, FrameworkElement.HeightProperty, 26d);
            edits.Set(input, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        }
    }

    private void MaterialPicker(Window window, Grid root)
    {
        edits.SubstituteBinding(window, Window.TitleProperty, LocExtension.GetText("Appearance.Dialog.CopyMaterial"));
        SelectionLayout(root, material: true);
        if (Nodes(root).OfType<ListView>().Single().View is GridView { Columns.Count: 2 } columns)
        {
            var header = new Style(typeof(GridViewColumnHeader), root.TryFindResource(typeof(GridViewColumnHeader)) as Style);
            header.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
            header.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
            edits.Set(columns.Columns[1], GridViewColumn.HeaderContainerStyleProperty, header);
            edits.Set(columns.Columns[1], GridViewColumn.HeaderTemplateProperty, theme.DialogDataTemplate("MaterialNameHeader"));
        }
    }

    private void PinLayout(Window window, DockPanel root)
    {
        edits.Set(window, Window.SizeToContentProperty, SizeToContent.Height);
        var top = root.Children.OfType<DockPanel>().Single();
        var label = top.Children.OfType<Label>().Single();
        Trim(label);
        edits.Set(label, Control.PaddingProperty, new Thickness(0));
        edits.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        var mode = top.Children.OfType<ComboBox>().Single();
        RegularOptions(mode);
        edits.Set(mode, FrameworkElement.HeightProperty, 26d);
        var apply = root.Children.OfType<Button>().Single();
        FooterButton(apply, true, new Thickness(0, SettingsGap, 0, 0));
        edits.Set(apply, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        var source = root.Children.OfType<ContentControl>().Single(item => item.GetType() == typeof(ContentControl));
        var sections = new HashSet<GroupBox>();
        Adapt(root.Children.OfType<GroupBox>().Single());
        // Changing Pin / SkinWrap replaces the native source group via a style trigger.
        var content = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(ContentControl));
        content.AddValueChanged(source, AdaptSource);
        edits.OnRestore(() => content.RemoveValueChanged(source, AdaptSource));
        AdaptSource(null, EventArgs.Empty);

        void AdaptSource(object? sender, EventArgs args)
        {
            if (source.Content is GroupBox box)
                Adapt(box);
        }

        void Adapt(GroupBox box)
        {
            if (!sections.Add(box) || box.Content is not Grid grid)
                return;
            edits.OverrideResourceValue(box, Control.TemplateProperty, theme.DialogTemplate("KitbashToolGroup"));
            edits.Set(box, FrameworkElement.MarginProperty, new Thickness(0, SettingsGap, 0, 0));
            edits.Set(box, Control.FontWeightProperty, FontWeights.Normal);
            if (box.Header is string title)
                edits.Set(box, HeaderedContentControl.HeaderProperty, Caption(title));
            foreach (var list in grid.Children.OfType<ListView>().ToArray())
            {
                List(list);
                var well = Card(grid, list, "AppearanceDialogListWell");
                well.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
                well.Padding = new Thickness(3);
            }
            foreach (var field in grid.Children.OfType<TextBox>())
            {
                FitInput(field);
                edits.Set(field, FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));
                edits.Resource(field, Control.BackgroundProperty, "Appearance.Surface.Panel");
            }
            foreach (var caption in grid.Children.OfType<Label>())
            {
                Trim(caption);
                edits.Set(caption, Control.PaddingProperty, new Thickness(0));
                edits.Set(caption, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            }
            var buttons = grid.Children.OfType<Button>().ToArray();
            foreach (var button in buttons)
            {
                ToolAction(button);
                if (buttons.Length == 1)
                {
                    edits.Set(button, Grid.ColumnProperty, 0);
                    edits.Set(button, Grid.ColumnSpanProperty, 2);
                }
                edits.Set(button, FrameworkElement.MarginProperty, buttons.Length == 1 ? new Thickness(0, 8, 0, 0) :
                    Grid.GetColumn(button) == 0 ? new Thickness(0, 8, 3, 0) : new Thickness(3, 8, 0, 0));
            }
        }
    }

    private void PhotoLayout(Window window, Panel root)
    {
        var body = root.Children.OfType<DockPanel>().Single();
        var children = body.Children.Cast<FrameworkElement>().ToArray();
        var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, SettingsGap, 0, 0) };
        var section = new StackPanel();
        foreach (var child in children)
        {
            if (child is DockPanel heading)
            {
                section = new StackPanel();
                edits.Add(body, section, body.Children.Count);
                var card = Card(body, section, "AppearancePhotoSection");
                DockPanel.SetDock(card, Dock.Top);
                card.Padding = new Thickness(10);
                card.Margin = new Thickness(0, child == children[0] ? 0 : SettingsGap, 0, 0);
                edits.Move(body, section, heading, 0);
                edits.OverrideResourceValue(heading, Panel.BackgroundProperty, Brushes.Transparent);
                edits.Collapse(heading.Children.OfType<Separator>().Single());
                var title = heading.Children.OfType<Label>().Single();
                edits.Resource(title, Control.FontSizeProperty, "Appearance.TextSize");
                edits.Set(title, Control.PaddingProperty, new Thickness(0));
                edits.Set(title, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
            }
            else if (child is AeAttribute field)
            {
                edits.Move(body, section, field, section.Children.Count);
                PhotoField(field);
            }
            else if (child is Button button)
            {
                if (Command(button) == "RefreshCameraValuesCommand")
                {
                    edits.Move(body, section, button, section.Children.Count);
                    ToolAction(button);
                    edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
                    continue;
                }
                var primary = Command(button) == "TakeScreenshotCommand";
                edits.Move(body, footer, button, 0);
                edits.Set(button, DockPanel.DockProperty, primary ? Dock.Right : Dock.Left);
                FooterButton(button, primary, primary ? default : new Thickness(0, 0, 8, 0));
            }
        }
        DockPanel.SetDock(footer, Dock.Top);
        edits.Add(body, footer, body.Children.Count);

        // Keep AE's caption, hit testing and automatic sizing without adding a second
        // system frame to this fixed-size window.
        if (window.Template?.FindName("titlebar", window) is FrameworkElement titlebar &&
            WindowChrome.GetWindowChrome(window) is { } chrome)
        {
            edits.Set(window, WindowChrome.WindowChromeProperty, chrome);
            edits.Set(titlebar, UIElement.VisibilityProperty, Visibility.Visible);
            edits.Set(window, Window.WindowStyleProperty, WindowStyle.None);
        }
    }

    private void PhotoField(AeAttribute field)
    {
        edits.Set(field, AeAttribute.LabelWidthProperty, 144d);
        edits.Set(field, FrameworkElement.MarginProperty, new Thickness(0, FieldGap, 0, 0));
        var row = (DockPanel)field.Content;
        edits.Set(row, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Collapse(row.Children.OfType<Image>().Single());
        var text = (TextBlock)field.FindName("Text");
        edits.Collapse(row.Children.OfType<TextBlock>().Single(label => label != text));
        edits.Set(text, FrameworkElement.HeightProperty, double.NaN);
        edits.Resource(text, TextBlock.FontSizeProperty, "Appearance.TextSize");
        edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Muted");
        if (field.InnerContent is FrameworkElement value)
        {
            edits.Set(value, FrameworkElement.MarginProperty, new Thickness(0));
            FitInput(value);
            if (value is TextBox scalar)
                edits.Set(scalar, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
            foreach (var vector in Nodes(value).OfType<UserControl>().Where(c => c.GetType().Name == "Vector3View"))
                edits.Set(vector, FrameworkElement.MarginProperty, new Thickness(0));
        }
    }
}
