using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using AssetEditor.Views;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Test.Appearance;

public partial class ThemeTests
{
    [Test]
    public void Pack_context_menu_collapses_null_entries_and_restores_the_native_style()
    {
        var main = new MainWindow(_language);
        _app.MainWindow = main;
        Measure(main);
        var browser = LogicalChild<PackFileBrowserView>((Grid)main.FindName("rootGrid"))!;
        var tree = (TreeView)browser.FindName("tvParameters");
        var original = (ContextMenu)tree.Resources["NodeContextMenu"];
        var native = original.ItemContainerStyle;
        Assert.That(_theme.Apply(new AppearanceSettings()).Success, Is.True);
        PumpBindings();
        Assert.That(original.ItemContainerStyle.BasedOn, Is.SameAs(native));
        var entry = new { Name = "Select", Command = System.Windows.Input.ApplicationCommands.SelectAll, ContextMenu = (object?)null };
        var menu = new ContextMenu { ItemContainerStyle = original.ItemContainerStyle, DisplayMemberPath = "Name",
            ItemsSource = new[] { entry, null, entry }, Visibility = Visibility.Visible };
        Measure(menu);
        var rows = Enumerable.Range(0, 3).Select(i => (MenuItem)menu.ItemContainerGenerator.ContainerFromIndex(i)).ToArray();
        Assert.That(rows.Select(r => r.Visibility), Is.EqualTo(new[] { Visibility.Visible, Visibility.Collapsed, Visibility.Visible }));
        Assert.That(rows[2].TranslatePoint(default, menu).Y - rows[0].TranslatePoint(default, menu).Y,
            Is.EqualTo(rows[0].ActualHeight).Within(1));
        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).Success, Is.True);
        Assert.That(original.ItemContainerStyle, Is.SameAs(native));
    }

    [Test]
    public void Menu_rows_collapse_recursively_except_Tools_and_restore_the_original_binding()
    {
        var source = new Border();
        var bound = new Separator();
        var visibility = new Binding(nameof(UIElement.Visibility)) { Source = source };
        bound.SetBinding(UIElement.VisibilityProperty, visibility);
        var nested = new Separator();
        var section = new Separator();
        var actions = new MenuItem { Header = "File", Items = { bound, new MenuItem { Items = { nested } } } };
        var tools = new MenuItem { Header = "工具", Items = { new MenuItem { Items = { section } } } };
        var menu = new Menu { Items = { actions, tools } };
        var edits = new LayoutEdits();
        edits.CompactMenu(menu, "工具");
        source.Visibility = Visibility.Collapsed;
        source.Visibility = Visibility.Visible;
        Assert.That(bound.Visibility, Is.EqualTo(Visibility.Collapsed));
        Assert.That(nested.Visibility, Is.EqualTo(Visibility.Collapsed));
        Assert.That(section.Visibility, Is.EqualTo(Visibility.Visible));
        Assert.That(actions.Items[0], Is.SameAs(bound));
        edits.Restore();
        Assert.That(BindingOperations.GetBinding(bound, UIElement.VisibilityProperty), Is.SameAs(visibility));
        Assert.That(bound.Visibility, Is.EqualTo(Visibility.Visible));
        Assert.That(nested.Visibility, Is.EqualTo(Visibility.Visible));
    }

    [Test]
    public void Context_dividers_collapse_without_affecting_panel_or_category_lines()
    {
        Assert.That(_theme.Apply(new AppearanceSettings()).Success, Is.True);
        var line = new Separator();
        var menu = new ContextMenu { Visibility = Visibility.Visible,
            Items = { new MenuItem { Header = "A" }, line, new MenuItem { Header = "B" } } };
        menu.Measure(new Size(400, 400));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
        Assert.That(line.Visibility, Is.EqualTo(Visibility.Collapsed));
        Assert.That(new Separator().Visibility, Is.EqualTo(Visibility.Visible));
        var section = new Separator { Style = (Style)_app.FindResource(MenuItem.SeparatorStyleKey) };
        Assert.That(section.Visibility, Is.EqualTo(Visibility.Visible));
        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).Success, Is.True);
        PumpBindings();
        Assert.That(line.Visibility, Is.EqualTo(Visibility.Visible));
    }
}
