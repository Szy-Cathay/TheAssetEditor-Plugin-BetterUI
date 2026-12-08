using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;

namespace Editors.Appearance.Compatibility;

internal sealed class LayoutEdits
{
    private static readonly ControlTemplate EmptyValidationTemplate = new();
    private readonly List<Action> _undo = [];
    private readonly HashSet<(DependencyObject, DependencyProperty)> _properties = [];

    public void Set(DependencyObject element, DependencyProperty property, object? value) =>
        Change(element, property, () => element.SetValue(property, value));

    public void Resource(FrameworkElement element, DependencyProperty property, string resource) =>
        Change(element, property, () => element.SetResourceReference(property, resource));

    public void Bind(DependencyObject element, DependencyProperty property, BindingBase binding) =>
        Change(element, property, () => BindingOperations.SetBinding(element, property, binding));

    public void SubstituteBinding(DependencyObject element, DependencyProperty property, object value)
    {
        if (BindingOperations.GetBindingBase(element, property) is not { } original || !_properties.Add((element, property)))
            return;
        _undo.Add(() => BindingOperations.SetBinding(element, property, original));
        element.SetValue(property, value);
    }

    public void OverrideResourceValue(DependencyObject element, DependencyProperty property, object value)
    {
        var local = element.ReadLocalValue(property);
        if (local == DependencyProperty.UnsetValue || !DependencyPropertyHelper.GetValueSource(element, property).IsExpression)
        {
            Set(element, property, value);
            return;
        }
        if (BindingOperations.IsDataBound(element, property) || !_properties.Add((element, property)))
            return;

        // Keep the original resource expression attached. WPF's internal expressions are not reusable.
        _undo.Add(() =>
        {
            // ReadLocalValue exposes the current override until the expression is invalidated.
            if (Equals(element.ReadLocalValue(property), value) && !BindingOperations.IsDataBound(element, property) &&
                DependencyPropertyHelper.GetValueSource(element, property).IsExpression)
                element.InvalidateProperty(property);
        });
        element.SetCurrentValue(property, value);
    }

    public void UseTemplateValidation(TextBox input)
    {
        Set(input, Validation.ErrorTemplateProperty, null);
        if (!Validation.GetHasError(input))
            return;

        if (Refresh())
            return;
        input.LayoutUpdated += AfterLayout;
        OnRestore(() => input.LayoutUpdated -= AfterLayout);

        void AfterLayout(object? sender, EventArgs args)
        {
            if (Refresh())
                input.LayoutUpdated -= AfterLayout;
        }

        bool Refresh()
        {
            if (AdornerLayer.GetAdornerLayer(input) == null)
                return false;
            if (Validation.GetErrorTemplate(input) == null && Validation.GetHasError(input))
            {
                // Changing an error template before a view joins the adorner layer can leave the native
                // adorner attached. Let WPF detach it with the layer available.
                input.SetCurrentValue(Validation.ErrorTemplateProperty, EmptyValidationTemplate);
                input.SetCurrentValue(Validation.ErrorTemplateProperty, null);
            }
            return true;
        }
    }

    public void Collapse(FrameworkElement element)
    {
        if (element.GetBindingExpression(UIElement.VisibilityProperty) is { } visibility)
        {
            var original = element.Visibility;
            element.SetCurrentValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            _undo.Add(() =>
            {
                element.SetCurrentValue(UIElement.VisibilityProperty, original);
                visibility.UpdateTarget();
            });
        }
        else
            Set(element, UIElement.VisibilityProperty, Visibility.Collapsed);
    }

    private void Change(DependencyObject element, DependencyProperty property, Action update)
    {
        var local = element.ReadLocalValue(property);
        if (_properties.Contains((element, property)) || BindingOperations.IsDataBound(element, property) ||
            local != DependencyProperty.UnsetValue && DependencyPropertyHelper.GetValueSource(element, property).IsExpression)
            return;
        var adjustment = SurfaceAdjustment.Apply(element, property, update);
        _properties.Add((element, property));
        _undo.Add(adjustment.Restore);
    }

    public void Add(Panel panel, FrameworkElement element, int index)
    {
        panel.Children.Insert(index, element);
        _undo.Add(() => panel.Children.Remove(element));
    }

