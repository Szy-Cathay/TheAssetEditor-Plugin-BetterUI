using Editors.Appearance.Compatibility;
using Material.Icons;

namespace Test.Appearance;

public class BmdDisplayTests
{
    private static string Local(string key) => key switch
    {
        "Type.PointLight" or "Group.PointLight" => "点光源",
        "Field.BoundingBox" => "包围盒",
        "Field.Version" => "版本",
        "Field.ValidNorth" => "北侧有效",
        "Field.Name" => "名称",
        "Field.SelectedObjects" => "选中物体",
        "Field.Verts" => "顶点",
        "Field.Faces" => "面",
        "Type.Prop" => "道具",
        "Type.TerrainHole" => "地形洞",
        "Yes" => "是",
        _ => key,
    };

    [Test]
    public void Counts_and_unknown_groups_survive()
    {
        Assert.That(BmdDisplay.Group("Point Lights (31)", Local, out var icon), Is.EqualTo("点光源 (31)"));
        Assert.That(icon, Is.EqualTo(MaterialIconKind.LightbulbOutline));
        Assert.That(BmdDisplay.Group("Custom (detail) (3)", Local, out _), Is.EqualTo("Custom (detail) (3)"));
    }

    [TestCase("Point Light", "Point Light at (0.0, -1.0, 2.0)", "点光源 (0.0, -1.0, 2.0)")]
    [TestCase("Terrain Hole", "Hole at (3, 0, 0)", "地形洞 (3, 0, 0)")]
    [TestCase("Prop", "Point Light at (0)", "道具 · Point Light at (0)")]
    [TestCase("Prop", @"models\龙: 1", @"道具 · models\龙: 1")]
    public void Title_identifies_the_actual_component(string type, string name, string expected)
    {
        Assert.That(BmdDisplay.Label(type, name, true, Local), Is.EqualTo(expected));
    }

    [Test]
    public void Read_only_details_keep_the_full_value_and_preserve_unknown_fields()
    {
        var rows = BmdDisplay.Details("Name: C:\\东: v1\nPlayable Area Details:\n  Bounding Box: (64.00, 64.00, 1920.00, 1920.00)\n  Valid North: True\n  Custom: True", Local);
        Assert.That(rows, Is.EqualTo(new[]
        {
            new BmdDisplay.Detail("名称", @"C:\东: v1"),
            new BmdDisplay.Detail("包围盒", "(64.00, 64.00, 1920.00, 1920.00)"),
            new BmdDisplay.Detail("北侧有效", "是"),
            new BmdDisplay.Detail("Custom", "True"),
        }));
    }

    [Test]
    public void Hud_only_translates_the_host_counts()
    {
        Assert.That(BmdDisplay.Stats("Selected Objects: 3  Verts: 10  Faces: 8", Local),
            Is.EqualTo("选中物体: 3  顶点: 10  面: 8"));
    }
}
