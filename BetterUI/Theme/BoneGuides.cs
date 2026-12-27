using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Editors.Appearance.Theme;

// The native bone model only exposes a parent index. Use WPF's container hierarchy
// to indent the header without moving the selection background or the index column.
public sealed class BoneGuides : FrameworkElement
{
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(nameof(LineBrush),
        typeof(Brush), typeof(BoneGuides), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? LineBrush
    {
        get => (Brush?)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var depth = 0;
        var item = TemplatedParent as TreeViewItem;
        while (item != null && ItemsControl.ItemsControlFromItemContainer(item) is TreeViewItem parent)
        {
            depth++;
            item = parent;
        }
        // Leave space for long names and indices even in a deep finger chain.
        return new Size(Math.Min(depth * 12, Math.Max(0, availableSize.Width - 124)), 0);
    }

    protected override void OnRender(DrawingContext context)
    {
        for (var x = 8; x < ActualWidth; x += 12)
            context.DrawRectangle(LineBrush, null, new Rect(x, -1, 1, ActualHeight + 2));
    }
}
