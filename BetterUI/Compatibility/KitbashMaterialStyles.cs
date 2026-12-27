using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Material.Icons;
using Serilog;
using Shared.CoreLog;
using Shared.Ui.BaseDialogs;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashMaterialStyles(ThemeStyles theme)
{
    private const double InlineFieldWidth = 240d;
    private const string TextureView = "Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Mesh.Material.ShaderTexture.ShaderTextureView";
    private static readonly ILogger Logger = Logging.Create<KitbashMaterialStyles>();

    public void Apply(UserControl section, LayoutEdits lifetime) => Adapt(section, lifetime, edits =>
    {
        if (section.Content is not Expander { Content: DockPanel form } outer)
            throw new InvalidOperationException("The native material section has changed.");
        edits.Set(outer, Expander.IsExpandedProperty, true);
        edits.Set(outer, Control.TemplateProperty, theme.KitbashTemplate("OpenFieldSection"));
        Format(form, edits);
    });

    private static void Adapt(FrameworkElement element, LayoutEdits lifetime, Action<LayoutEdits> apply)
    {
        var local = new LayoutEdits();
        try
        {
            apply(local);
            lifetime.OnRestore(local.Restore);
        }
        catch (Exception error)
        {
            local.Restore();
            Logger.Here().Warning(error, "Using the native material layout for {View}", element.GetType().Name);
        }
    }

    private void Format(FrameworkElement element, LayoutEdits edits)
    {
        switch (element)
        {
            case UserControl texture when texture.GetType().FullName == TextureView:
                Texture(texture, edits);
                break;
            case AeAttribute attribute:
                Attribute(attribute, edits);
                break;
            case UserControl { Content: ContentControl { Content: Expander { Content: Panel } } expanderOwner } capability:
                Adapt(capability, edits, local => Format(expanderOwner, local));
                break;
            case Expander { Content: FrameworkElement form } section:
                edits.Set(section, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
                edits.Set(section, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 8));
                if (section.Header is FrameworkElement heading)
                    Header(heading, edits);
                Format(form, edits);
                break;
            case Panel panel:
                if (panel.Children is [Label caption, Label { Content: ":" } colon, ..])
                    Row(panel, caption, colon, edits);
                foreach (var child in panel.Children.OfType<FrameworkElement>())
                    Format(child, edits);
                break;
            case ListView list:
                edits.Set(list, FrameworkElement.MaxHeightProperty, 230d);
                edits.Set(list, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
                break;
            case CheckBox toggle:
                AlignCheckbox(toggle, edits);
                break;
            case TextBox or ComboBox:
                Input((Control)element, edits);
                break;
            case ContentControl { Content: FrameworkElement child } when element is not Button:
                Format(child, edits);
                break;
        }
    }

    private static void Header(FrameworkElement heading, LayoutEdits edits)
    {
        switch (heading)
        {
            case Panel panel:
                edits.OverrideResourceValue(panel, Panel.BackgroundProperty, Brushes.Transparent);
                foreach (var child in panel.Children.OfType<FrameworkElement>())
                    Header(child, edits);
                break;
            case Label label:
                edits.OverrideResourceValue(label, Control.BackgroundProperty, Brushes.Transparent);
                edits.Set(label, FrameworkElement.WidthProperty, double.NaN);
                edits.Set(label, Control.PaddingProperty, new Thickness(0));
                edits.Set(label, Control.FontWeightProperty, FontWeights.Normal);
                edits.Resource(label, Control.ForegroundProperty, "Appearance.Text");
                break;
            case TextBlock title:
                edits.Set(title, TextBlock.FontWeightProperty, FontWeights.Normal);
                break;
            case Separator divider:
                edits.Set(divider, UIElement.VisibilityProperty, Visibility.Collapsed);
                break;
        }
    }

    private void Row(Panel row, Label caption, Label colon, LayoutEdits edits)
    {
        edits.Set(row, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        edits.Set(caption, Control.PaddingProperty, new Thickness(0));
        edits.Set(caption, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        edits.Set(caption, TextBlock.TextAlignmentProperty, TextAlignment.Left);
        edits.Set(caption, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        edits.Set(caption, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        edits.Set(caption, FrameworkElement.MinHeightProperty, 24d);
        edits.Set(caption, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        edits.Set(caption, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
        edits.Set(caption, ContentControl.ContentTemplateProperty, theme.KitbashFieldLabel);
        edits.Resource(caption, Control.ForegroundProperty, "Appearance.Muted");
        edits.Set(colon, UIElement.VisibilityProperty, Visibility.Collapsed);

        if (row is StackPanel stack && row.Children[2] is Panel)
        {
            edits.Set(stack, StackPanel.OrientationProperty, Orientation.Vertical);
            edits.Set(caption, FrameworkElement.WidthProperty, double.NaN);
        }
        else if (row is StackPanel checkRow && row.Children[2] is CheckBox)
        {
            edits.Bind(checkRow, StackPanel.OrientationProperty, SizeBinding(checkRow, new RowWidth(InlineFieldWidth)));
            edits.Bind(caption, FrameworkElement.WidthProperty, SizeBinding(checkRow, new RowWidth(InlineFieldWidth)));
        }
        else if (row is DockPanel)
        {
            var field = row.Children[2];
            var minimum = field is ComboBox ? 278d : field.GetType().FullName == TextureView ? InlineFieldWidth : 215d;
            FitRow(row, caption, minimum, edits);
        }
        else
        {
            edits.Set(caption, FrameworkElement.WidthProperty, 88d);
            foreach (var value in row.Children.OfType<TextBlock>())
            {
                edits.Set(value, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
                edits.Bind(value, FrameworkElement.MaxWidthProperty, SizeBinding(row, new ValueWidth()));
            }
        }
    }

    private void Attribute(AeAttribute attribute, LayoutEdits edits)
    {
        if (attribute.Content is not DockPanel { Children: [Image info, TextBlock caption, TextBlock colon, ContentPresenter] } dock)
            throw new InvalidOperationException("The native material attribute layout has changed.");
        edits.Set(attribute, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
        if (info.Visibility == Visibility.Hidden)
            edits.Set(info, UIElement.VisibilityProperty, Visibility.Collapsed);
        if (colon.Text.Trim() == ":")
            edits.Set(colon, UIElement.VisibilityProperty, Visibility.Collapsed);
        edits.Set(dock, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(caption, FrameworkElement.HeightProperty, double.NaN);
        edits.Set(caption, FrameworkElement.MinHeightProperty, 24d);
        edits.Set(caption, TextBlock.FontSizeProperty, attribute.FontSize);
        edits.Set(caption, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        edits.Set(caption, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        edits.Set(caption, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        edits.Set(caption, TextBlock.TextAlignmentProperty, TextAlignment.Left);
        edits.Resource(caption, TextBlock.ForegroundProperty, "Appearance.Muted");

        // Colour/label/value groups and four-component vectors need the extra room.
        var minimum = attribute.InnerContent is Panel ||
            attribute.InnerContent?.GetType().FullName == "Shared.Ui.BaseDialogs.MathViews.Vector4View" ? 285d : InlineFieldWidth;
        // Caption.Width is the original ElementName binding to AeAttribute.LabelWidth.
        edits.Bind(attribute, AeAttribute.LabelWidthProperty, SizeBinding(dock, new RowWidth(minimum)));
        edits.Bind(caption, DockPanel.DockProperty, SizeBinding(dock, new RowWidth(minimum)));
        if (attribute.InnerContent is FrameworkElement child)
            Format(child, edits);
    }

    private void Texture(UserControl slot, LayoutEdits edits)
    {
        if (slot.Content is not DockPanel
            { Children: [CheckBox toggle, Button clear, Button browse, Button preview, TextBox path] } row ||
            path.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path?.Path != "Path")
            throw new InvalidOperationException("The native texture slot layout has changed.");

        edits.Set(row, FrameworkElement.NameProperty, "AppearanceKitbashTextureSlot");
        AlignCheckbox(toggle, edits, isTexture: true);
        var nativeOffset = path.HorizontalOffset;
        edits.OnRestore(() => path.ScrollToHorizontalOffset(nativeOffset));
        Input(path, edits);
        edits.Set(path, FrameworkElement.TagProperty, KitbashStyles.Loc("UnassignedTexture"));
        edits.Set(path, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(path, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        ShowPathEnd(path, edits);
        edits.Bind(row, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBox.Text)) { Source = path });
        Action(preview, MaterialIconKind.EyeOutline);
        Action(browse, MaterialIconKind.FolderOpenOutline);
        Action(clear, MaterialIconKind.DeleteOutline);

        void Action(Button button, MaterialIconKind glyph)
        {
            edits.Set(button, FrameworkElement.WidthProperty, 24d);
            edits.Set(button, FrameworkElement.HeightProperty, 24d);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
            edits.Set(button, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
            edits.Set(button, Control.BackgroundProperty, Brushes.Transparent);
            edits.Set(button, Control.BorderThicknessProperty, new Thickness(0));
            edits.Resource(button, Control.ForegroundProperty, "Appearance.Muted");
            edits.Set(button, ContentControl.ContentProperty, KitbashStyles.Icon(glyph, 16));
        }
    }

    private static void AlignCheckbox(CheckBox toggle, LayoutEdits edits, bool isTexture = false)
    {
        edits.Set(toggle, FrameworkElement.MarginProperty, isTexture ? new Thickness(0, 0, 6, 0) : new Thickness(0));
        edits.Set(toggle, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        edits.Set(toggle, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        edits.Set(toggle, Control.PaddingProperty, new Thickness(0));
        if (isTexture)
        {
            edits.Set(toggle, FrameworkElement.WidthProperty, 16d);
            edits.Set(toggle, FrameworkElement.HeightProperty, 24d);
        }
    }

    internal static void ShowPathEnd(TextBox path, LayoutEdits edits)
    {
        void Show()
        {
            if (path.IsVisible && !path.IsKeyboardFocusWithin && path.ExtentWidth > path.ViewportWidth)
                path.ScrollToHorizontalOffset(path.ExtentWidth - path.ViewportWidth);
        }
        ScrollChangedEventHandler extentChanged = (_, args) =>
        {
            if (args.ExtentWidthChange != 0 || args.ViewportWidthChange != 0)
                Show();
        };
        System.Windows.Input.KeyboardFocusChangedEventHandler blurred = (_, _) => Show();
        DependencyPropertyChangedEventHandler shown = (_, _) => Show();
        path.AddHandler(ScrollViewer.ScrollChangedEvent, extentChanged);
        path.LostKeyboardFocus += blurred;
        path.IsVisibleChanged += shown;
        edits.OnRestore(() =>
        {
            path.RemoveHandler(ScrollViewer.ScrollChangedEvent, extentChanged);
            path.LostKeyboardFocus -= blurred;
            path.IsVisibleChanged -= shown;
        });
        Show();
    }

    private void Input(Control control, LayoutEdits edits)
    {
        edits.Set(control, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(control, FrameworkElement.HeightProperty, double.NaN);
        edits.Set(control, FrameworkElement.MinHeightProperty, 24d);
        edits.Set(control, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        edits.Set(control, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        edits.Set(control, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        edits.Set(control, Control.PaddingProperty, KitbashInspector.FieldPadding(control));
        if (control is TextBox text)
        {
            edits.UseTemplateValidation(text);
            edits.Set(control, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
        }
    }

    private static Binding SizeBinding(FrameworkElement owner, IValueConverter converter) =>
        new(nameof(FrameworkElement.ActualWidth)) { Source = owner, Converter = converter };

    private static void FitRow(FrameworkElement owner, Label caption, double minimum, LayoutEdits edits)
    {
        edits.Bind(caption, FrameworkElement.WidthProperty, SizeBinding(owner, new RowWidth(minimum)));
        edits.Bind(caption, DockPanel.DockProperty, SizeBinding(owner, new RowWidth(minimum)));
    }

    private sealed class ValueWidth : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, CultureInfo culture) =>
            value is double width && width > 0 ? Math.Max(24, width - 94) : double.PositiveInfinity;
        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    }

    private sealed record RowWidth(double Breakpoint) : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, CultureInfo culture)
        {
            bool stacked = value is double width && width > 0 && width < Breakpoint;
            if (type == typeof(Dock))
                return stacked ? Dock.Top : Dock.Left;
            if (type == typeof(Orientation))
                return stacked ? Orientation.Vertical : Orientation.Horizontal;
            return stacked ? double.NaN : 88d;
        }
        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
