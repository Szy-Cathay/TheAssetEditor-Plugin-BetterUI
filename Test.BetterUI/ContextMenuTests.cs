using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;
using ICSharpCode.AvalonEdit;
using Shared.Ui.BaseDialogs.ToolSelector;

namespace Test.Appearance;

public partial class ThemeTests
{
    [Test]
    public void Tool_selector_has_no_column_header_and_preserves_native_choice_and_button()
    {
        Assert.That(_theme.Apply(new AppearanceSettings()).Success, Is.True);
        var window = new ToolSelectorWindow();
        var root = (DockPanel)window.Content;
        var tools = root.Children.OfType<ListView>().Single();
        var action = root.Children.OfType<Button>().Single();
        var native = tools.ItemContainerStyle;
        tools.Items.Add("VFX");
        tools.Items.Add("Text");
        tools.SelectedIndex = 1;
        var edits = new LayoutEdits();
        try
        {
            Assert.That(StandaloneStyles(edits).Apply(window), Is.True);
            Measure(tools);
            var row = (ListViewItem)tools.ItemContainerGenerator.ContainerFromIndex(1);
            Assert.Multiple(() =>
            {
                Assert.That(EditorSurfaceStyles.Descendants(tools).OfType<GridViewHeaderRowPresenter>(), Is.Empty);
                Assert.That(row.Template.FindName("Face", row), Is.TypeOf<Border>());
                Assert.That(row.FontWeight, Is.EqualTo(FontWeights.Normal));
                Assert.That(action.FontWeight, Is.EqualTo(FontWeights.Normal));
                Assert.That(action.MinHeight, Is.GreaterThanOrEqualTo(30));
                Assert.That(tools.SelectedIndex, Is.EqualTo(1));
            });
        }
        finally { edits.Restore(); }
        Assert.That(tools.Parent, Is.SameAs(root));
        Assert.That(tools.ItemContainerStyle, Is.SameAs(native));
        Assert.That(tools.SelectedItem, Is.EqualTo("Text"));
    }

    [Test]
    public void Text_menu_targets_its_own_document_and_respects_an_existing_menu()
    {
        var area = new TextEditor().TextArea;
        var edits = new LayoutEdits();
        EditorContextMenus.TextArea(area, edits);
        var items = area.ContextMenu.Items.Cast<MenuItem>().ToArray();
        Assert.That(items.Single(item => item.Command == ApplicationCommands.Copy).CommandTarget, Is.SameAs(area));
        edits.Restore();
        Assert.That(area.ContextMenu, Is.Null);
        var custom = area.ContextMenu = new ContextMenu();
        EditorContextMenus.TextArea(area, edits);
        Assert.That(area.ContextMenu, Is.SameAs(custom));
    }

    [Test]
    public void Music_symbol_menu_follows_view_model_and_restores_original_binding()
    {
        var action = new MenuItem();
        var original = new Binding("DataContext.FindInAudioExplorerCommand") { ElementName = "Root" };
        action.SetBinding(MenuItem.CommandProperty, original);
        var menu = new ContextMenu { Items = { action } };
        var rows = new Style(typeof(DataGridRow));
        rows.Setters.Add(new Setter(FrameworkElement.ContextMenuProperty, menu));
        var table = new DataGrid { RowStyle = new Style(typeof(DataGridRow), rows) };
        var edits = new LayoutEdits();
        EditorContextMenus.MusicSymbols(table, edits);
        foreach (var command in new[] { ApplicationCommands.Find, ApplicationCommands.Open })
        {
            table.DataContext = new { FindInAudioExplorerCommand = command };
            PumpBindings();
            Assert.That(action.Command, Is.SameAs(command));
        }
        edits.Restore();
        Assert.That(BindingOperations.GetBinding(action, MenuItem.CommandProperty), Is.SameAs(original));
    }
}
