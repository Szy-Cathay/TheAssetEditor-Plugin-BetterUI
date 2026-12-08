using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using AssetEditor.Views.Settings;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Shared.Core.Settings;
using Xceed.Wpf.Toolkit;

namespace Test.Appearance;

public partial class ThemeTests
{
    [Test]
    public void Both_native_plugin_tabs_are_styled_before_selection_and_restore_in_place()
    {
        var window = new SettingsWindow();
        var (_, outer, plugins) = SettingsTree(window);
        outer.SelectedIndex = 0;
        var inner = plugins.Children.OfType<TabControl>().Single();
        var pages = inner.Items.Cast<TabItem>().ToArray();
        var grids = pages.Select(page => (Grid)page.Content).ToArray();
        var tables = grids.Select(grid => grid.Children.OfType<DataGrid>().Single()).ToArray();
        var selection = BindingOperations.GetBinding(pages[1], TabItem.IsSelectedProperty);
        var sources = tables.Select(table => BindingOperations.GetBinding(table, ItemsControl.ItemsSourceProperty)).ToArray();
        var originalTemplate = inner.ReadLocalValue(Control.TemplateProperty);
        var originalParents = tables.Select(table => table.Parent).ToArray();

        var edits = new LayoutEdits();
        var styles = StandaloneStyles(edits);
        try
        {
            Assert.That(outer.SelectedIndex, Is.Zero);
            for (var pass = 0; pass < 2; pass++)
            {
                Assert.That(styles.Apply(window), Is.True);
                Assert.Multiple(() =>
                {
                    Assert.That(inner.ReadLocalValue(Control.TemplateProperty), Is.Not.SameAs(originalTemplate));
                    Assert.That(tables[0].Parent, Is.TypeOf<Border>().With.Property("Name").EqualTo("AppearanceSettingsInstalledList"));
                    Assert.That(tables[1].Parent, Is.TypeOf<Border>().With.Property("Name").EqualTo("AppearanceSettingsBrowseList"));
                    Assert.That(BindingOperations.GetBinding(pages[1], TabItem.IsSelectedProperty), Is.SameAs(selection));
                    Assert.That(tables.Select(table => BindingOperations.GetBinding(table, ItemsControl.ItemsSourceProperty)), Is.EqualTo(sources));
                });
                edits.Restore();
                Assert.Multiple(() =>
                {
                    Assert.That(tables.Select(table => table.Parent), Is.EqualTo(originalParents));
                    Assert.That(inner.ReadLocalValue(Control.TemplateProperty), Is.SameAs(originalTemplate));
                    Assert.That(grids.SelectMany(grid => grid.Children.OfType<Border>()).Any(card => card.Name.StartsWith("Appearance", StringComparison.Ordinal)), Is.False);
                });
            }
        }
        finally
        {
            edits.Restore();
            window.Close();
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Legacy_or_unknown_plugin_content_keeps_general_and_save_styling(bool legacy)
    {
        var window = new SettingsWindow();
        var (root, outer, _) = SettingsTree(window);
        var plugins = new Grid();
        var table = new DataGrid();
        plugins.Children.Add(table);
        ((TabItem)outer.Items[1]).Content = plugins;
        if (legacy)
        {
            plugins.SetBinding(FrameworkElement.DataContextProperty, new Binding("PluginList"));
            table.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("Plugins"));
        }

        var edits = new LayoutEdits();
        try
        {
            Assert.That(StandaloneStyles(edits).Apply(window), Is.True);
            var general = (Grid)((ScrollViewer)((TabItem)outer.Items[0]).Content).Content;
            Assert.Multiple(() =>
            {
                Assert.That(root.Name, Is.EqualTo("AppearanceDialogClient"));
                Assert.That(general.Children.OfType<Border>().Count(card => card.Name == "AppearanceSettingsSection"), Is.EqualTo(4));
                Assert.That(root.Children.OfType<Button>().Single().MinWidth, Is.EqualTo(104));
                if (legacy)
                    Assert.That(table.Parent, Is.TypeOf<Border>().With.Property("Name").EqualTo("AppearanceSettingsPluginList"));
                else
                    Assert.That(table.Parent, Is.SameAs(plugins));
            });
        }
        finally
        {
            edits.Restore();
            window.Close();
        }
        Assert.That(table.Parent, Is.SameAs(plugins));
    }

    [TestCase(AppearancePreset.SlateDark)]
    [TestCase(AppearancePreset.PaperLight)]
    public void Native_numeric_input_keeps_its_spinner_and_uses_the_theme_brushes(AppearancePreset preset)
    {
        Apply(new AppearanceSettings { Preset = preset });
        var input = new IntegerUpDown { Minimum = 0, Maximum = 10, Value = 3 };
        var window = OpenInputWindow(input, 155);
        try
        {
            var spinner = (ButtonSpinner)input.Template.FindName("PART_Spinner", input);
            var text = (TextBox)input.Template.FindName("PART_TextBox", input);
            var up = (RepeatButton)spinner.Template.FindName("PART_IncreaseButton", spinner);
            var down = (RepeatButton)spinner.Template.FindName("PART_DecreaseButton", spinner);

            Assert.Multiple(() =>
            {
                Assert.That(up.IsEnabled && down.IsEnabled, Is.True);
                Assert.That(((SolidColorBrush)spinner.Background).Color, Is.EqualTo(Brush("TextBox.Static.Background").Color));
                Assert.That(((SolidColorBrush)text.Foreground).Color, Is.EqualTo(Brush("ABrush.Foreground.Static").Color));
            });
            up.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.That(input.Value, Is.EqualTo(4));
            down.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.That(input.Value, Is.EqualTo(3));
        }
        finally
        {
            window.Close();
        }
    }

    private StandaloneDialogStyles StandaloneStyles(LayoutEdits edits)
    {
        var host = HostTheme.Capture(_app.Resources, HostTheme.SupportedVersion, ThemeType.DarkTheme);
        return new StandaloneDialogStyles(new ThemeStyles(host, new ThemeBrushState(host.NativeBrushes)), edits);
    }

    private static (Grid Root, TabControl Outer, Grid Plugins) SettingsTree(SettingsWindow window)
    {
        var root = (Grid)window.Content;
        var outer = (TabControl)root.Children.OfType<UserControl>().Single().Content;
        var plugins = (Grid)((TabItem)outer.Items[1]).Content;
        return (root, outer, plugins);
    }
}
