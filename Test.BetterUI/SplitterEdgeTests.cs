using System.Windows;
using System.Windows.Media;
using Editors.Appearance.Compatibility;

namespace Test.Appearance;

[Apartment(ApartmentState.STA)]
public class SplitterEdgeTests
{
    [TestCase(false, true, 1.25)]
    [TestCase(false, false, 1.5)]
    [TestCase(true, true, 1.5)]
    [TestCase(true, false, 1.25)]
    public void Quarter_circle_and_ellipse_share_an_apex_and_fade_from_the_tangent(
        bool horizontal, bool leading, double thickness)
    {
        var size = new Size(180, 120);
        var length = horizontal ? size.Width : size.Height;
        var color = Color.FromRgb(46, 132, 231);
        var radii = new CornerRadius(7, 8, 9, 10);
        var start = horizontal ? leading ? 7 : 10 : leading ? 7 : 8;
        var end = horizontal ? leading ? 8 : 9 : leading ? 10 : 9;
        Point At(double inward, double along) => EdgePoint(size, leading, horizontal, inward, along);
        Size Inner(double radius) => horizontal ? new Size(radius, radius - thickness) : new Size(radius - thickness, radius);
        var (path, fill) = SplitterEdge.Highlight(size, radii, leading, horizontal, thickness, new SolidColorBrush(color));
        var figure = PathGeometry.CreateFromGeometry(path).Figures.Single();
        var arcs = figure.Segments.OfType<ArcSegment>().ToArray();
        var gradient = (LinearGradientBrush)fill;
        // Test subpixel distances at a scale above WPF's hit-test tolerance.
        var zoom = new ScaleTransform(100, 100);
        var zoomed = path.Clone();
        zoomed.Transform = zoom;
        Assert.Multiple(() =>
        {
            Assert.That(figure.IsFilled && figure.IsClosed, Is.True);
            Assert.That(figure.StartPoint, Is.EqualTo(At(start, 0)));
            Assert.That(arcs.Select(arc => arc.Point), Is.EqualTo(new[]
            {
                At(0, start), At(end, length), At(thickness, length - end), At(start, 0),
            }));
            Assert.That(arcs.Select(arc => arc.Size), Is.EqualTo(new[]
            {
                new Size(start, start), new Size(end, end), Inner(end), Inner(start),
            }));
            Assert.That(arcs.All(arc => !arc.IsLargeArc && arc.RotationAngle == 0), Is.True);
            Assert.That(arcs[0].SweepDirection, Is.Not.EqualTo(arcs[3].SweepDirection));
            Assert.That(arcs[1].SweepDirection, Is.Not.EqualTo(arcs[2].SweepDirection));
            Assert.That(gradient.MappingMode, Is.EqualTo(BrushMappingMode.Absolute));
            Assert.That(gradient.StartPoint, Is.EqualTo(At(0, 0)));
            Assert.That(gradient.EndPoint, Is.EqualTo(At(0, length)));
            Assert.That(gradient.GradientStops.Select(stop => stop.Offset), Is.EqualTo(new[]
            {
                0, start / length, 1 - end / length, 1,
            }));
            Assert.That(gradient.GradientStops.Select(stop => stop.Color.A), Is.EqualTo(new byte[] { 0, 255, 255, 0 }));
            Assert.That(gradient.GradientStops[1].Color, Is.EqualTo(color));
            Assert.That(gradient.GradientStops[2].Color, Is.EqualTo(color));
            foreach (var (radius, far) in new[] { (start, false), (end, true) })
            {
                // The same cross-section narrows from t to t*cos(phi) on either crescent.
                foreach (var fraction in new[] { 0.2, 0.01 })
                {
                    var distance = radius * fraction;
                    var cosine = Math.Sqrt(1 - Math.Pow(1 - fraction, 2));
                    var outer = radius * (1 - cosine);
                    var inner = outer + thickness * cosine;
                    var along = far ? length - distance : distance;
                    Assert.That(zoomed.FillContains(zoom.Transform(At((outer + inner) / 2, along))), Is.True);
                    Assert.That(zoomed.FillContains(zoom.Transform(At(inner + 0.03, along))), Is.False);
                }
            }
            Assert.That(path.FillContains(At(thickness / 2, length / 2)), Is.True);
            Assert.That(path.FillContains(At(thickness + 0.1, length / 2), 0.001, ToleranceType.Absolute), Is.False);
        });
    }

    [TestCase(false, true)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    [TestCase(true, false)]
    public void Square_ends_keep_the_full_edge_without_arcs_or_fade(bool horizontal, bool leading)
    {
        var size = new Size(180, 120);
        var brush = Brushes.White;
        var (square, fill) = SplitterEdge.Highlight(size, new CornerRadius(0), leading, horizontal, 1.5, brush);
        var radii = horizontal ? leading ? new CornerRadius(0, 8, 8, 8) : new CornerRadius(8, 8, 8, 0)
            : leading ? new CornerRadius(0, 8, 8, 8) : new CornerRadius(8, 0, 8, 8);
        var (mixed, mixedFill) = SplitterEdge.Highlight(size, radii, leading, horizontal, 1.5, brush);
        var first = EdgePoint(size, leading, horizontal, 0.75, 0.25);
        Assert.Multiple(() =>
        {
            Assert.That(square.FillContains(first, 0.001, ToleranceType.Absolute), Is.True);
            Assert.That(mixed.FillContains(first, 0.001, ToleranceType.Absolute), Is.True);
            Assert.That(PathGeometry.CreateFromGeometry(square).Figures.Single().Segments.OfType<ArcSegment>(), Is.Empty);
            Assert.That(PathGeometry.CreateFromGeometry(mixed).Figures.Single().Segments.OfType<ArcSegment>().Count(), Is.EqualTo(2));
            Assert.That(fill, Is.SameAs(brush));
            Assert.That(((LinearGradientBrush)mixedFill).GradientStops[0].Color.A, Is.EqualTo(255));
            Assert.That(((LinearGradientBrush)mixedFill).GradientStops[^1].Color.A, Is.Zero);
        });
    }

    private static Point EdgePoint(Size size, bool leading, bool horizontal, double inward, double along)
    {
        var across = leading ? inward : (horizontal ? size.Height : size.Width) - inward;
        return horizontal ? new Point(along, across) : new Point(across, along);
    }
}
