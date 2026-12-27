using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Editors.Appearance.Theme;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Search;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

// Only the top-level TextEditorView opts in. Pack editors and other AvalonEdit users keep their own layouts.
internal static class TextEditorPresentation
{
    private static readonly DependencyProperty StyledProperty = DependencyProperty.RegisterAttached(
        "Styled", typeof(bool), typeof(TextEditorPresentation), new PropertyMetadata(false));

    public static bool IsStyled(TextEditor editor) => (bool)editor.GetValue(StyledProperty);

    public static void Attach(DockPanel panel, ThemeStyles theme, LayoutEdits edits)
    {
        var area = panel.Children.OfType<Grid>().Single();
        var editor = area.Children.OfType<TextEditor>().Single();
        EditorContextMenus.TextArea(editor.TextArea, edits);
        var inset = edits.Gate(panel, area);
        inset.Name = "AppearanceTextSurface";
        inset.Padding = new Thickness(8, 9, 3, 4);
        inset.Margin = new Thickness(2, 5, 2, 2);
        inset.CornerRadius = new CornerRadius(8);
        inset.SetResourceReference(Border.BackgroundProperty, "Appearance.Code.Background");
        edits.Set(editor, StyledProperty, true);
        edits.Set(editor, Control.BorderThicknessProperty, new Thickness(0));
        edits.Set(editor, Control.FontWeightProperty, FontWeights.Normal);
        // AvalonEdit derives both its line box and its hit testing from the typeface's em size.
        edits.Set(editor, Control.FontSizeProperty, 15d);

        // WPF Track calculates its minimum grip length from half the corresponding system metric.
        // Scope these to this inset so long TWUI files still have a usable thumb.
        inset.Resources[SystemParameters.VerticalScrollBarButtonHeightKey] = 52d;
        inset.Resources[SystemParameters.HorizontalScrollBarButtonWidthKey] = 52d;
        inset.Resources["Appearance.ScrollSize"] = 12d;

        var guides = new TextEditorGuides(editor) { IsHitTestVisible = false, ClipToBounds = true };
        edits.Add(area, guides, area.Children.Count);
        edits.OnRestore(guides.Detach);
        guides.Attach();
        StyleSearch(editor, theme, edits);
    }

    private static void StyleSearch(TextEditor editor, ThemeStyles theme, LayoutEdits edits)
    {
        // AE installs one panel in the view constructor. It lives in an adorner only while open.
        // Keep the original handler, commands, pattern and result renderer. Do not install a second panel.
        var handler = editor.TextArea.DefaultInputHandler.NestedInputHandlers.OfType<SearchInputHandler>().FirstOrDefault();
        if (handler == null || typeof(SearchInputHandler).GetField("panel", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(handler) is not SearchPanel panel)
            return;

        edits.Set(panel, SearchPanel.LocalizationProperty, new SearchLabels());
        edits.Resource(panel, SearchPanel.MarkerBrushProperty, "Appearance.Code.Match");
        edits.Set(panel, SearchPanel.MarkerPenProperty, null);
        edits.Set(panel, SearchPanel.MarkerCornerRadiusProperty, 3d);
        edits.Set(panel, Control.TemplateProperty, theme.DocumentTemplate("TextSearch"));
    }

    private sealed class SearchLabels : ICSharpCode.AvalonEdit.Search.Localization
    {
        private static string Label(string key) => (string)new LocExtension("Appearance.TextEditor." + key).ProvideValue(null!);
        public string SearchText => Label("Search");
        public string CloseText => Label("Close") + " (Esc)";
        public override string MatchCaseText => Label("MatchCase");
        public override string MatchWholeWordsText => Label("WholeWords");
        public override string UseRegexText => Label("Regex");
        public override string FindNextText => Label("Next") + " (F3)";
        public override string FindPreviousText => Label("Previous") + " (Shift+F3)";
        public override string ErrorText => Label("Error");
        public override string NoMatchesFoundText => Label("NoMatches");
    }
}
