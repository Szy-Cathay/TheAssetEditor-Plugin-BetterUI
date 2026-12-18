using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Shared.Ui.Common.Behaviors;

namespace Editors.Appearance.Compatibility;

internal sealed class StandaloneDialogStyles(ThemeStyles theme, LayoutEdits edits)
{
    private const string Settings = "AssetEditor.Views.Settings.SettingsWindow";
    private const string About = "AssetEditor.Views.About.AboutWindow";
    private const string Save = "Editors.KitbasherEditor.ChildEditors.SaveDialog.SaveDialogWindow";
    private const string Import = "Editors.Shared.Core.ImportExport.Importing.ImportWindow";
    private const string Export = "Editors.Shared.Core.ImportExport.Exporting.ExportWindow";
    private const string MeshFitter = "Editors.KitbasherEditor.ChildEditors.MeshFitter.MeshFitterWindow";
    private const string Rerig = "Editors.KitbasherEditor.ChildEditors.ReRiggingTool.ReRiggingWindow";
    private const string RetargetMapping = "Editors.AnimatioReTarget.Editor.BoneHandling.Presentation.BoneMappingWindow";
    private const string PackBrowser = "Shared.Ui.BaseDialogs.StandardDialog.PackFile.PackFileBrowserWindow";
    private const string SavePack = "Shared.Ui.BaseDialogs.StandardDialog.PackFile.SavePackFileWindow";
    private const string NewPack = "Shared.Ui.BaseDialogs.NewPackFileWindow";
    private const string TextInput = "Shared.Ui.BaseDialogs.TextInputWindow";
    private const string Selection = "Shared.Ui.BaseDialogs.SelectionListDialog.SelectionListWindow";
    private const string Photo = "Editors.KitbasherEditor.ChildEditors.PhotoStudio.PhotoStudioWindow";
    private const string Pin = "Editors.KitbasherEditor.ChildEditors.PinTool.Presentation.PinToolWindow";
    private const string Render = "Editors.Shared.Core.Common.RenderSettingsDialog.RenderSettingsWindow";
    private const string NewMetadata = "Editors.AnimationMeta.Presentation.View.NewMetaDataEntryWindow";

    public bool Apply(Window window)
    {
        if (window.Content is not Panel root)
            return false;

        switch (window.GetType().FullName)
        {
            case Settings: SettingsLayout((Grid)root); break;
            case About: AboutLayout(root); break;
            case Save: SaveLayout((Grid)root); break;
            case Import: TransferLayout((Grid)root, import: true); break;
            case Export: TransferLayout((Grid)root, import: false); break;
            case MeshFitter or Rerig or RetargetMapping: BoneDialog(root); break;
            case PackBrowser or SavePack: PackLayout((Grid)root); break;
            case TextInput: TextLayout(window, (Grid)root); break;
            case NewPack: NewPackLayout((Grid)root); break;
            case Selection: SelectionLayout((Grid)root); break;
            case Photo or Pin or Render or NewMetadata: CommonLayout(root, window.GetType().FullName!); break;
            default: return false;
        }

        edits.Set(root, FrameworkElement.MarginProperty, new Thickness(14));
        edits.Set(root, FrameworkElement.NameProperty, "AppearanceDialogClient");
        return true;
    }

    private void SettingsLayout(Grid root)
    {
        var tabs = (TabControl)root.Children.OfType<UserControl>().Single().Content;
        var pages = tabs.Items.OfType<TabItem>().ToArray();
        SettingsTabs(tabs);

        var scroll = (ScrollViewer)pages[0].Content;
        Scroll(scroll, new Thickness(0, 3, 12, 0));
        var general = (Grid)scroll.Content;
        edits.Set(general, FrameworkElement.MarginProperty, new Thickness(0));
        foreach (var section in general.Children.OfType<Grid>().ToArray())
        {
            var heading = section.Children.OfType<TextBlock>().First();
            var card = Card(general, section, "AppearanceSettingsSection");
            card.Padding = new Thickness(10, 0, 10, 7);
            card.Margin = new Thickness(0, 0, 0, 7);
            edits.Set(heading, Grid.ColumnSpanProperty, Math.Max(section.ColumnDefinitions.Count, 1));
            edits.Set(heading, FrameworkElement.MarginProperty, new Thickness(4, 0, 4, 0));
            edits.Set(heading, FrameworkElement.HeightProperty, 28d);
            edits.Set(heading, TextBlock.PaddingProperty, new Thickness(0, 6, 0, 0));
            edits.Set(heading, TextBlock.FontSizeProperty, 12d);
            edits.Set(heading, TextBlock.FontWeightProperty, FontWeights.SemiBold);
            foreach (var separator in section.Children.OfType<Separator>())
                edits.Collapse(separator);
            foreach (var input in section.Children.OfType<CheckBox>())
            {
                edits.Set(input, FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 5));
                var label = section.Children.OfType<TextBlock>().FirstOrDefault(text => Grid.GetRow(text) == Grid.GetRow(input));
                if (label != null)
                    edits.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            }
        }

