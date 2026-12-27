using System.Windows;
using System.Windows.Controls;

namespace Editors.Appearance.Theme;

public sealed class ToolBandPanel : DockPanel
{
    protected override Size MeasureOverride(Size constraint)
    {
        // Measuring the items can reveal the already measured overflow button.
        // Reserve its slot in the same pass, including when the window is resized.
        var slot = Children[0];
        var before = slot.Visibility;
        var size = base.MeasureOverride(constraint);
        return slot.Visibility == before ? size : base.MeasureOverride(constraint);
    }
}
