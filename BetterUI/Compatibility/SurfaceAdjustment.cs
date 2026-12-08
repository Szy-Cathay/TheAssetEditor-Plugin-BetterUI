using System.Windows;

namespace Editors.Appearance.Compatibility;

internal sealed record SurfaceAdjustment(DependencyObject Element, DependencyProperty Property, object Original, object Applied)
{
    public static SurfaceAdjustment Apply(DependencyObject element, DependencyProperty property, Action update)
    {
        var original = element.ReadLocalValue(property);
        update();
        return new(element, property, original, element.ReadLocalValue(property));
    }

    public void Restore()
    {
        if (!Equals(Element.ReadLocalValue(Property), Applied))
            return;
        if (Original == DependencyProperty.UnsetValue)
            Element.ClearValue(Property);
        else
            Element.SetValue(Property, Original);
    }
}
