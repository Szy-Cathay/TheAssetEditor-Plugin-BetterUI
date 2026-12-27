using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Editors.Appearance.Theme;
using Shared.Ui.BaseDialogs.PackFileTree;
using Shared.Ui.Common.Behaviors;

namespace Editors.Appearance.Compatibility;

internal sealed partial class StandaloneDialogStyles(ThemeStyles theme, LayoutEdits edits)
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
        if (window.Content is UserControl details && details.GetType().FullName == "TextureEditor.Views.TextureInformationView")
            return TextureDetails(window, details);
        if (window.Content is not Panel root)
            return false;

        switch (window.GetType().FullName)
        {
            case "Editors.CampaignAnimationSetEditor.Views.OpenCampaignBinWindow":
            case "Editors.CampaignAnimationSetEditor.Views.BattleFragmentPickerWindow":
                CampaignPicker(window, (Grid)root);
                break;
            case "Editors.CampaignAnimationSetEditor.Views.AddStatusWindow":
            case "Editors.CampaignAnimationSetEditor.Views.SaveCampaignBinAsWindow":
                CampaignEntry(window, (Grid)root);
                break;
            case "Editors.AnimatioReTarget.Editor.Saving.SaveWindow":
                RetargetSave(window, (StackPanel)root);
                break;
            case "Editors.KitbasherEditor.ChildEditors.VertexDebugger.VertexDebuggerWindow":
                VertexDebugger(window, (Grid)root);
                break;
            case "Shared.Ui.BaseDialogs.ErrorListDialog.ErrorListWindow":
                ErrorReport(window, (Grid)root);
                break;
            case "Shared.Ui.BaseDialogs.StandardDialog.ExceptionHandling.CustomExceptionWindow":
                ExceptionDetails(window, (DockPanel)root);
                break;
            case "Shared.Ui.BaseDialogs.StandardDialog.LongRunningTask.LongRunningTaskWindow":
                TaskProgress((StackPanel)root);
                break;
            case "AssetEditor.Views.Updater.UpdaterWindow":
                UpdateNotes(window, (Grid)root);
                break;
            case Settings: SettingsLayout(window, (Grid)root); break;
            case About: AboutLayout(root); break;
            case Save: SaveLayout((Grid)root); break;
            case Import: TransferLayout((Grid)root, import: true); break;
            case Export: TransferLayout((Grid)root, import: false); break;
            case MeshFitter:
                // Leave space for the transforms without reducing the source tree to a few rows.
                var area = SystemParameters.WorkArea;
                var available = area.Contains(window.Left, window.Top) ? area.Bottom - window.Top : area.Height;
                if (window.Height == 500 && available > 520)
                    edits.Set(window, FrameworkElement.HeightProperty, Math.Min(620, available - 20));
                BoneDialog(root, kitbash: true);
                break;
            case Rerig: BoneDialog(root, kitbash: true); break;
            case RetargetMapping: BoneDialog(root, kitbash: false); break;
            case PackBrowser or SavePack: PackLayout((Grid)root); break;
            case TextInput: TextLayout(window, (Grid)root); break;
            case "Shared.Ui.BaseDialogs.ToolSelector.ToolSelectorWindow" when root is DockPanel picker:
                ToolSelector(picker);
                break;
            case NewPack: NewPackLayout((Grid)root); break;
            case Selection when window.Title == CopyMaterialTitle: MaterialPicker(window, (Grid)root); break;
            case Selection: SelectionLayout((Grid)root); break;
            case Photo: PhotoLayout(window, root); break;
            case Pin: PinLayout(window, (DockPanel)root); break;
            case "Editors.MusicProjectEditor.Views.AddCultureWizardWindow": MusicCulture(window, (Grid)root); break;
            case "Editors.Audio.AudioEditor.Presentation.NewAudioProject.NewAudioProjectWindow":
                AudioDialog(window, (Grid)root, "Create", ["Name", "PackFolder", "Language"]);
                break;
            case "Editors.Audio.AudioProjectConverter.AudioProjectConverterWindow":
                AudioDialog(window, (Grid)root, "Convert", ["Name", "PackFolder", "Actor", "Wem", "Bnk", "Wwise", "Xml"]);
                break;
            case "Editors.Audio.AudioProjectMerger.AudioProjectMergerWindow":
                AudioDialog(window, (Grid)root, "Merge", ["Result", "PackFolder", "Base", "Incoming"]);
                break;
            case "Editors.Audio.DialogueEventMerger.DialogueEventMergerWindow":
                AudioDialog(window, (Grid)root, "Generate", ["Suffix", "Banks"]);
                break;
            case Render or NewMetadata: CommonLayout(root, window.GetType().FullName!); break;
            default: return false;
        }

        edits.Set(root, FrameworkElement.MarginProperty, new Thickness(14));
        edits.Set(root, FrameworkElement.NameProperty, "AppearanceDialogClient");
        return true;
    }

    private void ToolSelector(DockPanel root)
    {
        if (root.Children.OfType<ListView>().FirstOrDefault(list => list.Name == "PossibleTools") is not { } tools ||
            root.Children.OfType<Button>().FirstOrDefault() is not { } open)
            return;

        Card(root, tools, "AppearanceToolChoices").Padding = new Thickness(5);
        edits.Set(tools, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(tools, Control.BackgroundProperty, Brushes.Transparent);
        edits.Set(tools, Control.BorderThicknessProperty, new Thickness(0));
        // The standard ListView reserves a GridView column header even for a single list of choices.
        edits.Set(tools, Control.TemplateProperty, theme.AnimationTemplate("MetadataItems"));
        var rows = new Style(typeof(ListViewItem), tools.ItemContainerStyle);
        rows.Setters.Add(new Setter(Control.TemplateProperty, theme.DocumentTemplate("DocumentListRow")));
        rows.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 26d));
        rows.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
        rows.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Appearance.Text")));
        rows.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
        edits.Set(tools, ItemsControl.ItemContainerStyleProperty, rows);

        edits.Set(open, FrameworkElement.MarginProperty, new Thickness(0, 10, 0, 0));
        edits.Set(open, Control.FontWeightProperty, FontWeights.Normal);
        Primary(open, HorizontalAlignment.Stretch);
    }

    private const double SettingsGap = 12;
    private const double FieldGap = 5; // Also used by the host's game directory row template.
    private const double SectionInset = 10;
    private static readonly Thickness PluginRowMargin = new(0, 1, 0, 1);

    private void SettingsLayout(Window window, Grid root)
    {
        var tabs = (TabControl)root.Children.OfType<UserControl>().Single().Content;
        var pages = tabs.Items.OfType<TabItem>().ToArray();
        SettingsTabs(tabs);
        RegularOptions(tabs);

        var scroll = (ScrollViewer)pages[0].Content;
        // The native viewer reserves scrollbar space only while the bar is visible.
        edits.Set(scroll, Control.PaddingProperty, new Thickness(0));
        var general = (Grid)scroll.Content;
        edits.Set(general, FrameworkElement.MarginProperty, new Thickness(0));
        foreach (var section in general.Children.OfType<Grid>().ToArray())
            SettingsSection(general, section);

        // In 0.81 Pack Files, Viewport and Storage have separate scrollable pages.
        foreach (var page in pages.Skip(1).Select(tab => tab.Content).OfType<ScrollViewer>())
            SettingsFormPage(page);

        if (root.Children.OfType<Button>().FirstOrDefault(button => Command(button) == "SaveCommand") is { } save)
            SettingsActions(root, save);
        foreach (var page in pages.Select(tab => tab.Content).OfType<Grid>())
        {
            if (page.Children.OfType<ListBox>().FirstOrDefault(list =>
                BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "PluginSettingsPages") is { } navigation)
                PluginSettings(page, navigation);
            else
                PluginLayout(page);
        }

        // The host measures General before the themed controls settle. Trim its spare
        // space once, then keep the same window and footer bounds on every tab.
        var openingLayout = window.Dispatcher.InvokeAsync(() =>
        {
            if (!window.IsVisible || window.WindowState != WindowState.Normal ||
                tabs.SelectedContent != scroll || scroll.ViewportHeight <= 0)
                return;
            var spare = Math.Floor(scroll.ViewportHeight - general.DesiredSize.Height);
            if (spare > 0)
                edits.Set(window, FrameworkElement.HeightProperty, window.ActualHeight - spare);
        }, DispatcherPriority.ContextIdle);
        edits.OnRestore(() => openingLayout.Abort());
    }

    private void RegularOptions(FrameworkElement scope)
    {
        if (scope.Resources.Contains(typeof(ComboBoxItem)))
            return;
        var items = new Style(typeof(ComboBoxItem), scope.TryFindResource(typeof(ComboBoxItem)) as Style);
        var selected = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
        items.Triggers.Add(selected);
        scope.Resources.Add(typeof(ComboBoxItem), items);
        edits.OnRestore(() => scope.Resources.Remove(typeof(ComboBoxItem)));
    }

    private void SettingsSection(Panel parent, Panel section)
    {
        var first = parent is Grid ? Grid.GetRow(section) == 0 : parent.Children.IndexOf(section) == 0;
        var card = Card(parent, section, "AppearanceSettingsSection");
        card.Padding = new Thickness(SectionInset, SectionInset, SectionInset, SectionInset - FieldGap);
        card.Margin = new Thickness(0, first ? 0 : SettingsGap, 0, 0);
        if (section is Grid form)
            SettingsFields(form);
    }

    private void SettingsFormPage(ScrollViewer page)
    {
        if (page.Content is Grid form)
        {
            var starts = form.Children.OfType<Separator>().Select(line => Grid.GetRow(line) - 1).Order().ToArray();
            if (starts.Length == 0 || starts[0] != 0 || starts.Any(row =>
                    !form.Children.OfType<TextBlock>().Any(label => Grid.GetRow(label) == row)))
                return;
            var stack = new StackPanel();
            edits.WrapContent(page, stack);
            edits.Set(form, FrameworkElement.MarginProperty, new Thickness(0));
            // Viewport shares one grid between Rendering and Camera. Keep the existing controls,
            // bindings and column widths, and split only at the host's section headings.
            foreach (var start in starts.Skip(1).Reverse())
            {
                var next = new Grid();
                foreach (var column in form.ColumnDefinitions)
                    next.ColumnDefinitions.Add(new ColumnDefinition { Width = column.Width });
                foreach (var row in form.RowDefinitions.Skip(start))
                    next.RowDefinitions.Add(new RowDefinition { Height = row.Height });
                edits.Add(stack, next, 1);
                foreach (var child in form.Children.OfType<FrameworkElement>().Where(item => Grid.GetRow(item) >= start).ToArray())
                {
                    edits.Move(form, next, child, next.Children.Count);
                    edits.Set(child, Grid.RowProperty, Grid.GetRow(child) - start);
                }
            }
            foreach (var section in stack.Children.OfType<Grid>().ToArray())
                SettingsSection(stack, section);
        }
        else if (page.Content is StackPanel storage &&
                 storage.Children is [TextBlock title, Separator line, Grid path, ItemsControl folders, Grid logs] &&
                 BindingOperations.GetBinding(folders, ItemsControl.ItemsSourceProperty)?.Path.Path == "StorageFolders")
        {
            edits.Set(storage, FrameworkElement.MarginProperty, new Thickness(0));
            var paths = new StackPanel();
            edits.Add(storage, paths, 0);
            foreach (var item in new FrameworkElement[] { title, line, path, folders })
                edits.Move(storage, paths, item, paths.Children.Count);
            edits.Collapse(line);
            SettingsHeading(title);
            SettingsSection(storage, paths);
            SettingsSection(storage, logs);
        }
        else
            return;
        edits.Set(page, Control.PaddingProperty, new Thickness(0));
    }

    private void SettingsHeading(TextBlock title)
    {
        edits.Set(title, FrameworkElement.MarginProperty, new Thickness(5, 0, 0, FieldGap));
        edits.Resource(title, TextBlock.FontSizeProperty, "Appearance.PaneHeadingSize");
    }

    private void SettingsFields(Grid form)
    {
        var separators = form.Children.OfType<Separator>().ToArray();
        if (separators.Length == 0)
            return;
        foreach (var separator in separators)
            edits.Collapse(separator);
        foreach (var text in form.Children.OfType<TextBlock>())
        {
            var row = Grid.GetRow(text);
            edits.Set(text, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            if (separators.Any(line => Grid.GetRow(line) == row + 1))
            {
                edits.Set(text, Grid.ColumnSpanProperty, Math.Max(form.ColumnDefinitions.Count, 1));
                SettingsHeading(text);
            }
            else
                edits.Set(text, FrameworkElement.MarginProperty, new Thickness(5, 0, 0, FieldGap));
        }
        foreach (var row in form.Children.OfType<StackPanel>().Where(panel => panel.Orientation == Orientation.Horizontal))
            edits.Resource(row, FrameworkElement.MinHeightProperty, "Appearance.ControlHeight");
        foreach (var check in form.Children.OfType<CheckBox>())
        {
            edits.Resource(check, FrameworkElement.MinHeightProperty, "Appearance.ControlHeight");
            edits.Set(check, FrameworkElement.MarginProperty, new Thickness(2, 0, 0, FieldGap));
        }
        foreach (var list in form.Children.OfType<ItemsControl>().Where(list =>
            BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "GameDirectores"))
        {
            // The host generates directory names from a DataTemplate, including after tab changes.
            var labels = new Style(typeof(TextBlock), list.TryFindResource(typeof(TextBlock)) as Style);
            labels.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            var rows = new Style(typeof(ContentPresenter), list.ItemContainerStyle);
            rows.Resources.Add(typeof(TextBlock), labels);
            edits.Set(list, ItemsControl.ItemContainerStyleProperty, rows);
        }
    }

    private void SettingsActions(Grid root, Button save)
    {
        // Reset is a Click handler, not a command. Preserve both native buttons and their handlers.
        var reset = root.Children.OfType<Button>().FirstOrDefault(button =>
            Grid.GetRow(button) == Grid.GetRow(save) && button.HorizontalAlignment == HorizontalAlignment.Left &&
            button.Command == null && !BindingOperations.IsDataBound(button, ButtonBase.CommandProperty));
        StyleAction(save, true);
        if (reset == null)
        {
            edits.Set(save, FrameworkElement.WidthProperty, double.NaN);
            return;
        }
        StyleAction(reset, false);
        // Allow a longer translated Reset caption to grow both buttons together.
        edits.Bind(save, FrameworkElement.WidthProperty, new Binding(nameof(FrameworkElement.ActualWidth)) { Source = reset });

        void StyleAction(Button button, bool primary)
        {
            CompactAction(button, primary);
            edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
            edits.Set(button, FrameworkElement.HeightProperty, 30d);
            edits.Set(button, FrameworkElement.MinWidthProperty, 104d);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0, SettingsGap, 0, 0));
            if (primary)
            {
                edits.Resource(button, Control.ForegroundProperty, "Appearance.CheckMark");
                if (string.IsNullOrEmpty(button.Name))
                    edits.Set(button, FrameworkElement.NameProperty, "AppearanceDialogPrimary");
            }
        }
    }

    private void SettingsTabs(TabControl tabs)
    {
        edits.OverrideResourceValue(tabs, Control.TemplateProperty, theme.DialogTemplate("SettingsTabs"));
        edits.OverrideResourceValue(tabs, ItemsControl.ItemsPanelProperty, theme.AnimationItemsPanel("InspectorTabPanel"));
        edits.Set(tabs, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(tabs, Control.PaddingProperty, new Thickness(0, SettingsGap, 0, 0));
        foreach (var tab in tabs.Items.OfType<TabItem>())
        {
            edits.OverrideResourceValue(tab, FrameworkElement.StyleProperty, theme.KitbashTabStyle);
            edits.Set(tab, Control.FontWeightProperty, FontWeights.Normal);
        }
    }

    private void PluginSettings(Grid page, ListBox navigation)
    {
        if (page.Children.OfType<ScrollViewer>().FirstOrDefault()?.Content is not ContentControl content ||
            content.Parent is not ScrollViewer scroll)
            return;
        edits.Set(page, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(navigation, FrameworkElement.MarginProperty, new Thickness(0));
        var sidebar = Card(page, navigation, "AppearanceSettingsPluginNavigation");
        sidebar.Margin = new Thickness(0, 0, SettingsGap, 0);
        sidebar.Padding = new Thickness(FieldGap);
        List(navigation, theme.DialogTemplate("SettingsNavigationItem"), PluginRowMargin);
        var body = Card(page, scroll, "AppearanceSettingsPluginPage");
        body.Padding = new Thickness(SectionInset);
        edits.Set(content, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(content, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch);

        // AE creates each plugin page lazily and reuses it. Restore the previous view on selection change.
        var viewEdits = new LayoutEdits();
        var property = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(ContentControl));
        property.AddValueChanged(content, UpdatePage);
        edits.OnRestore(() =>
        {
            property.RemoveValueChanged(content, UpdatePage);
            viewEdits.Restore();
        });
        UpdatePage(null, EventArgs.Empty);

        void UpdatePage(object? sender, EventArgs args)
        {
            viewEdits.Restore();
            if (content.Content is not UserControl view)
                return;
            if (view is Editors.Appearance.Settings.AppearanceSettingsPage && view.Content is Border panel)
            {
                viewEdits.Set(panel, Border.BorderThicknessProperty, new Thickness(0));
                viewEdits.Set(panel, Border.PaddingProperty, new Thickness(0));
                viewEdits.OverrideResourceValue(panel, Border.BackgroundProperty, Brushes.Transparent);
            }
            else if (view.Content is StackPanel stack)
                viewEdits.Set(stack, FrameworkElement.MarginProperty, new Thickness(0));
            foreach (var element in Nodes(view))
                if (element is TextBlock or Control && (FontWeight)element.GetValue(Control.FontWeightProperty) != FontWeights.Normal)
                    viewEdits.Set(element, Control.FontWeightProperty, FontWeights.Normal);
        }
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
            PluginNotice(accessNote, "Appearance.Muted", new Thickness(0, 0, 0, SettingsGap));
        PluginTable(installed, "AppearanceSettingsInstalledList");
        PluginTable(browse, "AppearanceSettingsBrowseList");
        if (BoundText(installed, "HasChanges", UIElement.VisibilityProperty) is { } restart)
            PluginNotice(restart, "Appearance.Muted", new Thickness(0, SettingsGap, 0, 0));
        if (BoundText(browse, "Message", TextBlock.TextProperty) is { } message)
            PluginNotice(message, "Appearance.Text", new Thickness(0, SettingsGap, 0, 0));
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
        tableCard.Margin = new Thickness(0, 0, details == null ? 0 : SettingsGap, 0);
        tableCard.Padding = new Thickness(FieldGap);
        edits.Set(table, FrameworkElement.MarginProperty, new Thickness(0));
        Table(table, PluginRowMargin);

        if (details?.Child is not ScrollViewer scroll)
            return;
        edits.Set(details, Border.CornerRadiusProperty, new CornerRadius(8));
        edits.OverrideResourceValue(details, Border.BorderBrushProperty, details.TryFindResource("Appearance.Divider") ?? Brushes.Transparent);
        edits.Set(details, Border.BorderThicknessProperty, new Thickness(1));
        edits.Set(details, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Resource(details, Border.BackgroundProperty, "Appearance.Surface.Card");
        Scroll(scroll, new Thickness(SectionInset, SectionInset, SettingsGap, SectionInset));
        if (scroll.Content is not StackPanel body)
            return;
        edits.Set(body, FrameworkElement.MarginProperty, new Thickness(0));
        if (BoundText(body, "Name", TextBlock.TextProperty) is { } title)
        {
            edits.Resource(title, TextBlock.FontSizeProperty, "Appearance.PaneHeadingSize");
            edits.Set(title, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, FieldGap));
        }
        foreach (var field in body.Children.OfType<Grid>())
            edits.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, FieldGap));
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
        edits.Set(toolbar, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, SettingsGap));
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
        edits.Set(changes, FrameworkElement.MarginProperty, new Thickness(0));
        if (BoundText(changes, "Failures", TextBlock.TextProperty) is { } failures)
            PluginNotice(failures, "Appearance.Danger", new Thickness(0, SettingsGap, 0, 0));
        if (changes.Children.OfType<StackPanel>().FirstOrDefault() is not { } pending)
            return;
        edits.Set(pending, FrameworkElement.MarginProperty, new Thickness(0, SettingsGap, 0, 0));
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

    private void BoneDialog(Panel root, bool kitbash)
    {
        var mapping = Nodes(root).OfType<UserControl>().Single(view =>
            view.GetType().FullName == "Editors.Shared.Core.Editors.BoneMapping.View.BoneMappingView");
        var native = (Grid)mapping.Content;
        edits.Set(native.ColumnDefinitions[1], ColumnDefinition.WidthProperty, new GridLength(kitbash ? SettingsGap : 8));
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
                edits.Set(text, TextBlock.FontWeightProperty, kitbash ? FontWeights.Normal : FontWeights.SemiBold);
            }
            var search = side.Children.OfType<TextBox>().Single();
            edits.OverrideResourceValue(search, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
            edits.OverrideResourceValue(search, Control.BorderBrushProperty, Brushes.Transparent);
            edits.Set(search, FrameworkElement.MarginProperty, new Thickness(8, 7, kitbash ? 6 : 3, 4));
            edits.Set(search, FrameworkElement.MinHeightProperty, 25d);
            var clear = side.Children.OfType<Button>().Single();
            if (kitbash)
            {
                ToolAction(clear, height: 25);
                edits.Set(clear, FrameworkElement.MinWidthProperty, 54d);
            }
            edits.Set(clear, FrameworkElement.MarginProperty, new Thickness(0, 7, 8, 4));
            var tree = side.Children.OfType<TreeView>().Single();
            foreach (var check in side.Children.OfType<CheckBox>())
            {
                if (kitbash)
                {
                    // Keep both trees level. The filter belongs with the mapping controls below the source tree.
                    edits.Set(side.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(1, GridUnitType.Star));
                    edits.Set(side.RowDefinitions[3], RowDefinition.HeightProperty, GridLength.Auto);
                    edits.Set(tree, Grid.RowProperty, 2);
                    edits.Set(check, Grid.RowProperty, 3);
                    edits.Set(check, Grid.ColumnSpanProperty, 2);
                }
                edits.Set(check, FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 4));
            }
            List(tree);
            if (BindingOperations.GetBinding(tree, ItemsControl.ItemsSourceProperty)?.Path.Path == "MeshBones.Values")
                edits.OverrideResourceValue(tree, ItemsControl.ItemTemplateProperty, theme.DialogDataTemplate("DialogMeshBone"));
            edits.Set(tree, FrameworkElement.MarginProperty, new Thickness(5, 0, 5, 5));
            foreach (var actions in side.Children.OfType<StackPanel>().Where(panel => panel != heading))
            {
                edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(8, 2, 8, 8));
                if (kitbash)
                    SpaceMappingButtons(actions);
                else
                    foreach (var button in Nodes(actions).OfType<Button>())
                        edits.Set(button, FrameworkElement.MinHeightProperty, 26d);
            }
        }

        var barPanel = root.Children.OfType<DockPanel>().Single();
        if (kitbash)
        {
            if (root.Children.OfType<UserControl>().FirstOrDefault(c => c.GetType().Name == "BoneMappingMetaDataView")?.Content is Grid form)
                FitParameters(form);
            var pair = barPanel.Children.OfType<Button>().ToArray();
            edits.Set(barPanel, FrameworkElement.MarginProperty, new Thickness(0, SettingsGap, 0, 0));
            FooterButton(pair[0], true);
            FooterButton(pair[1], false, new Thickness(0, 0, 8, 0));
            return;
        }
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
        var browser = root.Children.OfType<PackFileBrowserView>().Single();
        PackTreeLayout.Attach(browser, edits, theme, hideTitle: true);

        var action = root.Children.OfType<Button>().Single();
        UtilityAction(action, primary: true);
        edits.Set(action, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        edits.Set(action, FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 0));
        if (root.Children.OfType<TextBox>().SingleOrDefault() is { } input)
        {
            edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 8, 8, 0));
            edits.Set(input, FrameworkElement.MinHeightProperty, 30d);
            edits.Set(input, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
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

    private void SelectionLayout(Grid root, bool material = false)
    {
        var selection = root.Children.OfType<UserControl>().Single();
        Card(root, selection, "AppearanceSelectionWell").Padding = new Thickness(4);
        foreach (var list in Nodes(selection).OfType<ListView>())
            List(list);
        var actions = root.Children.OfType<DockPanel>().Single();
        edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(0, material ? SettingsGap : 8, 0, 0));
        if (material)
        {
            var buttons = actions.Children.OfType<Button>().ToArray();
            FooterButton(buttons[0], false, new Thickness(0, 0, 8, 0));
            FooterButton(buttons[1], false, new Thickness(0, 0, 8, 0));
            FooterButton(buttons[2], true, new Thickness(8, 0, 0, 0));
            var filter = actions.Children.OfType<StackPanel>().Single();
            var label = filter.Children.OfType<Label>().Single();
            edits.Collapse(label);
            edits.Set(filter.Children.OfType<TextBox>().Single(), System.Windows.Automation.AutomationProperties.NameProperty,
                Caption(label.Content.ToString()!));
        }
        else
            Primary(actions.Children.OfType<Button>().Last());
        foreach (var input in Nodes(actions).OfType<TextBox>())
        {
            edits.Set(input, FrameworkElement.HeightProperty, material ? 30d : 27d);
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

        if (type == Render)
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

    private void Table(DataGrid table, Thickness? rowMargin = null)
    {
        edits.OverrideResourceValue(table, Control.BackgroundProperty, Brushes.Transparent);
        edits.OverrideResourceValue(table, Control.BorderThicknessProperty, new Thickness(0));
        edits.Set(table, DataGrid.GridLinesVisibilityProperty, DataGridGridLinesVisibility.None);
        var rows = new Style(typeof(DataGridRow), table.RowStyle ?? table.TryFindResource(typeof(DataGridRow)) as Style);
        if (rowMargin.HasValue)
            rows.Setters.Add(new Setter(FrameworkElement.MarginProperty, rowMargin.Value));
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

    private void List(ItemsControl items, ControlTemplate? rowTemplate = null, Thickness? rowMargin = null)
    {
        var tree = items is TreeView;
        var columns = items is ListView { View: GridView };
        var type = tree ? typeof(TreeViewItem) : items is ListView ? typeof(ListViewItem) : typeof(ListBoxItem);
        var rows = new Style(type, items.ItemContainerStyle ?? items.TryFindResource(type) as Style);
        if (rowMargin.HasValue)
            rows.Setters.Add(new Setter(FrameworkElement.MarginProperty, rowMargin.Value));
        if (!columns)
            rows.Setters.Add(new Setter(Control.TemplateProperty, rowTemplate ?? theme.VisualTemplate(tree ? "VisualTreeItem" : "VisualListItem")));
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
