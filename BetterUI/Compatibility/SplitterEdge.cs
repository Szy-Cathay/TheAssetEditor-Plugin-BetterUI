using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

internal sealed class SplitterEdge : FrameworkElement
{
    private static readonly DependencyProperty DraggingProperty = DependencyProperty.Register(
        "Dragging", typeof(bool), typeof(SplitterEdge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty HoveringProperty = DependencyProperty.Register(
        "Hovering", typeof(bool), typeof(SplitterEdge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty DragBrushProperty = RegisterBrush("DragBrush");
    private static readonly DependencyProperty HoverBrushProperty = RegisterBrush("HoverBrush");
    private static readonly DependencyProperty CardCornersProperty = DependencyProperty.Register(
        "CardCorners", typeof(CornerRadius), typeof(SplitterEdge),
        new FrameworkPropertyMetadata(new CornerRadius(0), FrameworkPropertyMetadataOptions.AffectsRender));
    private readonly bool _left;
    private readonly bool _horizontal;
    private GridSplitter? _splitter;

    internal SplitterEdge(Grid parent, Border card, bool left, LayoutEdits edits,
        bool horizontal = false, bool followCard = false)
    {
        _left = left;
        _horizontal = horizontal;
        Name = horizontal ? (left ? "AppearanceSplitterTopEdge" : "AppearanceSplitterBottomEdge") :
            (left ? "AppearanceSplitterLeftEdge" : "AppearanceSplitterRightEdge");
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        SetResourceReference(DragBrushProperty, "Appearance.Focus");
        SetResourceReference(HoverBrushProperty, "Appearance.SplitterEdgeHover");
        SetBinding(CardCornersProperty, new Binding(nameof(Border.CornerRadius)) { Source = card });
        HorizontalAlignment = HorizontalAlignment.Left;
        SetBinding(WidthProperty, new Binding(nameof(ActualWidth)) { Source = card });
        if (followCard)
        {
            VerticalAlignment = VerticalAlignment.Top;
            SetBinding(HeightProperty, new Binding(nameof(ActualHeight)) { Source = card });
            SetBinding(MarginProperty, new Binding(nameof(Margin)) { Source = card });
            SetBinding(ClipProperty, new Binding(nameof(Clip)) { Source = card });
        }
        SetBinding(VisibilityProperty, new Binding(nameof(IsVisible))
        {
            Source = card, Converter = new BooleanToVisibilityConverter(),
        });
        Grid.SetRow(this, Grid.GetRow(card));
        Grid.SetRowSpan(this, Grid.GetRowSpan(card));
        Grid.SetColumn(this, Grid.GetColumn(card));
        Grid.SetColumnSpan(this, Grid.GetColumnSpan(card));
        Panel.SetZIndex(this, Panel.GetZIndex(card));
        edits.Add(parent, this, parent.Children.Count);
        edits.OnRestore(() => Splitter = null);
    }

    internal GridSplitter? Splitter
    {
        get => _splitter;
        set
        {
            if (ReferenceEquals(value, _splitter))
                return;
            _splitter = value;
            Bind(HoveringProperty, nameof(IsMouseOver));
            Bind(DraggingProperty, nameof(System.Windows.Controls.Primitives.Thumb.IsDragging));
        }
    }

    private void Bind(DependencyProperty property, string source)
    {
        if (_splitter == null)
            BindingOperations.ClearBinding(this, property);
        else
            SetBinding(property, new Binding(source) { Source = _splitter });
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var dragging = (bool)GetValue(DraggingProperty);
        if (!dragging && !(bool)GetValue(HoveringProperty) || ActualHeight < 18 || ActualWidth < 18)
            return;
        if (GetValue(dragging ? DragBrushProperty : HoverBrushProperty) is not SolidColorBrush brush)
            return;

        var (path, fill) = Highlight(RenderSize, (CornerRadius)GetValue(CardCornersProperty),
            _left, _horizontal, dragging ? 1.5 : 1.25, brush);
        drawingContext.DrawGeometry(fill, null, path);
    }

    private static DependencyProperty RegisterBrush(string name) => DependencyProperty.Register(
        name, typeof(Brush), typeof(SplitterEdge), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    internal static (StreamGeometry Path, Brush Fill) Highlight(
        Size size, CornerRadius radii, bool leading, bool horizontal, double thickness, SolidColorBrush brush)
    {
        var start = horizontal ? (leading ? radii.TopLeft : radii.BottomLeft) : (leading ? radii.TopLeft : radii.TopRight);
        var end = horizontal ? (leading ? radii.TopRight : radii.BottomRight) : (leading ? radii.BottomLeft : radii.BottomRight);
        var length = horizontal ? size.Width : size.Height;
        var width = horizontal ? size.Height : size.Width;
        var radiusLimit = Math.Min(width, length / 2);
        start = start > 0.5 ? Math.Min(start, radiusLimit) : 0;
        end = end > 0.5 ? Math.Min(end, radiusLimit) : 0;
        if (start > 0)
            thickness = Math.Min(thickness, start - 0.01);
        if (end > 0)
            thickness = Math.Min(thickness, end - 0.01);

        Point At(double inward, double along)
        {
            var across = leading ? inward : width - inward;
            return horizontal ? new Point(along, across) : new Point(across, along);
        }

        var outerSweep = leading != horizontal ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;
        var innerSweep = outerSweep == SweepDirection.Clockwise ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;
        Size Inner(double radius) => horizontal ? new Size(radius, radius - thickness) : new Size(radius - thickness, radius);
        var path = new StreamGeometry();
        using (var figure = path.Open())
        {
            figure.BeginFigure(At(start, 0), true, true);
            if (start > 0)
                figure.ArcTo(At(0, start), new Size(start, start), 0, false, outerSweep, true, true);
            figure.LineTo(At(0, length - end), true, true);
            if (end > 0)
            {
                var apex = At(end, length);
                figure.ArcTo(apex, new Size(end, end), 0, false, outerSweep, true, true);
                figure.ArcTo(At(thickness, length - end), Inner(end), 0, false, innerSweep, true, true);
            }
            else
                figure.LineTo(At(thickness, length), true, false);
            figure.LineTo(At(thickness, start), true, true);
            if (start > 0)
                figure.ArcTo(At(start, 0), Inner(start), 0, false, innerSweep, true, true);
        }
        path.Freeze();

        if (start == 0 && end == 0)
            return (path, brush);

        // A single fill keeps the tangent junctions seamless under pixel antialiasing.
        var color = brush.Color;
        var clear = color;
        clear.A = 0;
        var fill = new LinearGradientBrush
        {
            StartPoint = At(0, 0), EndPoint = At(0, length),
            MappingMode = BrushMappingMode.Absolute, Opacity = brush.Opacity,
        };
        if (start > 0)
            fill.GradientStops.Add(new GradientStop(clear, 0));
        fill.GradientStops.Add(new GradientStop(color, start / length));
        fill.GradientStops.Add(new GradientStop(color, 1 - end / length));
        if (end > 0)
            fill.GradientStops.Add(new GradientStop(clear, 1));
        fill.Freeze();
        return (path, fill);
    }
}
