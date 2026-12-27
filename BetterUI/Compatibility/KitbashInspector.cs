using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Material.Icons;
using Shared.Ui.BaseDialogs;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashInspector(ThemeStyles theme)
{
    private const string MeshEditor = "Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Mesh.MeshEditorView";
    private const string SkeletonEditor = "Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Skeleton.SkeletonView";
    private readonly LayoutEdits _layout = new();

    public static bool IsNodeView(string? type) => type is MeshEditor
        or "Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.MainEditable.MainEditableNodeView"
        or SkeletonEditor
        or "Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Group.GroupView";

    public void Attach(UserControl view, KitbashInspectorTabs tabs, ScrollViewer scroll)
    {
        if (view.GetType().FullName != MeshEditor)
        {
            if (view.GetType().FullName == SkeletonEditor)
                FormatSkeleton(view);
            Format(view);
            return;
        }

        if (view.Content is not DockPanel panel ||
            panel.Children is not [UserControl mesh, UserControl material, UserControl animation, UserControl weighted] ||
            mesh.GetType().Name != "MeshView" || material.GetType().Name != "ModelMaterialView" ||
            animation.GetType().Name != "AnimationView" || weighted.GetType().Name != "WeightedMaterialView")
            throw new InvalidOperationException("The native mesh inspector sections have changed.");

        OpenSection(mesh);
        Format(mesh);
        OpenSection(animation);
        Format(animation);
        var materialStyles = new KitbashMaterialStyles(theme);
        materialStyles.Apply(material, _layout);
        materialStyles.Apply(weighted, _layout);
        tabs.Show([mesh, material, animation, weighted], scroll, _layout);
    }

    public void Restore() => _layout.Restore();

    private void OpenSection(UserControl section)
    {
        var expander = section.Content as Expander ?? (section.Content as ContentControl)?.Content as Expander;
        if (expander?.Content is not FrameworkElement fields)
            return;
        _layout.Set(expander, ContentControl.ContentProperty, null);
        _layout.Set(section, ContentControl.ContentProperty, fields);
    }

    private void Format(FrameworkElement element)
    {
        switch (element)
        {
            case TextBlock or Label when (FontWeight)element.GetValue(TextBlock.FontWeightProperty) >= FontWeights.SemiBold:
                _layout.Set(element, TextBlock.FontWeightProperty, FontWeights.Normal);
                break;
            case Panel panel:
                foreach (var child in panel.Children.OfType<FrameworkElement>().ToArray())
                {
                    if (child is Panel row && row.Children.Count >= 3 && row.Children[0] is Label label &&
                        row.Children[1] is Label { Content: ":" })
                        FormatRow(panel, row, label);
                    else
                        Format(child);
                }
                break;
            case AeAttribute attribute:
                FormatNativeAttribute(attribute);
                if (attribute.InnerContent is FrameworkElement inner)
                    Format(inner);
                break;
            case Expander section:
                FormatSubsection(section);
                if (section.Content is FrameworkElement form)
                    Format(form);
                break;
            case UserControl { Content: FrameworkElement content }:
                Format(content);
                break;
            case ContentControl { Content: FrameworkElement nested } when element is not Button:
                Format(nested);
                break;
            case TextBox or ComboBox or Button:
                Input((Control)element);
                break;
            case CheckBox check:
                _layout.Set(check, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                _layout.Set(check, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                _layout.Set(check, FrameworkElement.MarginProperty, new Thickness(0));
                break;
        }
    }

    private void FormatRow(Panel parent, Panel original, Label label)
    {
        var fields = original.Children.OfType<FrameworkElement>().Skip(2).ToArray();
        var row = FieldGrid(original);
        _layout.Replace(parent, original, row);
        if (fields is [Label _, TextBlock vertices, Label _, TextBlock indices] &&
            BindingOperations.GetBinding(vertices, TextBlock.TextProperty)?.Path.Path == "Mesh.VertexCount" &&
            BindingOperations.GetBinding(indices, TextBlock.TextProperty)?.Path.Path == "Mesh.IndexCount")
        {
            var caption = FieldText(KitbashStyles.Loc("MeshStats"));
            _layout.Add(row, original, 0);
            _layout.Set(original, UIElement.VisibilityProperty, Visibility.Collapsed);
            row.Children.Add(caption);
            row.Children.Add(At(Metrics(vertices, indices), 1));
            return;
        }

        _layout.Move(original, row, label, 0);
        _layout.Set(label, FrameworkElement.WidthProperty, double.NaN);
        _layout.Set(label, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        var hasSection = fields.Length == 1 && fields[0] is Panel table && table.Children.OfType<Expander>().Any();
        _layout.Set(label, FrameworkElement.VerticalAlignmentProperty,
            hasSection ? VerticalAlignment.Top : VerticalAlignment.Center);
        _layout.Set(label, Control.PaddingProperty, new Thickness(0));
        _layout.Resource(label, Control.ForegroundProperty, "Appearance.Muted");
        _layout.Set(label, ContentControl.ContentTemplateProperty, theme.KitbashFieldLabel);

        if (fields is [CheckBox pivot, Button copy, UserControl vector] &&
            BindingOperations.GetBinding(copy, Button.CommandProperty)?.Path.Path == "Mesh.CopyPivotToAllMeshesCommand")
        {
            FormatPivot(original, row, pivot, copy, vector);
            return;
        }

        if (fields.Length == 1)
        {
            Place(original, row, fields[0], 1);
            if (hasSection)
            {
                _layout.Set(label, FrameworkElement.MinHeightProperty, 24d);
                _layout.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            }
            Format(fields[0]);
            return;
        }
        var compound = At(new DockPanel(), 1);
        row.Children.Add(compound);
        foreach (var field in fields)
        {
            _layout.Move(original, compound, field, compound.Children.Count);
            Format(field);
        }
    }

    private void FormatPivot(Panel original, Grid row, CheckBox pivot, Button copy, UserControl vector)
    {
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var top = At(new DockPanel { LastChildFill = false, MinHeight = 24 }, 1);
        row.Children.Add(top);
        _layout.Move(original, top, pivot, 0);
        _layout.Move(original, top, copy, 1);
        _layout.Set(copy, DockPanel.DockProperty, Dock.Right);
        _layout.Set(pivot, FrameworkElement.MarginProperty, new Thickness(0));
        _layout.Set(pivot, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Input(copy, padding: new Thickness(7, 0, 7, 0));
        _layout.Set(copy, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
        _layout.Resource(copy, Control.BackgroundProperty, "Appearance.Surface.Control");
        Place(original, row, vector, 1, gridRow: 1);
        _layout.Set(vector, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 0));
        if (vector.Content is not Grid axes || axes.ColumnDefinitions.Count != 3 ||
            axes.Children.OfType<TextBox>().ToArray() is not [TextBox x, TextBox y, TextBox z])
            return;
        AddColumnGap(axes, 1);
        AddColumnGap(axes, 3);
        foreach (var anchor in axes.Children.OfType<Border>())
            _layout.Set(anchor, FrameworkElement.MarginProperty, new Thickness(0));
        TextBox[] inputs = [x, y, z];
        for (var index = 0; index < inputs.Length; index++)
        {
            var box = inputs[index];
            Input(box, padding: new Thickness(18, 1, 5, 1));
            _layout.Set(box, Grid.ColumnProperty, index * 2);
            var axis = FieldText("XYZ"[index].ToString());
            axis.IsHitTestVisible = false;
            axis.Margin = new Thickness(6, 0, 0, 0);
            axis.FontSize = 10;
            axis.HorizontalAlignment = HorizontalAlignment.Left;
            Panel.SetZIndex(axis, 1);
            _layout.Add(axes, At(axis, index * 2), axes.Children.Count);
        }
    }

    private void AddColumnGap(Grid grid, int slot)
    {
        var gap = new ColumnDefinition { Width = new GridLength(6) };
        grid.ColumnDefinitions.Insert(slot, gap);
        _layout.OnRestore(() => grid.ColumnDefinitions.Remove(gap));
    }

    private void FormatNativeAttribute(AeAttribute attribute)
    {
        _layout.Set(attribute, AeAttribute.LabelWidthProperty, 88d);
        _layout.Set(attribute, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        if (attribute.Content is not DockPanel { Children: [Image info, TextBlock name, TextBlock colon, ContentPresenter] } row)
            return;
        if (info.Visibility == Visibility.Hidden)
            _layout.Set(info, UIElement.VisibilityProperty, Visibility.Collapsed);
        if (colon.Text.Trim() == ":")
            _layout.Set(colon, UIElement.VisibilityProperty, Visibility.Collapsed);
        _layout.Set(row, FrameworkElement.MarginProperty, new Thickness(0));
        _layout.Set(name, FrameworkElement.HeightProperty, double.NaN);
        _layout.Set(name, TextBlock.FontSizeProperty, attribute.FontSize);
        _layout.Set(name, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        _layout.Resource(name, TextBlock.ForegroundProperty, "Appearance.Muted");
    }

    private void FormatSkeleton(UserControl view)
    {
        if (view.Content is not DockPanel panel)
            return;
        if (panel.Children.OfType<Label>().FirstOrDefault() is { } title)
        {
            _layout.Set(title, ContentControl.ContentProperty, KitbashStyles.Loc("Skeleton"));
            _layout.Set(title, Control.PaddingProperty, new Thickness(0));
            _layout.Set(title, Control.FontSizeProperty, 14d);
            _layout.Set(title, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 10));
        }
        if (panel.Children.OfType<TreeView>().SingleOrDefault() is not { } tree)
            return;
        _layout.Set(tree, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        _layout.Set(tree, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        _layout.Set(tree, FrameworkElement.MaxHeightProperty, 354d);
        if (tree.ItemContainerStyle is { } original)
        {
            var compactTree = new Style(typeof(TreeViewItem), original);
            compactTree.Setters.Add(new Setter(TreeViewItem.IsExpandedProperty, false));
            _layout.Set(tree, ItemsControl.ItemContainerStyleProperty, compactTree);
        }
    }

    private void FormatSubsection(Expander section)
    {
        var nested = section.Parent is DockPanel && DockPanel.GetDock(section) == Dock.Top;
        _layout.Set(section, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
        _layout.Set(section, FrameworkElement.MarginProperty, nested ? new Thickness(0, 6, 0, 6) : new Thickness(0));
        if (section.Content is Panel panel && panel.Children.OfType<ListView>().SingleOrDefault(list =>
            BindingOperations.GetBinding(list, ItemsControl.ItemsSourceProperty)?.Path.Path == "Animation.AnimatedBones") is { } bones)
        {
            _layout.Set(section, Expander.IsExpandedProperty, true);
            _layout.Set(bones, FrameworkElement.MaxHeightProperty, 208d);
            _layout.Set(bones, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            if (bones.View is GridView { Columns: [GridViewColumn name, GridViewColumn index] } grid)
            {
                var headerStyle = new Style(typeof(GridViewColumnHeader), bones.TryFindResource(typeof(GridViewColumnHeader)) as Style);
                headerStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
                headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 0, 6, 0)));
                _layout.Set(grid, GridView.ColumnHeaderContainerStyleProperty, headerStyle);
                _layout.Set(index, GridViewColumn.WidthProperty, 65d);
                _layout.Bind(name, GridViewColumn.WidthProperty, new Binding(nameof(ListView.ActualWidth))
                {
                    Source = bones, Converter = BoneNameWidth.Instance,
                });
            }
        }
        if (section.Header is DockPanel header && header.Children.OfType<Label>().FirstOrDefault() is { } caption)
        {
            var label = FieldText(string.Empty);
            label.SetBinding(TextBlock.TextProperty, new Binding(nameof(Label.Content)) { Source = caption });
            label.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Text");
            label.FontWeight = FontWeights.Normal;
            _layout.Set(section, HeaderedContentControl.HeaderProperty, label);
        }
    }

    internal static Thickness FieldPadding(Control control) => control is ComboBox
        ? new Thickness(8, 1, 8, 1)
        : new Thickness(6, 1, 6, 1);

    private void Input(Control control, double width = double.NaN, Thickness? padding = null)
    {
        _layout.Set(control, FrameworkElement.WidthProperty, width);
        _layout.Set(control, FrameworkElement.HeightProperty, 24d);
        _layout.Set(control, FrameworkElement.MinHeightProperty, 0d);
        _layout.Set(control, FrameworkElement.MarginProperty, new Thickness(0));
        _layout.Set(control, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        _layout.Set(control, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        _layout.Set(control, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        if (control is TextBox text)
        {
            _layout.UseTemplateValidation(text);
            _layout.Set(control, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
            padding ??= FieldPadding(control);
        }
        if (control is ComboBox)
            padding ??= FieldPadding(control);
        if (padding.HasValue)
            _layout.Set(control, Control.PaddingProperty, padding.Value);
    }

    private void Place(Panel origin, Grid grid, FrameworkElement item, int column, int gridRow = 0)
    {
        _layout.Move(origin, grid, item, grid.Children.Count);
        _layout.Set(item, Grid.ColumnProperty, column);
        _layout.Set(item, Grid.RowProperty, gridRow);
    }

    private static Grid FieldGrid(Panel original)
    {
        var row = new Grid { Name = "AppearanceKitbashField", MinHeight = 24, Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(row, DockPanel.GetDock(original));
        row.ColumnDefinitions.Add(Column(88));
        row.ColumnDefinitions.Add(Column(0));
        return row;
    }

    private static ColumnDefinition Column(double width) =>
        new() { Width = width > 0 ? new GridLength(width) : new GridLength(1, GridUnitType.Star) };

    private static T At<T>(T element, int column) where T : FrameworkElement
    {
        Grid.SetColumn(element, column);
        return element;
    }

    private static TextBlock FieldText(string text)
    {
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        return label;
    }

    private static Grid Metrics(TextBlock vertices, TextBlock indices)
    {
        var pair = new Grid();
        pair.ColumnDefinitions.Add(Column(0));
        pair.ColumnDefinitions.Add(Column(6));
        pair.ColumnDefinitions.Add(Column(0));
        pair.Children.Add(Metric(KitbashStyles.Loc("Vertices"), vertices));
        pair.Children.Add(At(Metric(KitbashStyles.Loc("Indices"), indices), 2));
        return pair;
    }

    private static Border Metric(string label, TextBlock original)
    {
        var caption = FieldText(label);
        caption.FontSize = 11;
        var value = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold };
        value.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Text");
        value.SetBinding(TextBlock.TextProperty, new Binding(nameof(TextBlock.Text)) { Source = original, Converter = GroupDigits.Instance });
        var panel = new StackPanel();
        panel.Children.Add(caption);
        panel.Children.Add(value);
        var card = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 4, 7, 4), Child = panel };
        card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Control");
        return card;
    }

    private sealed class GroupDigits : IValueConverter
    {
        public static GroupDigits Instance { get; } = new();
        public object Convert(object input, Type type, object parameter, CultureInfo culture) =>
            input is string text && long.TryParse(text, NumberStyles.Integer, culture, out var count)
                ? count.ToString("N0", culture) : input;
        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    }

    private sealed class BoneNameWidth : IValueConverter
    {
        public static BoneNameWidth Instance { get; } = new();
        public object Convert(object width, Type type, object parameter, CultureInfo culture) =>
            width is double pixels ? Math.Max(72, pixels - 84) : 120d;
        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
