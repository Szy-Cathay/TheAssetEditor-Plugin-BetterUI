using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shared.Core.Games;
using Shared.Core.PackFiles.Models;
using Shared.Core.Plugins;
using Shared.Ui.BaseDialogs.PackFileTree;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private TabControl? _gitTabs;

    private void AttachGitSidebar()
    {
        // Mount the actual plugin UI after BetterUI without starting Git detection or repository monitoring.
        var git = _services.GetServices<StartupTaskRegistration>()
            .Single(item => item.TaskType.FullName == "Editors.GitManager.StartGit").TaskType.Assembly;
        var sidebar = git.GetType("Editors.GitManager.SidebarTabs", true)!;
        var model = _services.GetRequiredService(git.GetType("Editors.GitManager.GitPanelModel", true)!);
        sidebar.GetMethod("Attach", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [_main, model]);
        CaptureSurface.Pump();
        _gitTabs = CaptureSurface.Elements(_main).OfType<TabControl>().Single(t => t.GetType() == sidebar && t.IsVisible);
    }

    private void CheckMainHeaders(string theme, PackFileBrowserView browser)
    {
        var menu = CaptureSurface.Elements(_main).OfType<Menu>().Single(m => m.Name == "MainMenuBar");
        var file = menu.Items.OfType<MenuItem>().First(item => item.IsVisible);
        var area = new Rect(0, 0, browser.TranslatePoint(new Point(browser.ActualWidth, 0), _main).X + 6,
            ((TreeView)browser.FindName("tvParameters")).TranslatePoint(default, _main).Y);
        OffscreenInput.MoveTo(file);
        CaptureSurface.Pump();
        if (!file.IsMouseOver || file.Template.FindName("Chrome", file) is not Border face ||
            !Equals(face.Background, file.TryFindResource("Appearance.Hover")) ||
            file.Template.FindName("PART_Popup", file) is not Popup popup ||
            BindingOperations.GetBinding(popup, Popup.IsOpenProperty)?.Path.Path != nameof(MenuItem.IsSubmenuOpen))
            throw new InvalidOperationException("Main menu hover or popup binding is incorrect.");
        CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), area,
            Path.Combine(output, "tree", theme + "-menu.png"));
        if (_gitTabs != null)
        {
            CheckSidebarHover(_gitTabs, 1);
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(), area,
                Path.Combine(output, "tree", theme + "-sidebar.png"));
        }
        OffscreenInput.MoveTo((TabControl)_main.FindName("EditorsTabControl"));
        CaptureSurface.Pump();
    }

    private static void CheckSidebarHover(TabControl tabs, int index)
    {
        var tab = (TabItem)tabs.Items[index];
        OffscreenInput.MoveTo(tab);
        CaptureSurface.Pump();
        if (!tab.IsMouseOver || tab.IsSelected || tab.Template.FindName("Face", tab) is not Border hover ||
            !Equals(hover.Background, tab.TryFindResource("Appearance.Hover")) ||
            tabs.SelectedItem is not TabItem selected || selected.Template.FindName("Face", selected) is not Border face ||
            !Equals(face.Background, selected.TryFindResource("Appearance.Selected")))
            throw new InvalidOperationException($"Incorrect sidebar hover or selection on tab {index}.");
    }

    private static void CheckPackDialog(Grid client, List<string> issues)
    {
        var browser = client.Children.OfType<PackFileBrowserView>().Single();
        var search = (TextBox)browser.FindName("FilterTextBoxItem");
        var searchRow = (Grid)search.Parent;
        var clear = searchRow.Children.OfType<Button>().Single();
        var tree = (TreeView)browser.FindName("tvParameters");
        var vm = (PackFileBrowserViewModel)tree.DataContext;
        var action = client.Children.OfType<Button>().Single();
        var fileName = client.Children.OfType<TextBox>().SingleOrDefault();
        if (((Grid)browser.Content).Children.OfType<TextBlock>().Any(title => title.IsVisible) ||
            action.FontWeight != FontWeights.Normal || tree.Margin.Top != 8 ||
            searchRow.Parent is not Border { CornerRadius.TopLeft: 5 } ||
            search.Template.FindName("Hint", search) is not TextBlock ||
            !VirtualizingPanel.GetIsVirtualizing(tree))
            issues.Add("Pack dialog title, action, spacing, search or tree virtualization is incorrect.");
        if (fileName != null && (BindingOperations.GetBinding(fileName, TextBox.TextProperty)?.Path.Path != "CurrentFileName" ||
            Math.Abs(fileName.ActualHeight - action.ActualHeight) > 1))
            issues.Add("Save file field lost its binding or alignment.");

        if (clear.Visibility != Visibility.Collapsed || !BindingOperations.IsDataBound(search, TextBox.TextProperty))
            issues.Add("Incorrect empty search state.");
        search.SetCurrentValue(TextBox.TextProperty, "qa");
        CaptureSurface.Pump();
        if (!clear.IsVisible)
            issues.Add("Clear button missing while typing.");
        search.SetCurrentValue(TextBox.TextProperty, "");
        CaptureSurface.Pump();
        if (clear.Visibility != Visibility.Collapsed)
            issues.Add("Clear button did not disappear.");

        var pack = tree.Items.OfType<RootTreeNode>().Single(node => node.IsMainEditabelPack);
        var folder = pack.Children.Single(node => node.Name == "qa");
        var examples = folder.Children.Single(node => node.Name == "examples");
        pack.IsNodeExpanded = folder.IsNodeExpanded = examples.IsNodeExpanded = true;
        CaptureSurface.Pump();
        var row = CaptureSurface.Elements(tree).OfType<TreeViewItem>().Single(item => item.DataContext == examples);
        var header = (Border)row.Template.FindName("PART_Header", row);
        var originalName = fileName?.Text;
        if (fileName != null)
        {
            // Intercept the real save dialog's context request without displaying a desktop popup.
            var opened = false;
            void Opening(object sender, ContextMenuEventArgs args) => args.Handled = opened = true;
            row.ContextMenuOpening += Opening;
            try { OffscreenInput.RightClick(header); }
            finally { row.ContextMenuOpening -= Opening; }
            CaptureSurface.Pump();
            if (!opened || row.ContextMenu?.ItemsSource != vm.ContextMenu || !vm.ContextMenu.Any())
                issues.Add("Save dialog folder commands are unavailable.");
            fileName.SetCurrentValue(TextBox.TextProperty, originalName);
        }
        else
            row.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
        CaptureSurface.Pump();
        if (vm.SelectedItem != examples || !row.IsSelected || !Equals(header.Background, tree.FindResource("Appearance.Selected")) ||
            header.GetType().Name != "PackHeader" || !CaptureSurface.Elements(header).Any(node => node.GetType().Name == "PackGuides") ||
            row.Template.FindName("Glyph", row) is not FrameworkElement { IsVisible: true })
            issues.Add("Nested selection, guides or folder icon do not match the sidebar.");
    }

    private void CapturePackTree(string theme, BindingTrace trace)
    {
        var browser = CaptureSurface.Elements(_main).OfType<PackFileBrowserView>().Single(control => control.IsVisible);
        var tree = (TreeView)browser.FindName("tvParameters");
        var root = tree.Items.OfType<RootTreeNode>().Single(node => node.IsMainEditabelPack);
        var reference = tree.Items.OfType<RootTreeNode>().First(node => node.Owner.IsReadOnly && !node.Owner.IsCaPackFile);
        var roots = (IList<RootTreeNode>)tree.ItemsSource;
        var game = new RootTreeNode("All Game Packs - Warhammer III", Mock.Of<IPackFileContainer>(owner =>
            owner.ContainerType == PackFileContainerType.Database && owner.IsCaPackFile && owner.IsReadOnly));
        var projectSettings = new PackFileSettings();
        var project = new RootTreeNode("Cathay", Mock.Of<IPackFileContainer>(owner =>
            owner.ContainerType == PackFileContainerType.SystemFolder && !owner.IsCaPackFile && !owner.IsReadOnly &&
            owner.PackFileSettings == projectSettings));
        game.AddChild(new TreeNode("data", NodeType.Directory, game));
        var vfx = new TreeNode("vfx", NodeType.Directory, project);
        project.AddChild(vfx);
        var effect = new TreeNode("dragon_fire.xml", NodeType.File, vfx);
        vfx.AddChild(effect);
        string[] sampleNames = ["dragon.rigid_model_v2", "dragon_diffuse.dds", "dragon_idle.anim",
            "dragon.bone_inv_trans_mats", "dragon.xml.material", "dragon_roar.wem", "dragon.csc", "dragon.xml", "notes.txt"];
        var samples = sampleNames.Select(name => new TreeNode(name, NodeType.File, project)).ToArray();
        foreach (var sample in samples)
            project.AddChild(sample);
        var originalName = root.Name;
        root.Name = "cathay_units.pack";
        roots.Insert(0, game);
        roots.Insert(1, project);
        var directory = new TreeNode("variantmeshes", NodeType.Directory, root);
        var models = new TreeNode("_variantmodels", NodeType.Directory, directory);
        var unit = new TreeNode("wh3_main_cth", NodeType.Directory, models);
        var file = new TreeNode("wh3_main_cth_celestial_dragon_guard_armour_heavy_01.rigid_model_v2", NodeType.File, unit);
        root.AddChild(directory);
        directory.AddChild(models);
        models.AddChild(unit);
        unit.AddChild(file);
        unit.AddChild(new TreeNode("dragon_guard_body_01.dds", NodeType.File, unit));
        unit.AddChild(new TreeNode("dragon_guard_body_02.dds", NodeType.File, unit));
        root.UnsavedChanges.MarkChanged(file);
        var rows = new[] { project, vfx, root, directory, models, unit };
        Capture(theme, "PackTree", _main.GetType().FullName!, _ =>
        {
            CaptureSurface.Pump();
            var top = browser.TranslatePoint(default, _main);
            var location = (TreeViewItem)tree.ItemContainerGenerator.ContainerFromItem(root);
            var bottom = location.TranslatePoint(new Point(0, location.ActualHeight), _main).Y;
            CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                new Rect(top, new Size(browser.ActualWidth, bottom - top.Y + 4)),
                Path.Combine(output, "tree", theme + "-roots.png"));
            foreach (var node in rows)
                node.IsNodeExpanded = true;
            CaptureSurface.Pump();
            var row = CaptureSurface.Elements(tree).OfType<TreeViewItem>().Single(item => item.DataContext == file);
            row.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
            return _main;
        }, null, trace, inspect: _ =>
        {
            var nodes = CaptureSurface.Elements(_main).ToArray();
            var area = new Rect(browser.TranslatePoint(default, _main), browser.RenderSize);
            CaptureSurface.SaveCloseup(_main, nodes, area, Path.Combine(output, "tree", theme + ".png"));
            var issues = new List<string>();
            Border Header(TreeNode node)
            {
                var row = nodes.OfType<TreeViewItem>().Single(item => item.DataContext == node);
                return (Border)row.Template.FindName("PART_Header", row);
            }
            string Icon(TreeNode node) => CaptureSurface.Elements(Header(node))
                .OfType<System.Windows.Shapes.Path>().Single(path => path.Name == "Glyph" && path.IsVisible).Data.ToString();
            var last = Header(samples[^1]);
            var top = Header(project).TranslatePoint(default, _main).Y - 3;
            var bottom = last.TranslatePoint(new Point(0, last.ActualHeight), _main).Y + 3;
            CaptureSurface.SaveCloseup(_main, nodes, new Rect(area.Left, top, area.Width, bottom - top),
                Path.Combine(output, "tree", theme + "-files.png"));
            if (samples.Select(Icon).Distinct().Count() != samples.Length)
                issues.Add("Different file types share a glyph.");
            if (Icon(effect) != Icon(samples[^2]))
                issues.Add("VFX XML must use the same icon as ordinary XML.");
            if (Icon(file) != Icon(samples[0]) || Icon(unit.Children[1]) != Icon(samples[1]))
                issues.Add("Model or texture icons changed at another folder depth.");
            samples[^1].Name = "renamed.animpack";
            CaptureSurface.Pump();
            if (Icon(samples[^1]) != Icon(samples[2]))
                issues.Add("An extension change did not update the icon.");
            samples[^1].Name = sampleNames[^1];
            CaptureSurface.Pump();
            if (new[] { Icon(game), Icon(root), Icon(project) }.Distinct().Count() != 3 || Icon(reference) != Icon(root))
                issues.Add("The game, project and Pack icons must differ independently of read-only state.");
            foreach (var node in new[] { game, project, root, reference })
                if (CaptureSurface.Elements(Header(node)).Any(item => item.Name == "AppearancePackLock" && item.IsVisible) != node.Owner.IsReadOnly)
                    issues.Add($"Incorrect lock state for {node.Name}.");
            var header = Header(file);
            // ToolTipOpening is a direct WPF event. Raise it on the actual header offscreen.
            static ToolTipEventArgs Tooltip(bool open) => (ToolTipEventArgs)Activator.CreateInstance(typeof(ToolTipEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic, null, [open], null)!;
            header.RaiseEvent(Tooltip(true));
            if (header.ToolTip is not TextBlock path || path.Text != file.GetFullPath())
                issues.Add("The file tooltip does not show its full pack path.");
            header.RaiseEvent(Tooltip(false));
            if (header.ToolTip is not "")
                issues.Add("The tooltip retained the previous file.");
            var labels = CaptureSurface.Elements(header).OfType<TextBlock>().Where(text => text.IsVisible).ToArray();
            if (!labels.Any(text => text.Text.Contains('…') && text.Text.EndsWith(".rigid_model_v2", StringComparison.Ordinal)))
                issues.Add("The long file name lost its extension or was clipped.");
            if (!Equals(header.Background, header.TryFindResource("Appearance.Selected")) ||
                !CaptureSurface.Elements(header).Any(item => item.Name == "Dirty" && item.IsVisible))
                issues.Add("Missing selection background or unsaved marker.");
            if (!nodes.Any(item => item.Name == "AppearancePackCurrent" && item.IsVisible) ||
                !nodes.Any(item => item.Name == "AppearancePackLock" && item.IsVisible))
                issues.Add("Missing editable badge or read-only lock.");
            var first = Header(root);
            foreach (var node in rows.Append(file))
            {
                var item = Header(node);
                if (Math.Abs(item.ActualWidth - first.ActualWidth) > 1 || item.Margin != new Thickness(0, 1, 0, 1) ||
                    CaptureSurface.Elements(item).OfType<TextBlock>().Any(text => text.IsVisible && text.FontWeight != FontWeights.Normal))
                    issues.Add($"Incorrect row geometry or weight for {node.Name}.");
            }
            _runtimeChecks.Add(new NativeLayoutResult(theme, "PackTree", issues.ToArray()));
        }, after: () =>
        {
            CheckMainHeaders(theme, browser);
            if (CaptureSurface.Elements(browser).Any(item => item.Name == "AppearanceCollapsePacks"))
                throw new InvalidOperationException("Unexpected collapse-all button in the main sidebar.");
            if (_gitTabs is { } tabs)
            {
                var headers = tabs.Items.Cast<TabItem>().ToArray();
                for (var index = 1; index >= 0; index--)
                {
                    tabs.SelectedIndex = index;
                    CaptureSurface.Pump();
                    var face = (Border)headers[index].Template.FindName("Face", headers[index]);
                    if (face?.CornerRadius != new CornerRadius(4) ||
                        !Equals(face.Background, tabs.TryFindResource("Appearance.Selected")) ||
                        headers.Any(h => h.FontWeight != FontWeights.Normal || ((TextBlock)h.Header).FontWeight != FontWeights.Normal) ||
                        browser.IsVisible != (index == 0))
                        throw new InvalidOperationException("Sidebar tab selection, text or view is incorrect.");
                }
                var gap = headers[1].TranslatePoint(default, tabs).X - headers[0].TranslatePoint(new Point(headers[0].ActualWidth, 0), tabs).X;
                if (Math.Abs(gap - 2) > 1 || rows.Any(n => !n.IsNodeExpanded))
                    throw new InvalidOperationException($"Incorrect sidebar tab gap ({gap}) or tree state lost on switch.");
            }
            foreach (var node in rows.Reverse())
                node.IsNodeExpanded = false;
            CaptureSurface.Pump();
            root.UnsavedChanges.Remove(file);
            root.RemoveChild(directory);
            roots.Remove(game);
            roots.Remove(project);
            root.Name = originalName;
            var search = (TextBox)browser.FindName("FilterTextBoxItem");
            var clear = ((Grid)search.Parent).Children.OfType<Button>().Single();
            if (clear.Visibility != Visibility.Collapsed)
                throw new InvalidOperationException("Clear button appeared for an empty search.");
            search.SetCurrentValue(TextBox.TextProperty, "qa");
            CaptureSurface.Pump();
            if (!clear.IsVisible)
                throw new InvalidOperationException("Clear button missing while typing.");
            search.SetCurrentValue(TextBox.TextProperty, "");
            CaptureSurface.Pump();
            if (clear.Visibility != Visibility.Collapsed)
                throw new InvalidOperationException("Clear button did not hide again.");
            CheckPackMenus(theme, tree, root, reference);
        });
    }

    private void CheckPackMenus(string theme, TreeView tree, RootTreeNode root, RootTreeNode reference)
    {
        var menu = (ContextMenu)tree.Resources["NodeContextMenu"];
        var vm = (PackFileBrowserViewModel)tree.DataContext;
        var folder = root.Children.Single(n => n.Name == "qa");
        var examples = folder.Children.Single(n => n.Name == "examples");
        var xml = examples.Children.Single(n => n.Name == "appearance-qa.xml");
        root.IsNodeExpanded = folder.IsNodeExpanded = examples.IsNodeExpanded = true;
        CaptureSurface.Pump();
        Check(root);
        Check(folder);
        Check(xml);
        Check(reference);
        SetEnabled(false);
        if (BindingOperations.GetBinding(menu, ItemsControl.ItemsSourceProperty) is not
            { Path.Path: "DataContext.ContextMenu", RelativeSource.Mode: RelativeSourceMode.FindAncestor })
            throw new InvalidOperationException("The original Pack menu binding was not restored.");
        if (_gitTabs is { } native && native.Items.Cast<TabItem>().Any(tab => tab.Style != native.ItemContainerStyle))
            throw new InvalidOperationException("The original Git Manager tab style was not restored.");
        SetEnabled(true);
        if (_gitTabs is { } tabs)
        {
            CheckSidebarHover(tabs, 1);
            try
            {
                tabs.SelectedIndex = 1;
                CaptureSurface.Pump();
                CheckSidebarHover(tabs, 0);
                CaptureSurface.SaveCloseup(_main, CaptureSurface.Elements(_main).ToArray(),
                    new Rect(tabs.TranslatePoint(default, _main), tabs.RenderSize),
                    Path.Combine(output, "tree", theme + "-sidebar-reenabled.png"));
            }
            finally
            {
                tabs.SelectedIndex = 0;
                CaptureSurface.Pump();
            }
        }
        Check(xml);
        examples.IsNodeExpanded = folder.IsNodeExpanded = root.IsNodeExpanded = false;
        CaptureSurface.Pump();

        void Check(TreeNode node)
        {
            var row = CaptureSurface.Elements(tree).OfType<TreeViewItem>().Single(i => i.DataContext == node && i.IsVisible);
            var header = (FrameworkElement)row.Template.FindName("PART_Header", row);
            var opened = false;
            void Opening(object sender, ContextMenuEventArgs args)
            {
                opened = true;
                args.Handled = true; // Lay out the real menu below without opening a desktop popup.
            }
            row.ContextMenuOpening += Opening;
            try
            {
                OffscreenInput.RightClick(header);
                CaptureSurface.Pump();
            }
            finally { row.ContextMenuOpening -= Opening; }
            var expected = vm.ContextMenu;
            Console.WriteLine($"Pack menu {theme} {node.Name}: opened={opened}, selected={row.IsSelected}, " +
                $"bound={menu.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.Status}, actual={menu.Items.Count}, expected={expected.Count}");
            if (!opened || row.ContextMenu != menu || vm.SelectedItem != node || !row.IsSelected ||
                !expected.Any(entry => entry != null) || menu.ItemsSource != expected || menu.Items.Count != expected.Count)
                throw new InvalidOperationException($"Right-click did not load the native Pack commands for {node.Name}.");

            var visibility = menu.ReadLocalValue(UIElement.VisibilityProperty);
            try
            {
                LayoutContextMenu(menu);
                if (VisualTreeHelper.GetChild(menu, 0) is not Border { Background: SolidColorBrush background } ||
                    tree.FindResource("Appearance.Surface.Flyout") is not SolidColorBrush flyout || background.Color != flyout.Color)
                    throw new InvalidOperationException("The Pack menu retained a previous theme's background.");
                for (var i = 0; i < expected.Count; i++)
                {
                    var item = (MenuItem)menu.ItemContainerGenerator.ContainerFromIndex(i);
                    if (expected[i] is { } entry
                        ? item.Visibility != Visibility.Visible || item.Command != entry.Command || item.ItemsSource != entry.ContextMenu
                        : item.Visibility != Visibility.Collapsed)
                        throw new InvalidOperationException($"Invalid Pack menu row {i} for {node.Name}.");
                }
                CheckMenuRows(menu, menu);
            }
            finally
            {
                if (visibility == DependencyProperty.UnsetValue)
                    menu.ClearValue(UIElement.VisibilityProperty);
                else
                    menu.SetValue(UIElement.VisibilityProperty, visibility);
            }
        }
    }
}
