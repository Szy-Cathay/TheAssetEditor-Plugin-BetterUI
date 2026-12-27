using System.Collections.Specialized;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Rendering;

namespace Editors.Appearance.Compatibility;

// Draw behind the text and over the margin, leaving text selection and folding hit testing to AvalonEdit.
internal sealed class TextEditorGuides(TextEditor editor) : FrameworkElement, IBackgroundRenderer
{
    private double _hoverY = double.NaN;
    private readonly LayoutEdits _margins = new();
    private readonly TextView _view = editor.TextArea.TextView;
    private LineNumberMargin? _numbers;
    private FoldingMargin? _folds;
    private int _caretLine;
    private int _indent;
    private readonly LinearGradientBrush _mask = new()
    {
        MappingMode = BrushMappingMode.Absolute,
        GradientStops =
        {
            new GradientStop(Color.FromArgb(166, 0, 0, 0), 0),
            new GradientStop(Colors.Black, 0),
            new GradientStop(Colors.Black, 1),
            new GradientStop(Color.FromArgb(166, 0, 0, 0), 1),
        },
    };

    public KnownLayer Layer => KnownLayer.Background;

    public void Attach()
    {
        _view.BackgroundRenderers.Add(this);
        _view.VisualLinesChanged += LinesChanged;
        _view.ScrollOffsetChanged += LinesChanged;
        editor.TextArea.Caret.PositionChanged += CaretChanged;
        editor.TextArea.LeftMargins.CollectionChanged += MarginsChanged;
        editor.DocumentChanged += DocumentChanged;
        RefreshMargins();
        _view.Redraw();
    }

    public void Detach()
    {
        editor.DocumentChanged -= DocumentChanged;
        editor.TextArea.LeftMargins.CollectionChanged -= MarginsChanged;
        editor.TextArea.Caret.PositionChanged -= CaretChanged;
        _view.ScrollOffsetChanged -= LinesChanged;
        _view.VisualLinesChanged -= LinesChanged;
        _view.BackgroundRenderers.Remove(this);
        _margins.Restore();
    }

    private void DocumentChanged(object? sender, EventArgs args) => _indent = 0;
    private void MarginsChanged(object? sender, NotifyCollectionChangedEventArgs args) => RefreshMargins();

    private void RefreshMargins()
    {
        _margins.Restore();
        var margins = editor.TextArea.LeftMargins;
        _numbers = margins.OfType<LineNumberMargin>().FirstOrDefault();
        _folds = margins.OfType<FoldingMargin>().FirstOrDefault();
        foreach (var rule in margins.Where(DottedLineMargin.IsDottedLineMargin))
            _margins.Set(rule, VisibilityProperty, Visibility.Collapsed);
        if (_numbers != null)
        {
            _margins.Set(_numbers, MarginProperty, new Thickness(4, 0, 9, 0));
            // ShowLineNumbers installs the foreground binding after inserting the margin.
            var numbers = _numbers;
            if (numbers.IsLoaded)
                NumberInk(numbers);
            else
            {
                void LoadedNumbers(object sender, RoutedEventArgs args) => NumberInk(numbers);
                numbers.Loaded += LoadedNumbers;
                _margins.OnRestore(() => numbers.Loaded -= LoadedNumbers);
            }
            _margins.Set(numbers, OpacityMaskProperty, _mask);
        }
        if (_folds is { } folds)
        {
            _margins.Set(folds, MarginProperty, new Thickness(0, 0, 5, 0));
            _margins.Set(folds, OpacityProperty, 0d);
            folds.MouseMove += Hover;
            folds.MouseLeave += Hover;
            _margins.OnRestore(() =>
            {
                folds.MouseMove -= Hover;
                folds.MouseLeave -= Hover;
            });
        }
        InvalidateVisual();
    }

    private void NumberInk(LineNumberMargin numbers)
    {
        var ink = new Binding(nameof(editor.Foreground)) { Source = editor };
        if (BindingOperations.IsDataBound(numbers, TextElement.ForegroundProperty))
            _margins.Rebind(numbers, TextElement.ForegroundProperty, ink);
        else
            _margins.Bind(numbers, TextElement.ForegroundProperty, ink);
    }

