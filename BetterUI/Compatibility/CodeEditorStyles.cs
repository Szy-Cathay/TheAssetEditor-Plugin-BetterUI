using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using Serilog;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

internal sealed class CodeEditorStyles
{
    private readonly ILogger _logger = Logging.Create<CodeEditorStyles>();
    private readonly Dictionary<TextEditor, EditorColours> _attached = [];
    private CodePalette? _palette;

    public Style CreateStyle()
    {
        var style = new Style(typeof(TextEditor));
        style.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent, new RoutedEventHandler(Loaded)));
        style.Setters.Add(new EventSetter(FrameworkElement.UnloadedEvent, new RoutedEventHandler(Unloaded)));
        style.Seal();
        return style;
    }

    public void Apply(CodePalette palette)
    {
        var initial = _palette == null;
        _palette = palette;
        if (initial)
        {
            foreach (Window window in Application.Current.Windows)
                foreach (var editor in EditorSurfaceStyles.Descendants(window).OfType<TextEditor>())
                    Track(editor);
        }
        else
        {
            foreach (var editor in _attached.Values)
                editor.Recolour(palette);
        }
    }

    public void Restore()
    {
        _palette = null;
        foreach (var editor in _attached.Values)
            editor.Restore();
        _attached.Clear();
    }

    private void Loaded(object sender, RoutedEventArgs args) => Track((TextEditor)sender);

    private void Unloaded(object sender, RoutedEventArgs args)
    {
        if (_attached.Remove((TextEditor)sender, out var colours))
            colours.Restore();
    }

    private void Track(TextEditor editor)
    {
        if (_palette is not { } palette || _attached.ContainsKey(editor))
            return;
        var colours = new EditorColours(editor, palette);
        try
        {
            colours.Attach();
            _attached.Add(editor, colours);
        }
        catch (Exception error)
        {
            colours.Restore();
            _logger.Here().Error(error, "Could not apply the code editor palette");
        }
    }

    private sealed class EditorColours(TextEditor editor, CodePalette palette)
    {
        private readonly List<SurfaceAdjustment> _colours = [];
        private readonly SyntaxColours _transform = new(editor, palette);

        public void Attach()
        {
            Use(editor, Control.BackgroundProperty, "Appearance.Code.Background");
            Use(editor, Control.ForegroundProperty, "Appearance.Code.Text");
            Use(editor, Control.BorderBrushProperty, "Appearance.Border");
            Use(editor, TextEditor.LineNumbersForegroundProperty, "Appearance.Code.LineNumbers");
            Use(editor.TextArea, TextArea.SelectionBrushProperty, "Appearance.Selected");
            Use(editor.TextArea, TextArea.SelectionForegroundProperty, "Appearance.Code.Text");
            Use(editor.TextArea, TextArea.SelectionBorderProperty, "Appearance.Code.SelectionBorder");

            var transformers = editor.TextArea.TextView.LineTransformers;
            // AvalonEdit inserts each newly selected language's colorizer at zero.
            // Our pass runs after syntax highlighting and before the selection transformer.
            transformers.Insert(transformers.FirstOrDefault() is HighlightingColorizer ? 1 : 0, _transform);
        }

        public void Recolour(CodePalette updated)
        {
            _transform.Palette = updated;
            editor.TextArea.TextView.Redraw();
        }

        public void Restore()
        {
            editor.TextArea.TextView.LineTransformers.Remove(_transform);
            foreach (var change in _colours)
                change.Restore();
            _colours.Clear();
        }

        private void Use(FrameworkElement element, DependencyProperty property, string key)
        {
            if (BindingOperations.IsDataBound(element, property) || element.ReadLocalValue(property) != DependencyProperty.UnsetValue &&
                DependencyPropertyHelper.GetValueSource(element, property).IsExpression)
                return;
            _colours.Add(SurfaceAdjustment.Apply(element, property, () => element.SetResourceReference(property, key)));
        }
    }

    private sealed class SyntaxColours(TextEditor editor, CodePalette palette) : IVisualLineTransformer
    {
        public CodePalette Palette { get; set; } = palette;

        public void Transform(ITextRunConstructionContext context, IList<VisualLineElement> elements)
        {
            var normal = editor.Foreground as SolidColorBrush;
            var document = TextEditorPresentation.IsStyled(editor);
            var xml = document && editor.SyntaxHighlighting?.Name == "XML";
            foreach (var element in elements)
            {
                var run = element.TextRunProperties;
                if (document && run.Typeface is { } face && face.Weight != FontWeights.Normal)
                    run.SetTypeface(new Typeface(face.FontFamily, face.Style, FontWeights.Normal, face.Stretch));
                if (run.ForegroundBrush is SolidColorBrush { Color: var color } && color != normal?.Color)
                    run.SetForegroundBrush(xml ? Palette.MapXml(color) : Palette.MapSyntax(color));
            }
        }
    }
}
