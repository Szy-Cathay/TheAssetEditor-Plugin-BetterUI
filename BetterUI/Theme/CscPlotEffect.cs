using System.IO;
using System.Windows;
using System.Windows.Media.Effects;

namespace Editors.Appearance.Theme;

// Applied only to the two native drawing controls. Their bindings, mouse coordinates and
// render order are unchanged. The sampler intentionally uses the implicit visual input.
internal sealed class CscPlotEffect : ShaderEffect
{
    private static readonly DependencyProperty InputProperty =
        RegisterPixelShaderSamplerProperty("Input", typeof(CscPlotEffect), 0);
    private static readonly Lazy<PixelShader> Shader = new(() =>
    {
        using var source = typeof(CscPlotEffect).Assembly.GetManifestResourceStream("BetterUI.CscPlot.ps")
            ?? throw new InvalidDataException("Missing CSC plot shader.");
        var shader = new PixelShader();
        shader.SetStreamSource(source);
        shader.Freeze();
        return shader;
    });

    public CscPlotEffect()
    {
        PixelShader = Shader.Value;
        UpdateShaderValue(InputProperty);
    }
}