    private void Hover(object sender, System.Windows.Input.MouseEventArgs args)
    {
        _hoverY = args.GetPosition(_view).Y;
        InvalidateVisual();
    }

    private void LinesChanged(object? sender, EventArgs args) => InvalidateVisual();

    private void CaretChanged(object? sender, EventArgs args)
    {
        if (_caretLine == editor.TextArea.Caret.Line) return;
        _view.InvalidateLayer(Layer);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!_view.VisualLinesValid) return;
        _caretLine = editor.TextArea.Caret.Line;
        // Use the existing line-number glyphs, so multi-line and folded selections keep their native geometry.
        if (_numbers is { IsVisible: true })
        {
            var line = _view.GetVisualLine(_caretLine);
            var top = line == null ? -100 : line.VisualTop - _view.VerticalOffset;
            _mask.StartPoint = new Point(0, top);
            _mask.EndPoint = new Point(0, top + _view.DefaultLineHeight);
        }

        if (_folds is not { IsVisible: true, FoldingManager: { } manager } folds ||
            Parent is not Visual parent || !folds.IsDescendantOf(parent))
            return;
        var normal = new Pen((Brush)FindResource("Appearance.Code.LineNumbers"), 1.35) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var hover = new Pen((Brush)FindResource("Appearance.Code.Text"), 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        // AvalonEdit arranges its marker children after this overlay. Use the same visible rows as the text.
        var origin = folds.TranslatePoint(new Point(folds.ActualWidth / 2, 0), this);
        foreach (var line in _view.VisualLines)
        {
            var first = line.FirstDocumentLine;
            var section = manager.GetNextFolding(first.Offset);
            if (section == null || section.StartOffset > first.EndOffset) continue;
            var expanded = !section.IsFolded;
            var y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.TextMiddle) - _view.VerticalOffset;
            var centre = new Point(origin.X, origin.Y + y);
            var a = expanded ? new Vector(-3.5, -1.5) : new Vector(-1.5, -3.5);
            var b = expanded ? new Vector(0, 2) : new Vector(2, 0);
            var c = expanded ? new Vector(3.5, -1.5) : new Vector(-1.5, 3.5);
            var pen = folds.IsMouseOver && Math.Abs(_hoverY - y) <= _view.DefaultLineHeight / 2 ? hover : normal;
            dc.DrawLine(pen, centre + a, centre + b);
            dc.DrawLine(pen, centre + b, centre + c);
        }
    }

    public void Draw(TextView view, DrawingContext dc)
    {
        if (!view.VisualLinesValid || view.Document == null) return;
        var row = (Brush)view.FindResource("Appearance.Code.CurrentLine");
        var guide = new Pen((Brush)view.FindResource("Appearance.Code.Guide"), 1);
        var caret = editor.TextArea.Caret.Line;
        var tabSize = Math.Max(1, editor.Options.IndentationSize);
        foreach (var line in view.VisualLines)
        {
            var first = line.FirstDocumentLine;
            var top = line.VisualTop - view.VerticalOffset;
            if (first.LineNumber <= caret && line.LastDocumentLine.LineNumber >= caret)
                dc.DrawRectangle(row, null, new Rect(0, top, view.ActualWidth, line.Height));

            // Read only the visible lines' leading whitespace. A tab always follows AE's own tab stops.
            int columns = 0;
            for (var i = 0; i < first.Length && i < 512; i++)
            {
                var ch = view.Document.GetCharAt(first.Offset + i);
                if (ch == ' ') columns++;
                else if (ch == '\t') columns += tabSize - columns % tabSize;
                else break;
            }
            if (columns == 0) continue;
            if (_indent == 0) _indent = columns == 2 ? 2 : tabSize;
            for (var column = 0; column < columns; column += _indent)
            {
                var x = Math.Floor(column * view.WideSpaceWidth - view.HorizontalOffset) + 0.5;
                if (x >= view.ActualWidth) break;
                if (x >= 0) dc.DrawLine(guide, new Point(x, top), new Point(x, top + line.Height));
            }
        }
    }
}
