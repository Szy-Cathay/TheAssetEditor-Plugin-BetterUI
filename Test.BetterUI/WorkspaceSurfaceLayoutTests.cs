using Editors.Appearance.Compatibility;

namespace Test.Appearance;

public class WorkspaceSurfaceLayoutTests
{
    [TestCase(300.35, 1)]
    [TestCase(300.35, 1.25)]
    [TestCase(300.35, 1.5)]
    [TestCase(300.35, 2)]
    public void Scope_rounds_to_the_splitter_within_one_physical_pixel(double splitter, double dpi)
    {
        var width = WorkspaceSurfaceLayout.ScopeWidth(800, splitter, dpi);
        Assert.That(Math.Abs(width - splitter) * dpi, Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void Scope_uses_the_entire_workspace_without_a_splitter_and_clamps_transient_coordinates()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WorkspaceSurfaceLayout.ScopeWidth(800, null, 1.25), Is.EqualTo(800));
            Assert.That(WorkspaceSurfaceLayout.ScopeWidth(800, -8, 1.25), Is.Zero);
            Assert.That(WorkspaceSurfaceLayout.ScopeWidth(800, 990, 1.25), Is.EqualTo(800));
        });
    }
}
