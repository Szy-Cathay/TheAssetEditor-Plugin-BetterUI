using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Shared.Core.Misc;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckKeyframe(string theme, FrameworkElement host)
    {
        string Label(string key) => _language.Get("Appearance.Keyframe." + key);
        void Save(string state) => CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(),
            Path.Combine(output, theme, $"Keyframe-{state}.png"));
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        void Page(int index)
        {
            tabs.SelectedIndex = index;
            CaptureSurface.Pump();
        }

        var buttons = CaptureSurface.Elements(Named<Border>(host, "AppearanceAnimationFooter")).OfType<Button>().ToArray();
        if (buttons.Length != 2 || buttons.Any(b => b.FontWeight != FontWeights.Normal) ||
            Math.Abs(buttons[0].ActualWidth - buttons[1].ActualWidth) > 1 || buttons[0].ActualHeight != buttons[1].ActualHeight)
            throw new InvalidOperationException("Keyframe save actions do not match.");

        var duration = Named<TextBox>(host, "AppearanceKeyframeDuration");
        var original = duration.Text;
        if (duration.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Mode != BindingMode.TwoWay ||
            duration.Template.FindName("Duration", duration) is not TextBlock display ||
            display.Text != float.Parse(original).ToString("F3") || duration.ToolTip as string != original)
            throw new InvalidOperationException("The duration readout lost the original editable value.");
        var precise = 5.200024f.ToString();
        duration.SetCurrentValue(TextBox.TextProperty, precise);
        CaptureSurface.Pump();
        if (display.Text != 5.2f.ToString("F3") || duration.Text != precise || duration.ToolTip as string != precise)
            throw new InvalidOperationException("Rounding changed the full duration.");
        duration.SetCurrentValue(TextBox.TextProperty, original);

        var summary = Named<TextBlock>(host, "AppearanceSelectedBones");
        var help = Named<Expander>(host, "AppearanceKeyframeHelp");
        if (help.IsExpanded || summary.Text != Label("Off") ||
            summary.GetBindingExpression(TextBlock.TextProperty)?.ResolvedSource is not NotifyAttr<string> names)
            throw new InvalidOperationException("Unexpected initial bone selection or help.");
        var initial = names.Value;
        try
        {
            names.Value = _language.Get("AnimationKeyframeEditor.SelectedBones.None");
            CaptureSurface.Pump();
            if (summary.Text != Label("None") || summary.ToolTip != null)
                throw new InvalidOperationException("Empty and inactive bone selections should be distinct.");
            names.Value = "spine_01, spine_02, spine_03";
            help.IsExpanded = true;
            CaptureSurface.Pump();
            if (summary.Text != string.Format(Label("Multiple"), 3) || summary.ToolTip as string != names.Value ||
                help.Content is not TextBlock { IsVisible: true, Text.Length: > 0 })
                throw new InvalidOperationException("Bone names or the original instructions were lost.");
            Save("Bones");
        }
        finally
        {
            help.IsExpanded = false;
            names.Value = initial;
        }

        Page(2);
        var reuse = Named<ScrollViewer>(host, "AppearanceReusePage");
        var slider = CaptureSurface.Elements(reuse).OfType<Slider>().Single();
        var start = slider.Value;
        try
        {
            reuse.ScrollToEnd();
            slider.SetCurrentValue(RangeBase.ValueProperty, 0.4);
            CaptureSurface.Pump();
            if (Named<TextBlock>(host, "AppearanceKeyframePercent").Text != "40%" ||
                !BindingOperations.IsDataBound(slider, RangeBase.ValueProperty))
                throw new InvalidOperationException("Interpolation is not following the native slider.");
            Save("Interpolation");
        }
        finally
        {
            slider.SetCurrentValue(RangeBase.ValueProperty, start);
            reuse.ScrollToTop();
        }

        Page(0);
        var scene = Named<ScrollViewer>(host, "AppearanceScenePage");
        var modes = CaptureSurface.Elements(scene).OfType<RadioButton>().Where(r => r.GroupName == "KeyframeScene").ToArray();
        var fragment = CaptureSurface.Elements(scene).OfType<ComboBox>().Single(c => c.DisplayMemberPath == "FileName");
        if (fragment.GetBindingExpression(ComboBox.TextProperty)?.ParentBinding.Mode != BindingMode.TwoWay ||
            fragment.Template.FindName("PART_EditableTextBox", fragment) is not TextBox editor ||
            editor.Template.FindName("Path", editor) is not ContentPresenter)
            throw new InvalidOperationException("The fragment filter lost its editor or file label.");
        var mesh = CaptureSurface.Elements(scene).OfType<TextBox>().Single(t =>
            t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Data.MeshName.Value");
        var skeleton = CaptureSurface.Elements(scene).OfType<Expander>().Single(t => t.Header is string s && s.Contains('\\'));
        if (skeleton.ToolTip is not string full || !full.Contains((string)skeleton.Header) ||
            !CaptureSurface.Elements(skeleton).OfType<TextBlock>().Any(t => t.Text == Path.GetFileNameWithoutExtension((string)skeleton.Header)))
            throw new InvalidOperationException("Skeleton file label or full path is missing.");
        if (mesh.ToolTip is not string tip || !tip.Contains(mesh.Text) ||
            mesh.Template.FindName("Path", mesh) is not ContentPresenter { IsVisible: true } path ||
            string.Concat(CaptureSurface.Elements(path).OfType<TextBlock>().Select(t => t.Text).Reverse()) != Path.GetFileName(mesh.Text))
            throw new InvalidOperationException("Scene file label or full path is missing.");
        try
        {
            modes[1].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            CaptureSurface.Pump();
            foreach (var key in new[] { "Rider", "Mount" })
                if (!CaptureSurface.Elements(scene).OfType<TextBlock>().Any(t => t.IsVisible && t.Text.StartsWith(Label(key))))
                    throw new InvalidOperationException("Missing localized scene card " + key);
            Save("Mounted");
        }
        finally
        {
            modes[0].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            Page(1);
        }
        if (duration.Text != original)
            throw new InvalidOperationException("Changing pages rewrote the duration.");
    }
}
