using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Material.Icons.WPF;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckRider(string theme, FrameworkElement host, string language = "cn")
    {
        string Text(string key) => _language.Get("Appearance.AnimationEditors." + key);
        var tabs = Named<TabControl>(host, "AppearanceAnimationTabs");
        var work = Named<ScrollViewer>(host, "AppearanceRiderBody");
        var modes = CaptureSurface.Elements(work).OfType<TabControl>().Single();
        var headers = modes.Items.OfType<TabItem>().ToArray();
        var help = Named<Expander>(work, "AppearanceRiderHelp");
        var panel = Named<Border>(host, "AppearanceEditorHostSidebarCard");
        var issues = new List<string>();
        void CapturePanel(string state)
        {
            var nodes = CaptureSurface.Elements(panel).Where(e => e.IsVisible).ToArray();
            if (nodes.OfType<TextBlock>().Any(t => t.FontWeight != FontWeights.Normal))
                issues.Add("Unexpected emphasis on " + state);
            if (nodes.OfType<TextBlock>().Any(t => t.Text.Contains("Rider 面板") || t.Text.Contains("Mount 面板")))
                issues.Add("Untranslated panel reference on " + state);
            if (language != "cn")
                state = language + "-" + state;
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), BoundsInMain(panel),
                Path.Combine(output, theme, $"Rider-{state}.png"), magnification: 1);
        }

        if (tabs.SelectedIndex != 1 || help.IsExpanded || modes.SelectedIndex != 0 ||
            headers.Any(h => Math.Abs(h.ActualWidth - headers[0].ActualWidth) > 1))
            issues.Add("Wrong default mode, help state or mode widths.");
        try
        {
            for (var i = 0; i < 3; i++)
            {
                modes.SetCurrentValue(Selector.SelectedIndexProperty, i);
                CaptureSurface.Pump();
                var fields = CaptureSurface.Elements(modes).Where(e => e.IsVisible).ToArray();
                var group = fields.OfType<Expander>().Single(e => e.Header is TextBlock t &&
                    t.Text == _language.Get("MountAnimationCreator.WholeSet"));
                if (group.IsExpanded || !fields.OfType<Expander>().Any(e =>
                        e.IsExpanded && e.Header is TextBlock t && t.Text == Text("RiderSlot")))
                    issues.Add("Wrong initial scope on mode " + i);
                if (i > 0 && !fields.OfType<Button>().Any(b => b.Content is MaterialIcon))
                    issues.Add("Missing technical skeleton browser icon.");
                CapturePanel($"Mode{i}");
                group.SetCurrentValue(Expander.IsExpandedProperty, true);
                CaptureSurface.Pump();
                work.ScrollToBottom();
                CaptureSurface.Pump();
                if (!CaptureSurface.Elements(group).OfType<Button>().Any(b =>
                        b.IsVisible && BindingOperations.IsDataBound(b, UIElement.IsEnabledProperty)))
                    issues.Add("Missing native batch actions on mode " + i);
                CapturePanel($"Batch{i}");
                group.SetCurrentValue(Expander.IsExpandedProperty, false);
                work.ScrollToTop();
                CaptureSurface.Pump();
                var modeTop = BoundsInMain(headers[i]).Top;
                help.SetCurrentValue(Expander.IsExpandedProperty, true);
                CaptureSurface.Pump();
                if (Math.Abs(BoundsInMain(headers[i]).Top - modeTop) > 1)
                    issues.Add("Expanding the instructions moved the mode tabs.");
                if (!CaptureSurface.Elements(help).OfType<TextBlock>().Any(t => t.IsVisible &&
                    t.Text == (i == 2 ? _language.Get("MountAnimationCreator.AttachedRiders.Help") :
                        Text(i == 0 ? "RiderSyncHelp" : "RiderAttachedHelp"))))
                    issues.Add("Help is not following mode " + i);
                CapturePanel($"Help{i}");
                help.SetCurrentValue(Expander.IsExpandedProperty, false);
                CaptureSurface.Pump();
            }
            tabs.SelectedIndex = 2;
            CaptureSurface.Pump();
            var options = CaptureSurface.Elements(Named<ScrollViewer>(host, "AppearanceRiderOutput")).ToArray();
            var prefix = options.OfType<TextBox>().Single(t =>
                t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "SavePrefix.Value");
            var version = options.OfType<ComboBox>().Single();
            if (Math.Abs(version.ActualWidth - prefix.ActualWidth) > 1 ||
                version.GetBindingExpression(Selector.SelectedItemProperty)?.ParentBinding.Mode != BindingMode.TwoWay ||
                !options.OfType<Button>().Any(b => b.Content as string == Text("RiderCopy") && b.ToolTip as string == Text("RiderCopyTip")))
                issues.Add("Output alignment, version binding or copy hint changed.");
            CapturePanel("Output");
            tabs.SelectedIndex = 0;
            CaptureSurface.Pump();
            var labels = CaptureSurface.Elements(Named<ScrollViewer>(host, "AppearanceScenePage")).OfType<TextBlock>()
                .Where(t => t.IsVisible).Select(t => t.Text).ToArray();
            foreach (var field in new[] { "Rider", "Mount" })
                if (!labels.Any(t => t.StartsWith(_language.Get("Appearance.Keyframe." + field))))
                    issues.Add("Missing scene header " + field);
            foreach (var field in new[] { "RiderMesh", "RiderSkeleton", "RiderAnimationFile", "RiderMetaFile", "RiderPersistMeta" })
                if (labels.Count(t => t == Text(field)) != 2)
                    issues.Add("Missing scene label on rider or mount " + field);
            CapturePanel("Scene");
        }
        finally
        {
            tabs.SelectedIndex = 1;
            modes.SetCurrentValue(Selector.SelectedIndexProperty, 0);
            work.ScrollToTop();
            CaptureSurface.Pump();
        }
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Mount animation modes and output" +
            (language == "cn" ? "" : " " + language), issues.ToArray()));
    }
}
