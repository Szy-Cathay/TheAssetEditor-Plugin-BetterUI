using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Editors.Appearance.Compatibility;
using Material.Icons;

namespace Test.Appearance;

public class CscDisplayTests
{
    private static object Display(object value, string mode) =>
        CscDisplay.Instance.Convert(value, typeof(object), mode, CultureInfo.InvariantCulture);

    [Test]
    public void The_start_screen_and_stage_have_complementary_visibility()
    {
        Assert.That(Display(null!, "Empty"), Is.EqualTo(Visibility.Visible));
        Assert.That(Display(null!, "Loaded"), Is.EqualTo(Visibility.Collapsed));
        Assert.That(Display(new object(), "Loaded"), Is.EqualTo(Visibility.Visible));
        Assert.That(Display(new object(), "Empty"), Is.EqualTo(Visibility.Collapsed));
        Assert.That(Display(true, "Camera"), Is.EqualTo("SceneToolSelected"));
        Assert.That(Display(false, "Camera"), Is.EqualTo(""));
    }

    [Test]
    public void Each_CSC_kind_has_a_distinct_glyph()
    {
        string[] names = ["Model", "VariantModel", "Vfx", "Sfx", "Animation", "AnimationNodeTransform", "Camera",
            "PointLight", "SpotLight", "Prefab", "Composite Scene", "Group", "SoundSphere", "CameraShake", "Unknown"];
        Assert.That(names.Select(s => Display(s, "Icon")), Is.Unique);
        Assert.That(Display("New kind", "Icon"), Is.EqualTo(MaterialIconKind.FileOutline));
    }

    [TestCase("Camera", "[4] camera", "", "", "[4]")]
    [TestCase("SpotLight", "[6] spot_light", "", "", "[6]")]
    [TestCase("Camera", "[4] camera", "", "camera", "[4] camera")]
    [TestCase("Model", "[2] model", @"assets\model", "", "[2] model")]
    [TestCase("Model", "[2] 角色.rigid_model_v2", @"assets\角色.rigid_model_v2", "", "[2] 角色.rigid_model_v2")]
    [TestCase("PointLight", "[15] station_lamp", "", "", "[15] station_lamp")]
    public void Tree_only_shortens_default_labels(string kind, string label, string asset, string header, string expected)
    {
        var display = CscDisplay.Instance.Convert([label, kind, asset, header], typeof(string), "Tree", CultureInfo.InvariantCulture);
        Assert.That(display, Is.EqualTo(expected));
    }

    [TestCase("Channel", "custom_position X")]
    [TestCase("Mode", "free_custom")]
    [TestCase("Kind", "Unknown_Variant")]
    [TestCase("Status", "An unrecognised error: example.csc")]
    [TestCase("Asset", "Custom")]
    public void Unrecognised_tokens_and_diagnostics_are_preserved(string mode, string value)
    {
        Assert.That(Display(value, mode), Is.EqualTo(value));
        Assert.That(CscDisplay.Instance.ConvertBack(value, typeof(string), mode, CultureInfo.InvariantCulture),
            Is.SameAs(Binding.DoNothing));
    }
}
