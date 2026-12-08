using System.Windows.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Editors.Appearance.Compatibility;

namespace Test.Appearance;

[Apartment(ApartmentState.STA)]
public class LayoutEditsTests
{
    [Test]
    public void Resource_override_retains_the_local_expression_and_restores_live_lookup()
    {
        var parent = new Grid();
        parent.Resources["Header"] = Brushes.White;
        var header = new DockPanel();
        parent.Children.Add(header);
        header.SetResourceReference(Panel.BackgroundProperty, "Header");
        var original = header.ReadLocalValue(Panel.BackgroundProperty);
        var edits = new LayoutEdits();

        Assert.That(header.Background, Is.SameAs(Brushes.White));
        edits.OverrideResourceValue(header, Panel.BackgroundProperty, Brushes.Transparent);
        Assert.That(header.Background, Is.SameAs(Brushes.Transparent));
        Assert.That(DependencyPropertyHelper.GetValueSource(header, Panel.BackgroundProperty).IsExpression, Is.True);

        edits.Restore();
        Assert.That(header.ReadLocalValue(Panel.BackgroundProperty), Is.SameAs(original));
        Assert.That(header.Background, Is.SameAs(Brushes.White));
        parent.Resources["Header"] = Brushes.Black;
        Assert.That(header.Background, Is.SameAs(Brushes.Black));

        var binding = new Binding(nameof(Panel.Background)) { Source = parent };
        BindingOperations.SetBinding(header, Panel.BackgroundProperty, binding);
        edits.OverrideResourceValue(header, Panel.BackgroundProperty, Brushes.Transparent);
        Assert.That(BindingOperations.GetBindingBase(header, Panel.BackgroundProperty), Is.SameAs(binding));
    }

    [Test]
    public void Removing_inspector_gates_restores_child_order_and_the_original_binding()
    {
        var parent = new Grid();
        var first = new TextBox();
        var second = new TextBox();
        var last = new Button();
        var source = new TextBlock { Text = "original" };
        var binding = new Binding(nameof(TextBlock.Text)) { Source = source };
        BindingOperations.SetBinding(first, TextBox.TextProperty, binding);
        Grid.SetRow(first, 2);
        Grid.SetColumnSpan(first, 2);
        parent.Children.Add(first);
        parent.Children.Add(second);
        parent.Children.Add(last);

        var edits = new LayoutEdits();
        var gate = edits.Gate(parent, first);
        edits.Gate(parent, second).Visibility = Visibility.Collapsed;
        Assert.Multiple(() =>
        {
            Assert.That(gate.Child, Is.SameAs(first));
            Assert.That(Grid.GetRow(gate), Is.EqualTo(2));
            Assert.That(Grid.GetColumnSpan(gate), Is.EqualTo(2));
        });
        edits.Restore();
        edits.Restore();
        Assert.Multiple(() =>
        {
            Assert.That(parent.Children.Cast<UIElement>(), Is.EqualTo(new UIElement[] { first, second, last }));
            Assert.That(BindingOperations.GetBindingBase(first, TextBox.TextProperty), Is.SameAs(binding));
            Assert.That(first.Text, Is.EqualTo("original"));
        });
    }
}