    public void Remove(Panel panel, FrameworkElement element)
    {
        var index = panel.Children.IndexOf(element);
        panel.Children.RemoveAt(index);
        _undo.Add(() => panel.Children.Insert(index, element));
    }

    public void Move(Panel origin, Panel destination, FrameworkElement element, int index)
    {
        var slot = origin.Children.IndexOf(element);
        origin.Children.RemoveAt(slot);
        _undo.Add(() =>
        {
            destination.Children.Remove(element);
            origin.Children.Insert(slot, element);
        });
        destination.Children.Insert(index, element);
    }

    public void InsertItem(ItemsControl owner, object item, int index)
    {
        owner.Items.Insert(index, item);
        _undo.Add(() => owner.Items.Remove(item));
    }

    public void RemoveItem(ItemsControl owner, object item)
    {
        var slot = owner.Items.IndexOf(item);
        owner.Items.RemoveAt(slot);
        _undo.Add(() => owner.Items.Insert(slot, item));
    }

    public void MoveItem(ItemsControl origin, ItemsControl destination, object item, int index)
    {
        RemoveItem(origin, item);
        InsertItem(destination, item, index);
    }

    public void ReplaceResourceReference(FrameworkElement element, DependencyProperty property, string originalKey, object? value)
    {
        if (!_properties.Add((element, property)))
            return;
        _undo.Add(() => element.SetResourceReference(property, originalKey));
        if (value == null)
            element.ClearValue(property);
        else
            element.SetValue(property, value);
    }

    public void Replace(Panel parent, FrameworkElement original, FrameworkElement replacement)
    {
        var slot = parent.Children.IndexOf(original);
        _undo.Add(() =>
        {
            parent.Children.Remove(replacement);
            if (!parent.Children.Contains(original))
                parent.Children.Insert(slot, original);
        });
        parent.Children.RemoveAt(slot);
        parent.Children.Insert(slot, replacement);
    }

    public Border Gate(Panel parent, FrameworkElement element)
    {
        var slot = parent.Children.IndexOf(element);
        var gate = new Border { Name = "AppearanceInspectorSection", Focusable = false };
        DockPanel.SetDock(gate, DockPanel.GetDock(element));
        Grid.SetColumn(gate, Grid.GetColumn(element));
        Grid.SetRow(gate, Grid.GetRow(element));
        Grid.SetColumnSpan(gate, Grid.GetColumnSpan(element));
        Grid.SetRowSpan(gate, Grid.GetRowSpan(element));
        parent.Children.RemoveAt(slot);
        _undo.Add(() =>
        {
            gate.Child = null;
            var gateIndex = parent.Children.IndexOf(gate);
            if (gateIndex >= 0)
            {
                parent.Children.RemoveAt(gateIndex);
                parent.Children.Insert(gateIndex, element);
            }
            else
                parent.Children.Insert(slot, element);
        });
        gate.Child = element;
        parent.Children.Insert(slot, gate);
        return gate;
    }

    public void WrapContent(ContentControl owner, Panel wrapper)
    {
        var original = (FrameworkElement)owner.Content;
        owner.Content = wrapper;
        wrapper.Children.Add(original);
        _undo.Add(() =>
        {
            wrapper.Children.Remove(original);
            owner.Content = original;
        });
    }

    public void MoveToContent(Panel origin, ContentControl destination, FrameworkElement element) =>
        MoveToSlot(origin, element, value => destination.Content = value);

    public void MoveToChild(Panel origin, Decorator destination, FrameworkElement element) =>
        MoveToSlot(origin, element, value => destination.Child = value);

    private void MoveToSlot(Panel origin, FrameworkElement element, Action<FrameworkElement?> setChild)
    {
        var slot = origin.Children.IndexOf(element);
        origin.Children.RemoveAt(slot);
        _undo.Add(() =>
        {
            setChild(null);
            origin.Children.Insert(slot, element);
        });
        setChild(element);
    }

    public void OnRestore(Action undo) => _undo.Add(undo);

    public void RemoveResource(ResourceDictionary dictionary, object key)
    {
        if (!dictionary.Contains(key))
            return;
        var original = dictionary[key];
        dictionary.Remove(key);
        _undo.Add(() => dictionary[key] = original);
    }

    public void Restore()
    {
        while (_undo.Count > 0)
        {
            var undo = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            undo();
        }
        _properties.Clear();
    }
}
