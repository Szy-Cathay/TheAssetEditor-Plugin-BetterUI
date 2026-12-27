using Editors.Appearance.Compatibility;

namespace Test.Appearance;

public class TextureReportTests
{
    [Test]
    public void Copy_includes_every_field_once_even_when_the_technical_sections_are_folded()
    {
        const string report = """
            Stored format: 'BC1_UNORM_SRGB'
            Decoded format: 'Rgba32'
            IsDdsImage: 'True'
            Header
                Caps: '4198408
                PixelFormat
                    FourCC: 'DX10'
            Header10
                MiscFlag: '0
                ResourceDimension: 'D3D10_RESOURCE_DIMENSION_TEXTURE2D'
            """;
        static string Local(string key) => key == "Yes" ? "是" : key;
        var sections = TextureReport.Read(report, Local);
        Assert.That(sections.Select(group => group.Key), Is.EqualTo(new[] { "Basic", "Header", "PixelFormat", "Header10" }));
        var copy = TextureReport.CopyText(sections, Local);
        Assert.That(copy.Split(Environment.NewLine).Where(line => line.Contains('\t')), Is.EqualTo(new[]
        {
            "StoredFormat\tBC1_UNORM_SRGB", "DecodedFormat\tRgba32", "IsDdsImage\t是", "Caps\t4198408",
            "FourCC\tDX10", "MiscFlag\t0", "ResourceDimension\tD3D10_RESOURCE_DIMENSION_TEXTURE2D",
        }));
    }

    [Test]
    public void Non_dds_keeps_unknown_fields_and_does_not_invent_a_header()
    {
        var groups = TextureReport.Read("IsDdsImage: 'False'\nFuture key: 'color:srgb'\n", key => key);
        Assert.That(groups.Single().Fields, Is.EqualTo(new[] { ("IsDdsImage", "No"), ("Future key", "color:srgb") }));
    }
}
