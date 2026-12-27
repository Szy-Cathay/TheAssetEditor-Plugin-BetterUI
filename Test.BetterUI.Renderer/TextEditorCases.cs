using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Search;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckTextEditor(string theme, string name, Window window, UserControl root)
    {
        var issues = new List<string>();
        void Shot(string kind) => CaptureSurface.Save(window, CaptureSurface.Elements(window).ToArray(),
            Path.Combine(output, theme, $"{name}-{kind}.png"));
        var editor = CaptureSurface.Elements(root).OfType<TextEditor>().Single();
        var area = editor.TextArea;
        var actions = area.ContextMenu?.Items.OfType<MenuItem>().ToArray() ?? [];
        if (!actions.Select(item => item.Command).SequenceEqual(new[] { ApplicationCommands.Undo, ApplicationCommands.Redo,
                ApplicationCommands.Cut, ApplicationCommands.Copy, ApplicationCommands.Paste, ApplicationCommands.SelectAll }) ||
            actions.Any(item => item.CommandTarget != area || item.FontWeight != FontWeights.Normal))
            issues.Add("The editing menu must target this document's text area.");
        var view = area.TextView;
        var doc = editor.Document;
        var original = doc.Text;
        var undo = doc.UndoStack;
        var folding = area.LeftMargins.OfType<FoldingMargin>().Single();
        var layout = CaptureSurface.Elements(root).Where(e => e.IsVisible).ToArray();
        if (layout.Any(e => e.Name == "AppearanceDocumentToolDivider") ||
            !layout.OfType<Border>().Any(b => b.Name == "AppearanceTextSurface" && b.CornerRadius.TopLeft >= 6) ||
            layout.OfType<ComboBox>().Single() is not { Height: 28, Margin.Left: >= 6 } ||
            editor.FontSize < 14 || editor.FontWeight != FontWeights.Normal || view.DefaultLineHeight < 17 ||
            area.LeftMargins.Any(m => DottedLineMargin.IsDottedLineMargin(m) && m.IsVisible) ||
            !area.LeftMargins.OfType<LineNumberMargin>().Any(m => m.Margin.Right >= 6 && m.OpacityMask != null))
            issues.Add("Missing text toolbar, margins, current number or readable typography.");
        if (name == "TextEditor-Twui")
        {
            var grip = layout.OfType<ScrollBar>().First(s => s.Orientation == Orientation.Vertical);
            if (CaptureSurface.Elements(grip).OfType<Thumb>().Single().ActualHeight < 20)
                issues.Add("Long-document thumb is too small.");
            editor.ScrollToLine(150);
            editor.TextArea.Caret.Line = 150;
            CaptureSurface.Pump();
            Shot("Scrolled");
            editor.ScrollToHome();
            editor.CaretOffset = 0;
        }
        // Wait for AE's own deferred folding pass. Do not install a test folding manager.
        var timer = Stopwatch.StartNew();
        while (!folding.FoldingManager.AllFoldings.Any() && timer.ElapsedMilliseconds < 4100)
            CaptureSurface.Pump();
        CaptureSurface.Pump();
        var markers = VisualTreeHelper.GetChildrenCount(folding);
        if (markers == 0 || folding.Opacity != 0) issues.Add("Missing native fold targets or chevron overlay.");
        if (name != "TextEditor-Twui")
        {
            var section = folding.FoldingManager.AllFoldings.First(f => doc.GetLineByOffset(f.StartOffset).LineNumber == 3);
            section.IsFolded = true;
            area.Caret.Line = 9;
            CaptureSurface.Pump();
            var target = new Point(folding.ActualWidth / 2, view.DefaultLineHeight * 2.5);
            if (VisualTreeHelper.HitTest(folding, target)?.VisualHit?.GetType().Name != "FoldingMarginMarker")
                issues.Add("Missing native fold hit target on the third line.");
            var guides = CaptureSurface.Elements(root).Single(e => e.GetType().Name == "TextEditorGuides");
            var centre = folding.TranslatePoint(target, guides);
            if (VisualTreeHelper.GetDrawing(guides)?.Children.OfType<GeometryDrawing>()
                .Any(d => (centre - new Point(d.Bounds.X + d.Bounds.Width / 2, d.Bounds.Y + d.Bounds.Height / 2)).Length < 4) != true)
                issues.Add("Chevron does not coincide with the native marker.");
            Shot("Folded");
            section.IsFolded = false;
            editor.Select(0, 0);
            editor.CaretOffset = 0;
            CaptureSurface.Pump();
            if (!ApplicationCommands.Find.CanExecute(null, area)) issues.Add("Original find command disabled.");
            ApplicationCommands.Find.Execute(null, area);
            CaptureSurface.Pump();
            var search = CaptureSurface.Elements(window).OfType<SearchPanel>().Single(p => p.IsVisible);
            var input = (TextBox)search.Template.FindName("PART_searchTextBox", search);
            input.SetCurrentValue(TextBox.TextProperty, "clip");
            CaptureSurface.Pump();
            if (search.SearchPattern != "clip" || search.MarkerCornerRadius < 2 ||
                search.Template.FindName("AppearanceFindBar", search) is not Border ||
                CaptureSurface.Elements(search).OfType<ToggleButton>().Count() != 3)
                issues.Add("Search textbox, options or marker style not applied.");
            Shot("Find");
            var next = CaptureSurface.Elements(search).OfType<Button>().Single(b => b.Command == SearchCommands.FindNext);
            var offset = editor.SelectionStart;
            if (!next.IsEnabled) issues.Add("Next matching result disabled.");
            SearchCommands.FindNext.Execute(null, input);
            CaptureSurface.Pump();
            if (offset == editor.SelectionStart || editor.SelectedText != "clip") issues.Add("Native search navigation failed.");
            SearchCommands.CloseSearchPanel.Execute(null, input);
            CaptureSurface.Pump();
            if (!search.IsClosed) issues.Add("Native search close failed.");
            editor.Select(0, 0);
            area.Caret.Line = 5;
            CaptureSurface.Pump();
        }
        if (editor.Document != doc || doc.Text != original || editor.Document.UndoStack != undo || editor.SyntaxHighlighting?.Name != "XML")
            issues.Add("Presentation or search replaced the text, document, undo stack or syntax definition.");
        Console.WriteLine($"TEXT {theme}/{name} height={view.DefaultLineHeight:0.0} folds={markers} " + string.Join(" ", issues));
        _runtimeChecks.Add(new NativeLayoutResult(theme, "Text controls " + name, issues.ToArray()));
    }
}
