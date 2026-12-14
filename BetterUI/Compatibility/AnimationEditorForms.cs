using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Editors.Appearance.Theme;
using Material.Icons;

namespace Editors.Appearance.Compatibility;

internal sealed class AnimationEditorForms(ThemeStyles theme, LayoutEdits edits)
{
    public Border Card(string? name = null)
    {
        var card = new Border();
        StyleCard(card);
        if (name != null)
            card.Name = name;
        return card;
    }

    public void StyleCard(Border card)
    {
        card.CornerRadius = new CornerRadius(8);
        card.BorderThickness = new Thickness(1);
        card.Padding = new Thickness(9);
        card.Margin = new Thickness(0, 0, 0, 6);
        card.SnapsToDevicePixels = true;
        card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Card");
        card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
    }

    public void Section(Expander section)
    {
        edits.Set(section, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
        edits.Set(section, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        if (section.Content is Panel panel)
            edits.Set(panel, FrameworkElement.MarginProperty, new Thickness(0));
        if (section.Header is TextBlock title)
        {
            edits.Set(title, TextBlock.FontSizeProperty, 12d);
            edits.Set(title, TextBlock.FontWeightProperty, FontWeights.SemiBold);
        }
        else if (section.Header is string caption && Caption(caption) != caption)
            edits.Set(section, HeaderedContentControl.HeaderProperty, Caption(caption));
    }

    public void Group(Panel source, GroupBox group, Panel destination, bool expanded, string name)
    {
        var section = new Expander { Name = name, Header = group.Header is string caption ? Caption(caption) : group.Header, IsExpanded = expanded };
        Section(section);
        edits.Set(group, Control.TemplateProperty, theme.AnimationTemplate("FormGroup"));
        edits.Set(group, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Add(destination, section, destination.Children.Count);
        edits.MoveToContent(source, section, group);
    }

    public void Tree(TreeView tree, double minimumHeight, bool skeletonSelection = false)
    {
        edits.Set(tree, Control.BorderThicknessProperty, new Thickness(0));
        edits.Set(tree, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(tree, Control.PaddingProperty, new Thickness(2));
        edits.Set(tree, FrameworkElement.MinHeightProperty, minimumHeight);
        edits.Set(tree, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        edits.Resource(tree, Control.BackgroundProperty, "Appearance.Surface.Card");
        if (skeletonSelection)
        {
            var themed = tree.TryFindResource(typeof(TreeViewItem)) as Style;
            var rows = new Style(typeof(TreeViewItem), themed);
            rows.Setters.Add(new Setter(TreeViewItem.IsExpandedProperty, true));
            rows.Setters.Add(new Setter(Control.TemplateProperty, theme.AnimationTemplate("SkeletonTreeItem")));
            rows.Setters.Add(new Setter(Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            edits.Set(tree, ItemsControl.ItemContainerStyleProperty, rows);
        }
        else if (tree.ItemContainerStyle is { } native)
            edits.Set(tree, ItemsControl.ItemContainerStyleProperty, theme.ExtendContainer(native, typeof(TreeViewItem)));
    }

    public void NativeTabs(TabControl tabs, string[]? titleKeys = null)
    {
        edits.Set(tabs, Control.TemplateProperty, theme.AnimationTemplate("InspectorContentTabs"));
        edits.Set(tabs, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        var items = tabs.Items.OfType<TabItem>().ToArray();
        for (var index = 0; index < items.Length; index++)
        {
            var tab = items[index];
            edits.Set(tab, FrameworkElement.StyleProperty, theme.KitbashTabStyle);
            edits.Set(tab, FrameworkElement.ToolTipProperty, tab.ToolTip ?? tab.Header);
            if (titleKeys == null)
                continue;
            edits.Set(tab, HeaderedContentControl.HeaderProperty, AnimationEditorStyles.Loc(titleKeys[index]));
            edits.Set(tab, HeaderedContentControl.HeaderTemplateProperty, theme.AnimationDataTemplate("PathLabel"));
            edits.Set(tab, Control.PaddingProperty, new Thickness(2, 3, 2, 3));
            edits.Set(tab, FrameworkElement.MarginProperty, new Thickness(0, 0, 1, 0));
        }
        edits.Set(tabs, ItemsControl.ItemsPanelProperty, theme.AnimationItemsPanel("InspectorTabPanel"));
    }

    public void Primary(Button button, double minimumHeight = 26)
    {
        edits.Set(button, Control.TemplateProperty, theme.AnimationTemplate("PrimaryAction"));
        edits.Set(button, Control.BorderThicknessProperty, new Thickness(0));
        edits.Resource(button, Control.BackgroundProperty, "Appearance.Focus");
        edits.Resource(button, Control.ForegroundProperty, "Appearance.CheckMark");
        edits.Set(button, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
        edits.Set(button, FrameworkElement.MinHeightProperty, minimumHeight);
        edits.Set(button, Control.FontWeightProperty, FontWeights.SemiBold);
    }

    public void Super(Border toolbar, Expander effects, Expander problems, TabControl metadata)
    {
        edits.Set(toolbar, Border.CornerRadiusProperty, new CornerRadius(8));
        edits.OverrideResourceValue(toolbar, Border.BackgroundProperty, toolbar.FindResource("Appearance.Surface.Card"));
        edits.OverrideResourceValue(toolbar, Border.BorderBrushProperty, toolbar.FindResource("Appearance.Divider"));
        edits.Set(toolbar, Border.PaddingProperty, new Thickness(6, 3, 6, 3));
        edits.Set(toolbar, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        if (toolbar.Child is WrapPanel groups)
            foreach (var group in groups.Children.OfType<StackPanel>())
                edits.Set(group, FrameworkElement.MarginProperty, new Thickness(0, 2, 4, 2));
        var icons = new[] { MaterialIconKind.CursorDefaultOutline, MaterialIconKind.ArrowAll, MaterialIconKind.RotateOrbit };
        var tools = Nodes(toolbar).OfType<RadioButton>().ToArray();
        for (var index = 0; index < tools.Length && index < icons.Length; index++)
        {
            var tool = tools[index];
            edits.Set(tool, ContentControl.ContentProperty, KitbashStyles.Icon(icons[index], 16));
            edits.Set(tool, Control.TemplateProperty, theme.KitbashTemplate("ToolSwitch"));
            edits.Set(tool, FrameworkElement.WidthProperty, 28d);
            edits.Set(tool, FrameworkElement.HeightProperty, 26d);
            edits.Set(tool, Control.PaddingProperty, new Thickness(0));
        }
        Fields(toolbar);
        Section(effects);
        Section(problems);
        if (effects.Content is Grid preview)
        {
            if (preview.Children.OfType<CheckBox>().FirstOrDefault() is { } distance)
                edits.Set(distance, ContentControl.ContentProperty, AnimationEditorStyles.Loc("HideDistanceEffects"));
            foreach (var label in preview.Children.OfType<TextBlock>())
                edits.Set(label, TextBlock.TextProperty, AnimationEditorStyles.Loc(Grid.GetRow(label) == 1 ? "AuraEffects" : "WeaponEffects"));
        }
        foreach (var button in Nodes(effects).OfType<Button>())
        {
            var command = BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path;
            Icon(button, command?.StartsWith("Browse", StringComparison.Ordinal) == true
                ? MaterialIconKind.FolderOpenOutline : MaterialIconKind.Close);
        }
        Fields(effects);
        NativeTabs(metadata);
        Fields(metadata);
        MetadataPanels(metadata);
        foreach (var list in Nodes(metadata).OfType<ItemsControl>().Where(item => item is ListBox or DataGrid))
        {
            edits.Set(list, Control.BorderThicknessProperty, new Thickness(0));
            edits.Resource(list, Control.BackgroundProperty, "Appearance.Surface.Card");
        }
        foreach (var title in Nodes(metadata).OfType<TextBlock>().Where(item => item.FontSize >= 16))
            edits.Set(title, TextBlock.FontSizeProperty, 13d);
    }

    private void MetadataPanels(TabControl metadata)
    {
        var views = Nodes(metadata).OfType<UserControl>().ToArray();
        foreach (var view in views)
        {
            if (view.GetType().FullName == "Editors.AnimationMeta.Presentation.View.MainEditorView" &&
                view.Content is Grid { Children: [UserControl _, UserControl attributes], ColumnDefinitions.Count: 2 } original)
            {
                // Give both the list and its editors the full sidebar width.
                edits.Set(original.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
                edits.Set(original.ColumnDefinitions[1], ColumnDefinition.WidthProperty, new GridLength(0));
                edits.Set(original.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(0.37, GridUnitType.Star));
                var fields = new RowDefinition { Height = new GridLength(0.63, GridUnitType.Star) };
                original.RowDefinitions.Add(fields);
                edits.OnRestore(() => original.RowDefinitions.Remove(fields));
                edits.Set(attributes, Grid.ColumnProperty, 0);
                edits.Set(attributes, Grid.RowProperty, 1);
            }
            if (view.GetType().Name == "MetaDataAttributeView" && view.Content is Border card)
            {
                edits.Set(card, Border.CornerRadiusProperty, new CornerRadius(8));
                edits.Resource(card, Border.BorderBrushProperty, "Appearance.Divider");
                edits.Resource(card, Border.BackgroundProperty, "Appearance.Surface.Card");
                edits.Set(card, Border.PaddingProperty, new Thickness(8, 5, 8, 5));
                edits.Set(card, FrameworkElement.MarginProperty, new Thickness(0, 7, 0, 0));
                new AnimationMetadataStyles(theme, edits).Attributes(card);
            }
            if (view.GetType().Name == "MetaDataEntryView" && view.Content is DockPanel panel)
                new AnimationMetadataStyles(theme, edits).Entries(panel);
        }
    }

    public void Scene(UserControl view)
    {
        if (view.Content is not Expander { Header: StackPanel header, Content: Grid grid } section)
            return;
        Section(section);
        edits.Set(grid.ColumnDefinitions[1], ColumnDefinition.WidthProperty, GridLength.Auto);
        edits.Set(grid.ColumnDefinitions[4], ColumnDefinition.WidthProperty, GridLength.Auto);
        if (header.Children.OfType<TextBlock>().SingleOrDefault() is { } name)
        {
            // Dock the visibility control beside the label while giving the title finite space for trimming.
            var layout = new DockPanel();
            edits.Set(section, HeaderedContentControl.HeaderProperty, layout);
            foreach (var item in header.Children.OfType<FrameworkElement>().ToArray())
            {
                edits.Move(header, layout, item, layout.Children.Count);
                if (item is CheckBox check)
                {
                    edits.Set(check, Control.TemplateProperty, theme.Template("CheckChrome"));
                    edits.Set(check, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
                    edits.Set(check, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
                    edits.Set(check, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                }
            }
            edits.Collapse(name);
            var summary = new TextBlock
            {
                FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var title = new MultiBinding { Converter = new SceneSummary() };
            title.Bindings.Add(new Binding("HeaderName"));
            title.Bindings.Add(new Binding("SubHeaderName"));
            summary.SetBinding(TextBlock.TextProperty, title);
            summary.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = name });
            edits.Add(layout, summary, layout.Children.Count);
        }

        foreach (var path in grid.Children.OfType<TextBox>())
        {
            if (path.ToolTip == null)
                edits.Bind(path, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBox.Text)) { Source = path });
            KitbashMaterialStyles.ShowPathEnd(path, edits);
        }
        foreach (var line in grid.Children.OfType<Rectangle>())
            edits.Collapse(line);
        foreach (var button in grid.Children.OfType<Button>())
            Icon(button, Grid.GetRow(button) == 3 ? MaterialIconKind.OpenInNew : MaterialIconKind.FolderOpenOutline);
        if (grid.Children.OfType<Expander>().SingleOrDefault() is { } skeleton)
        {
            edits.Set(skeleton, HeaderedContentControl.HeaderTemplateProperty, theme.AnimationDataTemplate("PathLabel"));
            edits.Set(skeleton, Control.TemplateProperty, theme.AnimationTemplate("InlineFieldSection"));
            edits.Set(skeleton, FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1));
            if (skeleton.Content is TreeView tree)
                Tree(tree, 60);
        }
        SpaceVisibilityChecks(grid);
        Fields(grid);
    }

    public void SpaceVisibilityChecks(Grid grid)
    {
        edits.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, GridLength.Auto);
        foreach (var toggle in grid.Children.OfType<CheckBox>())
        {
            edits.Set(toggle, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
            edits.Set(toggle, Control.PaddingProperty, new Thickness(0));
        }
    }

    public void RiderSubview(UserControl view)
    {
        if (view.GetType().Name is not ("RiderAttachmentSubView" or "AnimationSettingsView" or "SaveAndPreviewView" or
            "AttachedMountChangeView" or "AttachedRiderConversionView" or "OutputSettingsView" or "VisualisationHelperSubView"))
            return;
        foreach (var button in Nodes(view).OfType<Button>())
            RiderAction(button);
        Fields(view);
        if (view.Content is FrameworkElement content)
            edits.Set(content, FrameworkElement.MarginProperty, new Thickness(0));
    }

    public void RiderAction(Button button)
    {
        edits.Set(button, Control.TemplateProperty, theme.Template("ButtonChrome"));
        edits.Set(button, FrameworkElement.MinHeightProperty, 28d);
        edits.Set(button, Control.PaddingProperty, new Thickness(6, 2, 6, 2));
    }

    public void SelectedBone(UserControl view)
    {
        if (view.Content is not Grid { Children: [StackPanel content] })
            return;
        var wrapper = new Grid();
        edits.WrapContent(view, wrapper);
        var card = Card("AppearanceRetargetSelectedBone");
        edits.Add(wrapper, card, 0);
        edits.MoveToChild(wrapper, card, (FrameworkElement)wrapper.Children[1]);
        foreach (var row in content.Children.OfType<DockPanel>())
        {
            if (row.Children.OfType<Label>().FirstOrDefault() is { Content: null } spacer)
                edits.Collapse(spacer);
            if (row.Children.OfType<UserControl>().Any())
                edits.Set(row, FrameworkElement.MinHeightProperty, 27d);
        }
    }

    public void Vector(UserControl view)
    {
        if (view.Content is not Grid grid)
            return;
        var axes = new[] { "X", "Y", "Z" };
        foreach (var input in grid.Children.OfType<TextBox>())
        {
            var index = Grid.GetColumn(input);
            if (index >= axes.Length)
                continue;
            edits.Set(input, FrameworkElement.TagProperty, axes[index]);
            edits.Set(input, Control.TemplateProperty, theme.AnimationTemplate("AxisInput"));
            edits.Set(input, FrameworkElement.MinHeightProperty, 24d);
            edits.Set(input, Control.PaddingProperty, new Thickness(2, 1, 4, 1));
            edits.UseTemplateValidation(input);
        }
    }

    public void Fields(DependencyObject root)
    {
        foreach (var element in Nodes(root).ToArray())
        {
            switch (element)
            {
                case Label { Content: string caption } label when caption.Trim() is ":" or "：":
                    edits.Collapse(label);
                    break;
                case Label label:
                    if (label.Content is string labelText && Caption(labelText) != labelText)
                        edits.Set(label, ContentControl.ContentProperty, Caption(labelText));
                    edits.Set(label, Control.PaddingProperty, new Thickness(0, 2, 6, 2));
                    edits.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
                    edits.Set(label, FrameworkElement.MinHeightProperty, 24d);
                    edits.Resource(label, Control.ForegroundProperty, "Appearance.Muted");
                    break;
                case TextBlock { Text: ":" or "：" } colon:
                    edits.Collapse(colon);
                    break;
                case TextBlock text when !BindingOperations.IsDataBound(text, TextBlock.TextProperty) &&
                    Caption(text.Text) != text.Text && text.Inlines.Count == 1:
                    edits.Set(text, TextBlock.TextProperty, Caption(text.Text));
                    break;
                case TextBlock { Foreground: SolidColorBrush { Color: var color } } warning when color == Colors.Orange:
                    edits.Resource(warning, TextBlock.ForegroundProperty, "Appearance.Warning");
                    break;
                case TextBlock text when BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path is "SkeletonName" or "RefMeshName":
                    edits.Set(text, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                    edits.Bind(text, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = text });
                    break;
                case Expander section:
                    Section(section);
                    break;
                case TextBox input:
                    if (input.Parent is Grid { Parent: UserControl vector } &&
                        vector.GetType().FullName == "Shared.Ui.BaseDialogs.MathViews.Vector3View")
                        break;
                    edits.Set(input, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
                    edits.Set(input, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
                    edits.Set(input, FrameworkElement.MinHeightProperty, 24d);
                    edits.UseTemplateValidation(input);
                    break;
                case ComboBox combo:
                    edits.Set(combo, Control.TemplateProperty, theme.Template("EditableComboChrome"));
                    edits.Set(combo, FrameworkElement.MinHeightProperty, 24d);
                    if (combo.TryFindResource(typeof(ComboBoxItem)) is Style option)
                        edits.Set(combo, ItemsControl.ItemContainerStyleProperty, option);
                    break;
                case CheckBox check:
                    edits.Set(check, Control.TemplateProperty, theme.Template("CheckChrome"));
                    edits.Set(check, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
                    edits.Set(check, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                    edits.Set(check, FrameworkElement.MinHeightProperty, 23d);
                    break;
                case Button button:
                    edits.Set(button, Control.TemplateProperty, theme.Template("ButtonChrome"));
                    edits.Set(button, FrameworkElement.MinHeightProperty, 24d);
                    edits.Set(button, Control.PaddingProperty, new Thickness(6, 2, 6, 2));
                    break;
            }
        }
    }

    private static string Caption(string value)
    {
        var last = value.TrimEnd();
        return last.EndsWith(':') || last.EndsWith('：') ? last.TrimEnd(':', '：').TrimEnd() : value;
    }

    private sealed class SceneSummary : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            var caption = Caption(values[0] as string ?? "");
            if (values[1] is not string { Length: > 0 } detail)
                return caption;
            var path = detail.LastIndexOfAny(['\\', '/']);
            var animation = detail.IndexOf(" - ", StringComparison.Ordinal);
            if (animation >= 0 && path > animation)
                detail = detail[..animation] + " · " + detail[(path + 1)..];
            return caption + "  ·  " + detail;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private void Icon(Button button, MaterialIconKind kind)
    {
        edits.Set(button, ContentControl.ContentProperty, KitbashStyles.Icon(kind, 15));
        edits.Set(button, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
        edits.Set(button, FrameworkElement.WidthProperty, 26d);
        edits.Set(button, FrameworkElement.HeightProperty, 24d);
        edits.Set(button, Control.PaddingProperty, new Thickness(0));
    }

    internal static IEnumerable<FrameworkElement> Nodes(DependencyObject root)
    {
        if (root is FrameworkElement node)
            yield return node;
        // Logical traversal keeps original content and tab items available before WPF realizes templates.
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<FrameworkElement>().ToArray())
            foreach (var item in Nodes(child))
                yield return item;
    }
}
