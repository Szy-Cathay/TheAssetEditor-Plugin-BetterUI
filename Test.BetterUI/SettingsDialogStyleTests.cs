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
    [TestCase(AppearanceDensity.Compact, 90)]
    [TestCase(AppearanceDensity.Standard, 100)]
    [TestCase(AppearanceDensity.Comfortable, 125)]
    public void Settings_actions_size_together_and_restore_the_native_layout(AppearanceDensity density, int scale)
    {
        Apply(new AppearanceSettings { Density = density, FontScale = scale });
        var window = new SettingsWindow
        {
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
            Left = -24000, Top = -24000,
        };
        var (root, tabs, _) = SettingsTree(window);
        var save = SaveButton(root);
        var originalWidth = save.Width;
        // The pinned 0.80 host only has Save. Model the 0.81 Click-only action with a long translation.
        var reset = root.Children.OfType<Button>().SingleOrDefault(button => button != save);
        if (reset == null)
        {
            reset = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(8, 10, 2, 2),
            };
            Grid.SetRow(reset, Grid.GetRow(save));
            root.Children.Add(reset);
        }
        reset.Content = "Restore all default settings";
        var originalPadding = reset.Padding;
        try
        {
            window.Show();
            PumpBindings();
            Assert.Multiple(() =>
            {
                Assert.That(reset.ActualWidth, Is.GreaterThan(104));
                Assert.That(save.RenderSize, Is.EqualTo(reset.RenderSize));
                Assert.That(save.Margin, Is.EqualTo(reset.Margin));
                Assert.That(save.Background, Is.Not.EqualTo(reset.Background));
                Assert.That(save.FontWeight, Is.EqualTo(FontWeights.Normal));
                Assert.That(reset.FontWeight, Is.EqualTo(FontWeights.Normal));
                Assert.That(((TabItem)tabs.SelectedItem).FontWeight, Is.EqualTo(FontWeights.Normal));
            });
            _theme.Apply(new AppearanceSettings { Enabled = false });
            PumpBindings();
            Assert.That(save.Width, Is.EqualTo(originalWidth));
            Assert.That(reset.Padding, Is.EqualTo(originalPadding));
            Assert.That(BindingOperations.IsDataBound(save, FrameworkElement.WidthProperty), Is.False);
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void Switching_plugin_pages_normalizes_only_the_visible_view_and_restores_each_page()
    {
        var window = new SettingsWindow();
        var (_, tabs, _) = SettingsTree(window);
        var page = tabs.Items.OfType<TabItem>().Select(tab => tab.Content).OfType<Grid>()
            .Single(grid => grid.Children.OfType<ListBox>().Any());
        var scroll = page.Children.OfType<ScrollViewer>().Single();
        var host = (ContentControl)scroll.Content;
        var first = new TextBlock { FontWeight = FontWeights.SemiBold };
        var second = new Button { FontWeight = FontWeights.Bold };
        host.Content = new UserControl { Content = first };
        var edits = new LayoutEdits();
        try
        {
            Assert.That(StandaloneStyles(edits).Apply(window), Is.True);
            Assert.That(first.FontWeight, Is.EqualTo(FontWeights.Normal));
            host.Content = new UserControl { Content = second };
            Assert.That(first.FontWeight, Is.EqualTo(FontWeights.SemiBold));
            Assert.That(second.FontWeight, Is.EqualTo(FontWeights.Normal));
            edits.Restore();
            Assert.That(second.FontWeight, Is.EqualTo(FontWeights.Bold));
            Assert.That(scroll.Parent, Is.SameAs(page));
            host.Content = new UserControl { Content = first };
            Assert.That(first.FontWeight, Is.EqualTo(FontWeights.SemiBold));
        }
        finally
        {
            edits.Restore();
            window.Close();
        }
    }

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

    [Test]
    public void Additional_settings_actions_and_tabs_do_not_displace_save_or_plugins()
    {
        var window = new SettingsWindow();
        var (root, outer, plugins) = SettingsTree(window);
        var save = SaveButton(root);
        var originalWidth = save.MinWidth;
        var reset = new Button { Content = "Reset" };
        root.Children.Insert(0, reset);
        var unrelated = new TabControl { Items = { new TabItem(), new TabItem() } };
        outer.Items.Insert(1, new TabItem { Content = new Grid { Children = { unrelated } } });
        outer.Items.Add(new TabItem { Content = new Grid() });
        var inner = plugins.Children.OfType<TabControl>().Single();
        var originalTemplate = inner.ReadLocalValue(Control.TemplateProperty);
        var edits = new LayoutEdits();
        try
        {
            Assert.That(StandaloneStyles(edits).Apply(window), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(save.MinWidth, Is.EqualTo(104));
                Assert.That(reset.ReadLocalValue(FrameworkElement.MinWidthProperty), Is.SameAs(DependencyProperty.UnsetValue));
                Assert.That(inner.ReadLocalValue(Control.TemplateProperty), Is.Not.SameAs(originalTemplate));
                Assert.That(unrelated.ReadLocalValue(Control.TemplateProperty), Is.SameAs(DependencyProperty.UnsetValue));
            });
        }
        finally
        {
            edits.Restore();
            window.Close();
        }
        Assert.That(save.MinWidth, Is.EqualTo(originalWidth));
        Assert.That(inner.ReadLocalValue(Control.TemplateProperty), Is.SameAs(originalTemplate));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Legacy_or_unknown_plugin_content_keeps_general_and_save_styling(bool legacy)
    {
        var window = new SettingsWindow();
        var (root, outer, original) = SettingsTree(window);
        var plugins = new Grid();
        var table = new DataGrid();
        plugins.Children.Add(table);
        ((TabItem)original.Parent).Content = plugins;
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
                Assert.That(general.Children.OfType<Border>().Count(card => card.Name == "AppearanceSettingsSection"), Is.EqualTo(general.RowDefinitions.Count));
                Assert.That(SaveButton(root).MinWidth, Is.EqualTo(104));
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
        var host = HostTheme.Capture(_app.Resources, ThemeType.DarkTheme);
        return new StandaloneDialogStyles(new ThemeStyles(host, new ThemeBrushState(host.NativeBrushes)), edits);
    }

    private static Button SaveButton(Grid root) => root.Children.OfType<Button>().Single(button =>
        BindingOperations.GetBinding(button, ButtonBase.CommandProperty)?.Path.Path == "SaveCommand");

    private static (Grid Root, TabControl Outer, Grid Plugins) SettingsTree(SettingsWindow window)
    {
        var root = (Grid)window.Content;
        var outer = (TabControl)root.Children.OfType<UserControl>().Single().Content;
        var plugins = outer.Items.OfType<TabItem>().Select(tab => tab.Content).OfType<Grid>()
            .Single(grid => grid.Children.OfType<TabControl>().Any());
        return (root, outer, plugins);
    }
}
