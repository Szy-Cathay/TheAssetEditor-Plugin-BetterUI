using System.Windows;
using System.Windows.Controls.Primitives;

namespace Editors.Appearance.Theme;

public sealed class AudioLanguageGrid : UniformGrid
{
    protected override Size MeasureOverride(Size constraint)
    {
        // Keep the eight language choices in balanced rows as the pane is resized.
        Columns = constraint.Width switch { >= 500 => 4, >= 250 => 2, _ => 1 };
        return base.MeasureOverride(constraint);
    }
}
