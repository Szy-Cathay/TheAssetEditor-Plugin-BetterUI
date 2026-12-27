using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AssetEditor.Views;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Test.Appearance;

public partial class ThemeTests
{
    [TestCase("mesh.rigid_model_v2", "Model")]
    [TestCase("mesh.WSMODEL", "Model")]
    [TestCase("body.variantmeshdefinition", "Model")]
    [TestCase("VFX/Fire/Glow.DDS", "Texture")]
    [TestCase("ui/icon.png", "Texture")]
    [TestCase("animations/idle.anim", "Animation")]
    [TestCase("animations/skeletons/human.anim", "Skeleton")]
    [TestCase("human.bone_inv_trans_mats", "Skeleton")]
    [TestCase("example.animpack", "Animation")]
    [TestCase("run.anm.meta.xml", "Animation")]
    [TestCase("run.snd.meta", "Audio")]
    [TestCase("animations/campaign/database/example.bin", "Animation")]
    [TestCase("VFX/Fire/Glow.XML", "Code")]
    [TestCase("vfx/dragon.vfx.xml", "Code")]
    [TestCase("vfx/particles/fire.xml.material", "Material")]
    [TestCase("not_vfx/glow.xml", "Code")]
    [TestCase("test.bmd.xml", "Scene")]
    [TestCase("test.bnk.xml", "Audio")]
    [TestCase("unrelated.bin", "Other")]
    [TestCase("model.dds.bak", "Other")]
    public void File_icons_use_the_pack_path_and_full_suffix(string path, string expected)
    {
        var parts = path.Split('/');
        var parent = new TreeNode("vfx", NodeType.Root, null);
        foreach (var folder in parts.SkipLast(1))
            parent = new TreeNode(folder, NodeType.Directory, parent);
        var file = new TreeNode(parts[^1], NodeType.File, parent);
        Assert.That(PackFileKindConverter.Classify(file).ToString(), Is.EqualTo(expected));
    }

    [TestCase("wh3_main_cth_celestial_dragon_guard_heavy_armour_01.rigid_model_v2", ".rigid_model_v2")]
    [TestCase("测试文件夹里的一个很长的文件名_青龙卫队重甲甲胄模型_01234.variantmeshdefinition", ".variantmeshdefinition")]
    public void Pack_names_keep_the_extension_and_recover_when_widened(string path, string extension)
    {
        var name = new PackName { FileName = path };
        var label = (TextBlock)name.Child;
        name.Measure(new Size(205, 32));
        Assert.That(label.Text, Does.StartWith(path[..1]).And.Contain("…").And.EndWith(extension));
        Assert.That(label.DesiredSize.Width, Is.LessThanOrEqualTo(205));
        name.Measure(new Size(1000, 32));
        Assert.That(label.Text, Is.EqualTo(path));
        name.FileName = "new.dds";
        name.Measure(new Size(150, 32));
        Assert.That(label.Text, Is.EqualTo("new.dds"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Sidebar_tabs_are_styled_in_either_startup_order_and_restore_the_plugin_style(bool late)
    {
        var main = new MainWindow(_language);
        _app.MainWindow = main;
        Measure(main);
        var root = (Grid)main.FindName("rootGrid");
        var browser = LogicalChild<PackFileBrowserView>(root)!;
        var sidebar = (Grid)((Control)browser.Parent).Parent;
        var original = new Style(typeof(TabItem));
        original.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        var tabs = new TabControl { Name = "GitSidebarTabs", ItemContainerStyle = original };
        tabs.Items.Add(new TabItem { Header = "Pack" });
        tabs.Items.Add(new TabItem { Header = "Git" });
        var status = root.Children.OfType<StatusBar>().Single();
        var outline = status.BorderThickness;
        var background = status.Background;
        if (!late)
            sidebar.Children.Add(tabs);
        Assert.That(_theme.Apply(new AppearanceSettings()).Success, Is.True);
        if (late)
            sidebar.Children.Add(tabs);
        PumpBindings();
        Measure(tabs);
        var first = (TabItem)tabs.Items[0];
        var second = (TabItem)tabs.Items[1];
        Assert.Multiple(() =>
        {
            Assert.That(first.FontWeight, Is.EqualTo(FontWeights.Normal));
            Assert.That(second.FontWeight, Is.EqualTo(FontWeights.Normal));
            Assert.That(first.Margin.Right + second.Margin.Left, Is.EqualTo(2));
            Assert.That(((Border)first.Template.FindName("Face", first)).CornerRadius, Is.EqualTo(new CornerRadius(4)));
            Assert.That(status.BorderThickness, Is.EqualTo(new Thickness(0)));
            Assert.That(((Grid)browser.Content).Children.OfType<Button>(), Is.Empty);
        });
        tabs.SelectedIndex = 1;
        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).Success, Is.True);
        PumpBindings();
        Measure(tabs);
        Assert.Multiple(() =>
        {
            Assert.That(tabs.SelectedIndex, Is.EqualTo(1));
            Assert.That(tabs.ItemContainerStyle, Is.SameAs(original));
            Assert.That(second.FontWeight, Is.EqualTo(FontWeights.Bold));
            Assert.That(status.BorderThickness, Is.EqualTo(outline));
            Assert.That(status.Background, Is.SameAs(background));
        });
        Assert.That(_theme.Apply(new AppearanceSettings()).Success, Is.True);
        PumpBindings();
        Measure(tabs);
        Assert.Multiple(() =>
        {
            Assert.That(tabs.SelectedIndex, Is.EqualTo(1));
            Assert.That(first.Template.FindName("Face", first), Is.InstanceOf<Border>());
            Assert.That(second.Template.FindName("Face", second), Is.InstanceOf<Border>());
        });
        Assert.That(_theme.Apply(new AppearanceSettings { Enabled = false }).Success, Is.True);
        PumpBindings();
        Measure(tabs);
        Assert.That(first.Style, Is.SameAs(original));
        Assert.That(second.Style, Is.SameAs(original));
        main.Close();
    }
}
