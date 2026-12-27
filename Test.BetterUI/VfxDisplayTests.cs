using Editors.Appearance.Compatibility;

namespace Test.Appearance;

public class VfxDisplayTests
{
    private static string Local(string key) => key switch
    {
        "MissingFile" => "未找到 {0}",
        "MissingRef" => "引用不存在 {0}",
        "Texture" => "贴图",
        "MissingChain" => "无行为链",
        "BadKey" => "{0} 无效，{1} 保留 {2}",
        _ => key,
    };

    [TestCase("fx/喷射_001: texture vfx/a b.dds is not in the loaded packs", "fx/喷射_001: 贴图 · 未找到 vfx/a b.dds")]
    [TestCase("fire: referenced effect vfx/b.xml not found, skipped", "fire: 引用不存在 vfx/b.xml")]
    [TestCase("a/b: no behaviour chain block at this quality tier, so nothing to draw", "a/b: 无行为链")]
    [TestCase("bad is not a valid tan_in_x, so the key keeps -0.037", "bad 无效，tan_in_x 保留 -0.037")]
    [TestCase("from Ultra", "FromUltra")]
    [TestCase("this tier", "Current")]
    [TestCase("unrecognised {0}: vfx/a: b.xml", "unrecognised {0}: vfx/a: b.xml")]
    public void Only_known_messages_are_localized_and_technical_values_survive(string message, string expected)
    {
        Assert.That(VfxDisplay.Message(message, Local), Is.EqualTo(expected));
    }
}