        // Host versions can add actions beside Save and move Plugins between other tabs.
        if (root.Children.OfType<Button>().FirstOrDefault(button => Command(button) == "SaveCommand") is { } save)
            Primary(save);
        foreach (var page in pages.Select(tab => tab.Content).OfType<Grid>())
            PluginLayout(page);
    }

    private void SettingsTabs(TabControl tabs)
    {
        edits.OverrideResourceValue(tabs, Control.TemplateProperty, theme.AnimationTemplate("InspectorContentTabs"));
        edits.OverrideResourceValue(tabs, ItemsControl.ItemsPanelProperty, theme.AnimationItemsPanel("InspectorTabPanel"));
        edits.Set(tabs, FrameworkElement.MarginProperty, new Thickness(0));
        foreach (var tab in tabs.Items.OfType<TabItem>())
            edits.OverrideResourceValue(tab, FrameworkElement.StyleProperty, theme.KitbashTabStyle);
    }

    private void PluginLayout(Grid plugins)
    {
        if (BindingOperations.GetBinding(plugins, FrameworkElement.DataContextProperty)?.Path.Path == "PluginList")
        {
            PluginTable(plugins, "AppearanceSettingsPluginList");
            return;
        }

        var tabs = plugins.Children.OfType<TabControl>().FirstOrDefault();
        if (tabs?.Items is not [TabItem, TabItem])
            return;

        var installed = PluginPage(tabs, "PluginList");
        var browse = PluginPage(tabs, "PluginBrowser");
        if (installed == null || browse == null)
            return;

        SettingsTabs(tabs);
        edits.Set(plugins, FrameworkElement.MarginProperty, new Thickness(0));
        if (plugins.Children.OfType<TextBlock>().FirstOrDefault() is { } accessNote)
            PluginNotice(accessNote, "Appearance.Muted", new Thickness(2, 4, 2, 9));
        PluginTable(installed, "AppearanceSettingsInstalledList");
        PluginTable(browse, "AppearanceSettingsBrowseList");
        if (BoundText(installed, "HasChanges", UIElement.VisibilityProperty) is { } restart)
            PluginNotice(restart, "Appearance.Muted", new Thickness(2, 0, 2, 5));
        if (BoundText(browse, "Message", TextBlock.TextProperty) is { } message)
            PluginNotice(message, "Appearance.Text", new Thickness(2, 0, 2, 5));
        if (browse.Children.OfType<DockPanel>().FirstOrDefault() is { } toolbar)
            PluginToolbar(toolbar);
        if (plugins.Children.OfType<StackPanel>().FirstOrDefault(panel =>
            BindingOperations.GetBinding(panel, FrameworkElement.DataContextProperty)?.Path.Path == "PluginChanges") is { } changes)
            PluginChanges(changes);
    }

    private static Grid? PluginPage(TabControl tabs, string binding) =>
        tabs.Items.OfType<TabItem>().Select(tab => tab.Content).OfType<Grid>().FirstOrDefault(page =>
            BindingOperations.GetBinding(page, FrameworkElement.DataContextProperty)?.Path.Path == binding);

    private static TextBlock? BoundText(Panel panel, string path, DependencyProperty property) =>
        panel.Children.OfType<TextBlock>().FirstOrDefault(text => BindingOperations.GetBinding(text, property)?.Path.Path == path);

    private void PluginTable(Grid page, string cardName)
    {
        var table = page.Children.OfType<DataGrid>().FirstOrDefault(grid =>
            BindingOperations.GetBinding(grid, ItemsControl.ItemsSourceProperty)?.Path.Path == "Plugins");
        if (table == null)
            return;

        var details = page.Children.OfType<Border>().FirstOrDefault(border =>
            Grid.GetRow(border) == Grid.GetRow(table) && Grid.GetColumn(border) > Grid.GetColumn(table) && border.Child is ScrollViewer);
        var tableCard = Card(page, table, cardName);
        tableCard.Margin = new Thickness(0, 3, 7, 6);
        edits.Set(table, FrameworkElement.MarginProperty, new Thickness(0));
        Table(table);

        if (details?.Child is not ScrollViewer scroll)
            return;
        edits.Set(details, Border.CornerRadiusProperty, new CornerRadius(8));
        edits.OverrideResourceValue(details, Border.BorderBrushProperty, Brushes.Transparent);
        edits.Set(details, Border.BorderThicknessProperty, new Thickness(0));
        edits.Set(details, FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 6));
        edits.Resource(details, Border.BackgroundProperty, "Appearance.Surface.Card");
        Scroll(scroll, new Thickness(3, 2, 10, 2));
        if (scroll.Content is not StackPanel body)
            return;
        if (BoundText(body, "Note", TextBlock.TextProperty) is { } note)
            PluginNotice(note, "Appearance.Muted", new Thickness(0, 4, 0, 0));
        foreach (var button in body.Children.OfType<WrapPanel>().SelectMany(actions => actions.Children.OfType<Button>()))
        {
            CompactAction(button, primary: Command(button) == "DataContext.InstallCommand");
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0, 0, 5, 4));
        }
    }

    private void PluginToolbar(DockPanel toolbar)
    {
        edits.Set(toolbar, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 5));
        foreach (var button in toolbar.Children.OfType<Button>())
            CompactAction(button);
        if (toolbar.Children.OfType<TextBox>().FirstOrDefault() is { } search)
        {
            edits.OverrideResourceValue(search, Control.TemplateProperty, theme.Template("TextChrome"));
            edits.Resource(search, Control.BackgroundProperty, "Appearance.Surface.Control");
            edits.Resource(search, Control.PaddingProperty, "Appearance.InputPadding");
            edits.Resource(search, FrameworkElement.MinHeightProperty, "Appearance.ControlHeight");
        }
    }

    private void PluginChanges(StackPanel changes)
    {
        edits.Set(changes, FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0));
        if (BoundText(changes, "Failures", TextBlock.TextProperty) is { } failures)
            PluginNotice(failures, "Appearance.Danger", new Thickness(0, 0, 0, 5));
        if (changes.Children.OfType<StackPanel>().FirstOrDefault() is not { } pending)
            return;
        if (pending.Children.OfType<TextBlock>().FirstOrDefault() is { } title)
            edits.Set(title, TextBlock.FontWeightProperty, FontWeights.SemiBold);
        if (pending.Children.OfType<ScrollViewer>().FirstOrDefault() is { } scroll)
            Scroll(scroll, new Thickness(0, 0, 12, 0));
    }

    private void PluginNotice(TextBlock text, string resource, Thickness margin)
    {
        edits.Resource(text, TextBlock.ForegroundProperty, resource);
        edits.Set(text, FrameworkElement.MarginProperty, margin);
    }

    private void AboutLayout(Panel root)
    {
        foreach (var button in root.Children.OfType<StackPanel>().SelectMany(row => row.Children.OfType<Button>()))
        {
            // Let the themed metrics size the native actions when the user increases the text scale.
            edits.Set(button, FrameworkElement.HeightProperty, double.NaN);
            CompactAction(button, button.IsDefault);
        }
    }

    private void CompactAction(Button button, bool primary = false)
    {
        edits.OverrideResourceValue(button, Control.TemplateProperty,
            primary ? theme.AnimationTemplate("PrimaryAction") : theme.Template("ButtonChrome"));
        edits.Resource(button, Control.BackgroundProperty, primary ? "Appearance.Focus" : "Appearance.Surface.Control");
        edits.Set(button, Control.BorderThicknessProperty, new Thickness(0));
        edits.Set(button, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
        edits.Resource(button, Control.PaddingProperty, "Appearance.ButtonPadding");
        edits.Resource(button, FrameworkElement.MinHeightProperty, "Appearance.ControlHeight");
    }

    private void SaveLayout(Grid root)
    {
        var area = root.Children.OfType<DockPanel>().Single();
        var fields = area.Children.OfType<Grid>().Single();
        foreach (var label in Nodes(area).OfType<Label>())
            Trim(label);
        Card(area, fields, "AppearanceSaveFields").Padding = new Thickness(10, 7, 10, 7);
        var locationRow = fields.Children.OfType<DockPanel>().Single();
        edits.Set(locationRow.Children.OfType<TextBox>().Single(), FrameworkElement.MinWidthProperty, 330d);
        foreach (var combo in fields.Children.OfType<ComboBox>())
            edits.Set(combo, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);

        var info = area.Children.OfType<DockPanel>().Single();
        var heading = area.Children.OfType<Label>().Single();
        var card = Card(area, info, "AppearanceSaveLodCard");
        card.Padding = new Thickness(8);
        edits.Set(info, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(heading, Control.FontWeightProperty, FontWeights.SemiBold);
        edits.Set(heading, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 2));
        var table = Nodes(info).OfType<DataGrid>().Single();
        Table(table);
        edits.Set(table, FrameworkElement.MaxHeightProperty, 250d);

        var options = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 1),
        };
        DockPanel.SetDock(options, Dock.Bottom);
        var buttons = area.Children.OfType<StackPanel>().Single();
        edits.Add(area, options, area.Children.IndexOf(buttons) + 1);
        foreach (var check in area.Children.OfType<CheckBox>().Reverse().ToArray())
        {
            edits.Move(area, options, check, options.Children.Count);
            edits.OverrideResourceValue(check, FrameworkElement.FlowDirectionProperty, FlowDirection.LeftToRight);
            edits.Set(check, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
        }
        Primary(buttons.Children.OfType<Button>().Last());
    }

    private void TransferLayout(Grid root, bool import)
    {
        for (var row = 0; row < 2; row++)
            edits.Set(root.RowDefinitions[row], RowDefinition.HeightProperty, GridLength.Auto);
        foreach (var label in root.Children.OfType<TextBlock>())
        {
            if (label.Text.Trim() is ":" or "：")
                edits.Collapse(label);
            else
            {
                Trim(label);
                edits.Set(label, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                edits.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 5));
            }
        }
        foreach (var input in root.Children.OfType<Control>().Where(control => control is TextBox or ComboBox))
        {
            edits.Set(input, FrameworkElement.MinHeightProperty, 27d);
            edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 5));
        }

        var action = root.Children.OfType<Button>().Last();
        edits.Set(root.RowDefinitions[Grid.GetRow(action)], RowDefinition.HeightProperty, GridLength.Auto);
        Primary(action);
        if (import)
        {
            var settings = root.Children.OfType<Expander>().Single();
            if (settings.Header is string title)
                edits.Set(settings, HeaderedContentControl.HeaderProperty, Caption(title));
            edits.Set(settings, Grid.ColumnProperty, 0);
            edits.Set(settings, Grid.ColumnSpanProperty, 4);
            edits.Set(settings, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 5));
            edits.OverrideResourceValue(settings, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
            var body = (Border)settings.Content;
            edits.OverrideResourceValue(body, Border.BackgroundProperty, Brushes.Transparent);
            edits.OverrideResourceValue(body, Border.BorderThicknessProperty, new Thickness(0));
            edits.Set(body, FrameworkElement.MarginProperty, new Thickness(0));
        }
        else
        {
            var options = root.Children.OfType<ContentControl>().Single(control => control.GetType() == typeof(ContentControl));
            var card = Card(root, options, "AppearanceExportOptions");
            card.Margin = new Thickness(0, 4, 0, 6);
            card.Padding = new Thickness(8);
            Grid.SetColumn(card, 0);
            Grid.SetColumnSpan(card, 4);
        }
    }

    private void BoneDialog(Panel root)
    {
        var mapping = Nodes(root).OfType<UserControl>().Single(view =>
            view.GetType().FullName == "Editors.Shared.Core.Editors.BoneMapping.View.BoneMappingView");
        var native = (Grid)mapping.Content;
        edits.Set(native.ColumnDefinitions[1], ColumnDefinition.WidthProperty, new GridLength(8));
        foreach (var side in native.Children.OfType<Grid>().Where(grid => grid.Children.OfType<TreeView>().Any()).ToArray())
        {
            Card(native, side, "AppearanceBoneTreeCard");
            var heading = side.Children.OfType<StackPanel>().First();
            var bar = edits.Gate(side, heading);
            bar.Name = "AppearanceBoneTreeHeading";
            bar.Height = 28;
            bar.Padding = new Thickness(9, 0, 8, 0);
            bar.BorderThickness = new Thickness(0, 0, 0, 1);
            bar.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
            Grid.SetColumnSpan(bar, side.ColumnDefinitions.Count);
            edits.Set(heading, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            foreach (var text in heading.Children.OfType<TextBlock>())
            {
                if (!BindingOperations.IsDataBound(text, TextBlock.TextProperty))
                    edits.Set(text, TextBlock.TextProperty, Caption(text.Text).TrimEnd('-', '–', '—').TrimEnd() + "  ");
                edits.OverrideResourceValue(text, TextBlock.TextDecorationsProperty, new TextDecorationCollection());
                edits.Set(text, TextBlock.FontSizeProperty, 12d);
                edits.Set(text, TextBlock.FontWeightProperty, FontWeights.SemiBold);
            }
            var search = side.Children.OfType<TextBox>().Single();
            edits.OverrideResourceValue(search, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
            edits.OverrideResourceValue(search, Control.BorderBrushProperty, Brushes.Transparent);
            edits.Set(search, FrameworkElement.MarginProperty, new Thickness(8, 7, 3, 4));
            edits.Set(search, FrameworkElement.MinHeightProperty, 25d);
            var clear = side.Children.OfType<Button>().Single();
            edits.Set(clear, FrameworkElement.MarginProperty, new Thickness(0, 7, 8, 4));
            foreach (var check in side.Children.OfType<CheckBox>())
                edits.Set(check, FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 4));
            var tree = side.Children.OfType<TreeView>().Single();
            List(tree);
            if (BindingOperations.GetBinding(tree, ItemsControl.ItemsSourceProperty)?.Path.Path == "MeshBones.Values")
                edits.OverrideResourceValue(tree, ItemsControl.ItemTemplateProperty, theme.DialogDataTemplate("DialogMeshBone"));
            edits.Set(tree, FrameworkElement.MarginProperty, new Thickness(5, 0, 5, 5));
            foreach (var actions in side.Children.OfType<StackPanel>().Where(panel => panel != heading))
            {
                edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(8, 2, 8, 8));
                foreach (var button in Nodes(actions).OfType<Button>())
                    edits.Set(button, FrameworkElement.MinHeightProperty, 26d);
            }
        }

        var barPanel = root.Children.OfType<DockPanel>().Single();
        edits.Set(barPanel, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 0));
        var buttons = barPanel.Children.OfType<Button>().ToArray();
        var confirm = buttons[0];
        if (buttons.Length == 3)
        {
            Primary(buttons[1]);
            // Apply may be collapsed at construction depending on the caller.
            Primary(confirm);
        }
        else
            Primary(confirm);
        foreach (var cancel in buttons.Where(button => button != confirm && (buttons.Length == 2 || button == buttons[2])))
            edits.Set(cancel, FrameworkElement.WidthProperty, 76d);
    }

    private void PackLayout(Grid root)
    {
        var browser = root.Children.OfType<UserControl>().Single();
        var card = Card(root, browser, "AppearancePackBrowserWell");
        card.Padding = new Thickness(7);
        foreach (var tree in Nodes(browser).OfType<TreeView>())
            List(tree);
        Primary(root.Children.OfType<Button>().Single());
        foreach (var input in root.Children.OfType<TextBox>())
        {
            edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 8, 8, 0));
            edits.Set(input, FrameworkElement.MinHeightProperty, 28d);
        }
    }

    private void TextLayout(Window window, Grid root)
    {
        edits.Set(window, FrameworkElement.WidthProperty, Math.Max(window.Width, 340));
        edits.OverrideResourceValue(window, Window.SizeToContentProperty, SizeToContent.Height);
        var input = root.Children.OfType<TextBox>().Single();
        edits.Set(input, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(input, FrameworkElement.MinHeightProperty, 27d);
        edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        var card = Card(root, input, "AppearanceTextInputWell");
        card.BorderThickness = new Thickness(0);
        var buttons = root.Children.OfType<Button>().ToArray();
        Primary(buttons[0], HorizontalAlignment.Left);
        edits.Set(buttons[1], FrameworkElement.HeightProperty, 30d);
        // The buttons share a Grid row. Keep both available at the original corners.
        edits.Set(buttons[1], FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
    }

    private void NewPackLayout(Grid root)
    {
        var actions = root.Children.OfType<StackPanel>().Single();
        Primary(actions.Children.OfType<Button>().First());
        foreach (var input in root.Children.OfType<TextBox>())
            edits.Set(input, FrameworkElement.HeightProperty, 27d);
    }

    private void SelectionLayout(Grid root)
    {
        var selection = root.Children.OfType<UserControl>().Single();
        Card(root, selection, "AppearanceSelectionWell").Padding = new Thickness(4);
        foreach (var list in Nodes(selection).OfType<ListView>())
            List(list);
        var actions = root.Children.OfType<DockPanel>().Single();
        edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
        Primary(actions.Children.OfType<Button>().Last());
        foreach (var input in Nodes(actions).OfType<TextBox>())
        {
            edits.Set(input, FrameworkElement.HeightProperty, 27d);
            edits.OverrideResourceValue(input, Control.TemplateProperty, theme.Template("AnimationFilterChrome"));
            edits.Bind(input, FrameworkElement.TagProperty, new Binding
            {
                RelativeSource = RelativeSource.Self,
                Path = new PropertyPath("(0)", TextBoxExtensions.WatermarkProperty),
            });
        }
    }

    private void CommonLayout(Panel root, string type)
    {
        foreach (var list in Nodes(root).OfType<ListBox>().ToArray())
        {
            if (list.Parent is Panel parent)
                Card(parent, list, "AppearanceDialogListWell").Padding = new Thickness(4);
            List(list);
        }

        if (type == Photo)
        {
            var body = root.Children.OfType<DockPanel>().Single();
            Card(root, body, "AppearancePhotoForm").Padding = new Thickness(8);
            Primary(body.Children.OfType<Button>().Single(button => Command(button) == "TakeScreenshotCommand"));
        }
        else if (type == Pin)
            Primary(root.Children.OfType<Button>().Single());
        else if (type == Render)
        {
            // Leave live colour pickers attached so changing the appearance cannot reinitialize them.
            foreach (var attribute in root.Children.OfType<global::Shared.Ui.BaseDialogs.AeAttribute>())
            {
                edits.Resource(attribute, Control.BackgroundProperty, "Appearance.Surface.Card");
                edits.Set(attribute, Control.PaddingProperty, new Thickness(8, 3, 8, 3));
                edits.Set(attribute, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
            }
        }
    }

    private Border Card(Panel parent, FrameworkElement child, string name)
    {
        var card = edits.Gate(parent, child);
        card.Name = name;
        card.CornerRadius = new CornerRadius(8);
        card.BorderThickness = new Thickness(1);
        card.SnapsToDevicePixels = true;
        card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Card");
        card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
        return card;
    }

    private void Primary(Button button, HorizontalAlignment alignment = HorizontalAlignment.Right)
    {
        new AnimationEditorForms(theme, edits).Primary(button, 30);
        edits.OverrideResourceValue(button, Control.TemplateProperty, theme.AnimationTemplate("PrimaryAction"));
        edits.Set(button, FrameworkElement.HeightProperty, 30d);
        edits.Set(button, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(button, FrameworkElement.MinWidthProperty, 104d);
        edits.Set(button, FrameworkElement.HorizontalAlignmentProperty, alignment);
        edits.Set(button, FrameworkElement.MarginProperty, new Thickness(6, 8, 0, 0));
        if (string.IsNullOrEmpty(button.Name))
            edits.Set(button, FrameworkElement.NameProperty, "AppearanceDialogPrimary");
    }

    private void Scroll(ScrollViewer scroll, Thickness padding)
    {
        edits.OverrideResourceValue(scroll, Control.TemplateProperty, theme.VisualTemplate("VisualScroll"));
        edits.Set(scroll, Control.PaddingProperty, padding);
        edits.Set(scroll, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
    }

    private void Table(DataGrid table)
    {
        edits.OverrideResourceValue(table, Control.BackgroundProperty, Brushes.Transparent);
        edits.OverrideResourceValue(table, Control.BorderThicknessProperty, new Thickness(0));
        edits.Set(table, DataGrid.GridLinesVisibilityProperty, DataGridGridLinesVisibility.None);
        var rows = new Style(typeof(DataGridRow), table.RowStyle ?? table.TryFindResource(typeof(DataGridRow)) as Style);
        rows.Setters.Add(new Setter(Control.TemplateProperty, theme.DocumentTemplate("DocumentTableRow")));
        rows.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        rows.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
        edits.OverrideResourceValue(table, DataGrid.RowStyleProperty, rows);
        var cells = new Style(typeof(DataGridCell), table.CellStyle ?? table.TryFindResource(typeof(DataGridCell)) as Style);
        cells.Setters.Add(new Setter(Control.TemplateProperty, theme.DocumentTemplate("DocumentTableCell")));
        cells.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
        edits.OverrideResourceValue(table, DataGrid.CellStyleProperty, cells);
        foreach (var column in table.Columns.OfType<DataGridCheckBoxColumn>())
        {
            ApplyCheckStyle(column, DataGridBoundColumn.ElementStyleProperty, column.ElementStyle);
            ApplyCheckStyle(column, DataGridBoundColumn.EditingElementStyleProperty, column.EditingElementStyle);
        }

        void ApplyCheckStyle(DataGridCheckBoxColumn column, DependencyProperty property, Style original)
        {
            var style = new Style(typeof(CheckBox), original);
            style.Setters.Add(new Setter(Control.TemplateProperty, theme.Template("CheckChrome")));
            style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            edits.OverrideResourceValue(column, property, style);
        }
    }

    private void List(ItemsControl items)
    {
        var tree = items is TreeView;
        var columns = items is ListView { View: GridView };
        var type = tree ? typeof(TreeViewItem) : items is ListView ? typeof(ListViewItem) : typeof(ListBoxItem);
        var rows = new Style(type, items.ItemContainerStyle ?? items.TryFindResource(type) as Style);
        if (!columns)
            rows.Setters.Add(new Setter(Control.TemplateProperty, theme.VisualTemplate(tree ? "VisualTreeItem" : "VisualListItem")));
        rows.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        rows.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Appearance.Text")));
        rows.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        rows.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
        rows.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 24d));
        if (tree)
            rows.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(7, 2, 5, 2)));
        edits.OverrideResourceValue(items, ItemsControl.ItemContainerStyleProperty, rows);
        edits.OverrideResourceValue(items, Control.BackgroundProperty, Brushes.Transparent);
        edits.OverrideResourceValue(items, Control.BorderThicknessProperty, new Thickness(0));
        if (!columns)
            edits.OverrideResourceValue(items, Control.TemplateProperty, theme.VisualTemplate(tree ? "VisualTree" : "VisualList"));
    }

    private void Trim(Label label)
    {
        if (label.Content is string caption)
            edits.Set(label, ContentControl.ContentProperty, Caption(caption));
    }

    private void Trim(TextBlock text)
    {
        if (!BindingOperations.IsDataBound(text, TextBlock.TextProperty))
            edits.Set(text, TextBlock.TextProperty, Caption(text.Text));
    }

    private static string Caption(string text) => text.TrimEnd().TrimEnd(':', '：').TrimEnd();

    private static string? Command(Button button) => BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path;

    private static IEnumerable<FrameworkElement> Nodes(DependencyObject root) => AnimationEditorForms.Nodes(root);
}
