using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Shared.Core.ToolCreation;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes;
using Path = System.IO.Path;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private string PackLabel(string key) => _language.Get("Appearance.AnimationPack." + key);

    private void CheckEmptyAnimationPack(string theme, UserControl root)
    {
        var hint = CaptureSurface.Elements(root).OfType<TextBlock>().Single(t => t.Name == "AppearanceAnimationPackHint");
        if (!hint.IsVisible || hint.Text != PackLabel("Empty") ||
            !CaptureSurface.Elements(_main).OfType<TextBlock>().Any(t =>
                ReferenceEquals(t.DataContext, root.DataContext) && t.Text == PackLabel("Title")))
            throw new InvalidOperationException("Missing empty animation pack hint or localized tab.");
        SavePackState(theme, "Empty");
    }

    private void SavePackState(string theme, string state) =>
        CaptureSurface.Save(_main, CaptureSurface.Elements(_main).ToArray(), Path.Combine(output, theme, $"AnimationPack-{state}.png"));

    private void CheckAnimationPack(string theme, IEditorInterface editor, UserControl root, UserControl embedded,
        bool detailed, List<string> issues)
    {
        var items = EditorFixtures.AnimationPackItems(editor);
        var file = items.PossibleValues.First();
        var unknown = items.PossibleValues.Single(item => item.IsUnknownFile);
        var nodes = CaptureSurface.Elements(root).ToArray();
        var list = nodes.OfType<ListView>().Single();
        var filter = nodes.OfType<TextBox>().Single(t =>
            t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "AnimationPackItems.Filter");
        var heading = nodes.OfType<TextBlock>().Single(t => t.Name == "AppearanceAnimationPackCount");
        var hint = nodes.OfType<TextBlock>().Single(t => t.Name == "AppearanceAnimationPackHint");
        var band = nodes.OfType<ToolBar>().Single();
        var apply = band.Items.OfType<Button>().Single(b =>
            b.GetBindingExpression(ButtonBase.CommandProperty)?.ParentBinding.Path.Path == "SaveCommand");
        var save = nodes.OfType<Menu>().Single().Items.OfType<MenuItem>().Single().Items.OfType<MenuItem>()
            .Single(m => m.GetBindingExpression(MenuItem.CommandProperty)?.ParentBinding.Path.Path == "SaveActionCommand");
        if (band.HasOverflowItems || !apply.IsVisible || apply.Command == null || apply.ToolTip as string != PackLabel("ApplyHelp") ||
            !CaptureSurface.Elements(apply).OfType<TextBlock>().Any(t => t.Text == PackLabel("Apply")) ||
            save.Command == null || save.Command == apply.Command || save.Header as string != PackLabel("Save"))
            issues.Add("File apply and animation pack save commands are not distinct or correctly labelled.");
        if (heading.Text != "2" || !embedded.IsVisible || hint.Text != "" ||
            nodes.Any(n => n.Name == "AppearanceDocumentToolDivider" || n.Name == "AppearanceVisualListSelectionPill") ||
            !nodes.OfType<TextBlock>().Any(t => t.Text == PackLabel("Files") && t.FontWeight == FontWeights.Normal) ||
            !nodes.OfType<TextBlock>().Any(t => t.Name == "PackName" && t.Text == "appearance_qa") ||
            !nodes.OfType<Grid>().Any(g => Equals(g.ToolTip, file.FileName)) ||
            !nodes.OfType<TextBlock>().Any(t => t.Text == "unsupported" && Equals(t.Foreground, root.TryFindResource("Appearance.Muted"))))
            issues.Add("Unexpected file label, tooltip, count, unsupported colour or extra decoration.");
        if (!detailed) return;

        var fragment = new AnimationFragmentFile { FileName = "animations/test/very_long_fragment_filename_for_checking_ellipsis.anim_fragment" };
        var path = file.FileName;
        var changed = file.IsChanged.Value;
        try
        {
            items.PossibleValues.Add(fragment);
            items.RefreshFilter();
            items.SelectedItem = file;
            file.IsChanged.Value = true;
            CaptureSurface.Pump();
            var rows = CaptureSurface.Elements(list).ToArray();
            if (heading.Text != "3" || !rows.OfType<Ellipse>().Any(dot => dot.Name == "PackDirty" && dot.IsVisible &&
                    ReferenceEquals(dot.DataContext, file) && Equals(dot.Fill, root.TryFindResource("Appearance.DirtyDot"))) ||
                rows.OfType<System.Windows.Shapes.Path>().Where(p => p.Name == "PackType").Select(p => p.Data.ToString()).Distinct().Count() != 3 ||
                !rows.OfType<TextBlock>().Any(t => t.Text == ".anim_fragment" && t.IsVisible))
                issues.Add("Missing typed animation icons, file extension or native change indicator.");
            SavePackState(theme, "Types");
            file.IsChanged.Value = false;
            items.SelectedItem = unknown;
            CaptureSurface.Pump();
            if (hint.Text != PackLabel("Unsupported") || embedded.IsVisible ||
                rows.OfType<Ellipse>().Any(dot => dot.Name == "PackDirty" && dot.IsVisible))
                issues.Add("The unsupported file did not replace the editor or a stale change marker remains.");
            SavePackState(theme, "Unsupported");
            items.SelectedItem = null;
            CaptureSurface.Pump();
            if (hint.Text != PackLabel("Empty") || embedded.IsVisible)
                issues.Add("Clearing the selection left stale editor content.");
            var clear = nodes.OfType<Button>().Single(b => b.Name == "AppearanceAnimationPackClear");
            filter.SetCurrentValue(TextBox.TextProperty, @"battle/bin/.*\.bin$");
            CaptureSurface.Pump();
            if (!clear.IsVisible || heading.Text != "1" || list.Items.Count != 1 || list.Items[0] != file)
                issues.Add("Filtering the full path did not update the displayed count.");
            clear.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CaptureSurface.Pump();
            if (clear.IsVisible || items.Filter != "" || heading.Text != "3" || file.FileName != path)
                issues.Add("Clearing the filter changed a file path or failed to restore all rows.");
            foreach (var language in new[] { "en", "fr", "cn" })
            {
                SetEnabled(false);
                _language.LoadLanguage(language);
                SetEnabled(true);
                var visible = CaptureSurface.Elements(root).OfType<TextBlock>().Where(t => t.IsVisible).ToArray();
                if (filter.Tag as string != PackLabel("Search") || !visible.Any(t => t.Text == PackLabel("Files")) ||
                    !visible.Any(t => t.Text == PackLabel("Empty")) || save.Header as string != PackLabel("Save"))
                    issues.Add($"Missing animation pack translations for {language}.");
                items.SelectedItem = file;
                CaptureSurface.Pump();
                if (!embedded.IsVisible || !CaptureSurface.Elements(apply).OfType<TextBlock>().Any(t => t.Text == PackLabel("Apply")))
                    issues.Add($"Apply button did not return in {language}.");
                SavePackState(theme, language);
                items.SelectedItem = null;
                CaptureSurface.Pump();
            }
        }
        finally
        {
            file.IsChanged.Value = changed;
            items.PossibleValues.Remove(fragment);
            items.Filter = "";
            items.RefreshFilter();
            items.SelectedItem = file;
            _language.LoadLanguage("cn");
            CaptureSurface.Pump();
        }
    }
}
