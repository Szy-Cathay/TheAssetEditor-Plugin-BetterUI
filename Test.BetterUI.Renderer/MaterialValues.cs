using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.KitbasherEditor.Core.SceneNodeEditor.Nodes.Mesh.Material.ShaderTexture;

namespace Test.Appearance.Renderer;

internal static class MaterialValues
{
    public static IEnumerable<string> Check(UserControl view)
    {
        foreach (var element in NativeLayoutSnapshot.Logical(view).Where(item => item.IsVisible))
        {
            DependencyProperty? property = element switch
            {
                ComboBox => Selector.SelectedItemProperty,
                TextBox => TextBox.TextProperty,
                CheckBox => ToggleButton.IsCheckedProperty,
                ListView => ItemsControl.ItemsSourceProperty,
                TextBlock => TextBlock.TextProperty,
                _ => null,
            };
            if (property == null || element.GetBindingExpression(property) is not { } binding)
                continue;
            if (binding.Status != BindingStatus.Active || binding.ResolvedSource is not { } source ||
                source.GetType().GetProperty(binding.ResolvedSourcePropertyName) is not { } member)
            {
                yield return $"MaterialBinding {binding.ParentBinding.Path?.Path} {binding.Status}";
                continue;
            }
            var actual = element.GetValue(property);
            var expected = member.GetValue(source);
            if (actual is string)
                expected = Convert.ToString(expected, CultureInfo.CurrentCulture);
            if (!Equals(actual, expected))
                yield return $"MaterialValue {binding.ParentBinding.Path?.Path}: {actual} != {expected}";
        }
    }

    public static KarlMaterialSample RequireKarlValues(UserControl view)
    {
        var nodes = CaptureSurface.Elements(view).Where(item => item.IsVisible).ToArray();
        var textures = nodes.OfType<ShaderTextureView>().ToArray();
        if (textures.Length != 5 || textures.Any(texture => texture.DataContext is not ShaderTextureViewModel
                { ShouldRenderTexture: true, Path.Length: > 0 }))
            throw new InvalidOperationException("Expected five populated and enabled Karl Franz WSModel texture slots.");
        if (nodes.OfType<TextBox>().Count(box => box.Text == "1" &&
                box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path?.Path is "X.TextValue" or "Y.TextValue") != 2)
            throw new InvalidOperationException("Expected the Karl Franz Blood UV values 1 / 1.");
        var shader = nodes.OfType<ComboBox>().Single().SelectedItem?.ToString()
            ?? throw new InvalidOperationException("The selected native shader is missing.");
        return new KarlMaterialSample(shader, textures.Select(texture => ((ShaderTextureViewModel)texture.DataContext).Path).ToArray());
    }
}

internal sealed record KarlMaterialSample(string Shader, string[] TexturePaths);
