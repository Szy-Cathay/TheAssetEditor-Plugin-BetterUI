using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Editors.KitbasherEditor.Core.MenuSystem;
using Editors.KitbasherEditor.Core.SceneExplorer;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private void CheckSceneMenu(string theme, bool changeSelection)
    {
        var view = (SceneExplorerView)VisibleView("SceneExplorerView");
        var tree = (TreeView)view.FindName("TheTreeView");
        var vm = (SceneExplorerViewModel)view.DataContext;
        var rows = CaptureSurface.Elements(tree).OfType<TreeViewItem>().Where(t => t.IsVisible).ToArray();
        var item = changeSelection
            ? rows.First(i => i.DataContext is SceneExplorerNode { Content: GameWorld.Core.SceneNodes.SkeletonNode })
            : rows.Single(i => i.DataContext is SceneExplorerNode { IsSelected: true });
        var caption = CaptureSurface.Elements(item).OfType<TextBlock>().First(t => t.IsVisible && t.DataContext == item.DataContext);
        var menu = (ContextMenu)tree.Resources["NodeContextMenu"];
        var opened = false;
        void Opening(object sender, ContextMenuEventArgs args)
        {
            opened = true;
            args.Handled = true; // Stop before WPF creates a desktop popup. Measure the actual menu below.
        }
        item.ContextMenuOpening += Opening;
        try
        {
            OffscreenInput.RightClick(caption);
            CaptureSurface.Pump();
        }
        finally { item.ContextMenuOpening -= Opening; }
        var expected = vm.ContextMenu.Items;
        Console.WriteLine($"Scene menu {caption.Text}: opened={opened}, selected={((SceneExplorerNode)item.DataContext).IsSelected}, " +
            $"bound={menu.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.Status}, actual={menu.Items.Count}, expected={expected.Count}");
        if (!opened || item.ContextMenu != menu || item.DataContext is not SceneExplorerNode { IsSelected: true } ||
            expected.Count == 0 || !ReferenceEquals(menu.ItemsSource, expected) || menu.Items.Count != expected.Count)
            throw new InvalidOperationException("The scene node did not receive its native context commands on right-click.");
        var visibility = menu.ReadLocalValue(UIElement.VisibilityProperty);
        try
        {
            LayoutContextMenu(menu);
            for (int i = 0; i < expected.Count; i++)
            {
                var row = (MenuItem)menu.ItemContainerGenerator.ContainerFromIndex(i);
                if (expected[i] is { } entry
                    ? row.Visibility != Visibility.Visible || row.Command != entry.Command || row.DataContext != entry ||
                        !CaptureSurface.Elements(row).OfType<TextBlock>().Any(text => text.Text == SceneLabel(entry.Name))
                    : row.Visibility != Visibility.Collapsed)
                    throw new InvalidOperationException($"Invalid scene menu row {i} ({expected[i]?.Name}).");
            }
            CheckMenuRows(menu, menu);
            var image = new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth), (int)Math.Ceiling(menu.ActualHeight),
                96, 96, PixelFormats.Pbgra32);
            image.Render(menu);
            CaptureSurface.WritePng(image, Path.Combine(output, "menus", $"{theme}-Scene-{(changeSelection ? "Skeleton" : "Mesh")}.png"));
        }
        finally
        {
            if (visibility == DependencyProperty.UnsetValue)
                menu.ClearValue(UIElement.VisibilityProperty);
            else
                menu.SetValue(UIElement.VisibilityProperty, visibility);
        }

        string SceneLabel(string name) => name switch
        {
            "Lock" => _language.Get("Appearance.Context.Lock"),
            "Unlock" => _language.Get("Appearance.Context.Unlock"),
            "Invert Selection" => _language.Get("Appearance.Context.Invert"),
            "Select Similarly Named" => _language.Get("Appearance.Context.Similar"),
            "Remove" => _language.Get("Appearance.Context.Remove"),
            "Make Editable" => _language.Get("Appearance.Context.Editable"),
            "Ungroup" => _language.Get("Appearance.Context.Ungroup"),
            _ => name,
        };
    }

    private void CaptureMainSubmenus(string theme, BindingTrace trace)
    {
        Capture(theme, "MainSubmenus", _main.GetType().FullName!, _ => _main, null, trace, inspect: _ =>
        {
            var bar = CaptureSurface.Elements(_main).OfType<Menu>().Single(m => m.Name == "MainMenuBar");
            var issues = new List<string>();
            var tools = bar.Items.OfType<MenuItem>().Single(m => Equals(m.Header, _language.Get("MenuBar.Tools")));
            var (_, categories) = MeasureMenu(tools);
            if (!CaptureSurface.Elements(categories).OfType<Separator>().Any(s => s.Visibility == Visibility.Visible && s.ActualHeight > 0))
                issues.Add("The Tools menu lost its section dividers.");
            foreach (var header in bar.Items.OfType<MenuItem>().Where(m => m != tools && m.HasItems && m.Visibility == Visibility.Visible))
                CheckMenuRows(header, MeasureMenu(header).Content);
            CheckContextMenus(CaptureSurface.Elements(_main).OfType<TreeView>().Single(t => t.Name == "tvParameters"));
            SaveMenuPair(MeasureMenu(bar.Items.OfType<MenuItem>().Single(m => m.Name == "FileMenu")).Content, categories,
                new Point(320, 0), Path.Combine(output, "menus", $"{theme}-FileAndTools.png"));
            foreach (var (name, key) in new[]
            {
                ("FileMenu", "MenuBar.File.OpenGamePacks"),
                ("ReportsMenu", "MenuBar.Reports.TouchedFiles"),
                ("HelpMenu", "MenuBar.Help.VideoTutorials"),
            })
            {
                var top = bar.Items.OfType<MenuItem>().Single(m => m.Name == name);
                var (_, parent) = MeasureMenu(top);
                var item = top.Items.OfType<MenuItem>().Single(m => Equals(m.Header, _language.Get(key)));
                var (popup, child) = MeasureMenu(item);
                CheckMenuRows(item, child);
                var first = (MenuItem)item.ItemContainerGenerator.ContainerFromIndex(0);
                var border = (Border)item.Template.FindName("SubMenuBorder", item);
                var row = (Border)item.Template.FindName("AppearanceMenuRow", item);
                var firstRow = (Border)first.Template.FindName("AppearanceMenuRow", first);
                var origin = item.TranslatePoint(new Point(item.ActualWidth + popup.HorizontalOffset, popup.VerticalOffset), parent);
                var bounds = new Rect(border.TranslatePoint(default, child), border.RenderSize);
                var rightGap = origin.X + bounds.Left - parent.ActualWidth;
                var leftGap = child.ActualWidth - bounds.Right - item.TranslatePoint(default, parent).X - popup.HorizontalOffset;
                var dy = origin.Y + firstRow.TranslatePoint(new Point(0, firstRow.ActualHeight / 2), child).Y -
                    row.TranslatePoint(new Point(0, row.ActualHeight / 2), parent).Y;
                Console.WriteLine($"{name}: gaps {rightGap:F2}/{leftGap:F2}, first row offset {dy:F2}");
                if (popup.Placement != PlacementMode.Right || Math.Abs(rightGap - 3) > 0.5 ||
                    Math.Abs(leftGap - 3) > 0.5 || Math.Abs(dy) > 0.5)
                    issues.Add($"{name}: gaps {rightGap:F2}/{leftGap:F2}, first row offset {dy:F2}");
                // The detached template has no input source. Test both rendered bridge surfaces directly.
                var y = bounds.Top + firstRow.ActualHeight / 2;
                if (!child.IsHitTestVisible || VisualTreeHelper.HitTest(child, new Point(bounds.Left - 1.5, y)) == null ||
                    VisualTreeHelper.HitTest(child, new Point(bounds.Right + 1.5, y)) == null)
                    issues.Add($"{name}: the pointer would leave the menu between popups.");

                // Exercise the two WPF highlight triggers without moving the pointer or running a command.
                var highlight = (DependencyPropertyKey)typeof(MenuItem)
                    .GetField("IsHighlightedPropertyKey", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
                item.SetValue(highlight, true);
                first.SetValue(highlight, true);
                try
                {
                    parent.UpdateLayout();
                    child.UpdateLayout();
                    if (!Equals(row.Background, item.TryFindResource("Appearance.Hover")) ||
                        !Equals(firstRow.Background, first.TryFindResource("Appearance.Hover")))
                        issues.Add($"{name}: missing simultaneous highlights.");
                    SaveMenuPair(parent, child, origin, Path.Combine(output, "menus", $"{theme}-{name}.png"));
                }
                finally
                {
                    first.ClearValue(highlight);
                    item.ClearValue(highlight);
                }
            }
            _runtimeChecks.Add(new NativeLayoutResult(theme, "MainSubmenus", issues.ToArray()));
        });
    }

    private static void CheckMenuRows(ItemsControl owner, FrameworkElement panel)
    {
        var rows = Enumerable.Range(0, owner.Items.Count)
            .Select(i => owner.ItemContainerGenerator.ContainerFromIndex(i)).OfType<FrameworkElement>()
            .Where(row => row.Visibility != Visibility.Collapsed).ToArray();
        var tops = rows.Select(row => row.TranslatePoint(default, panel).Y).ToArray();
        Console.WriteLine($"Menu {((owner as MenuItem)?.Header ?? "Context")}: {string.Join(", ", tops)}");
        if (rows.Any(row => row is not MenuItem || row.ActualHeight <= 0) ||
            rows.Zip(rows.Skip(1), (a, b) => Math.Abs(a.TranslatePoint(new Point(0, a.ActualHeight), panel).Y -
                b.TranslatePoint(default, panel).Y)).Any(gap => gap > 1) ||
            rows.Any(row => Math.Abs(row.ActualHeight - rows[0].ActualHeight) > 1))
            throw new InvalidOperationException($"Unexpected separator or uneven menu spacing: {string.Join(", ", tops)}");
    }

    private static void CheckContextMenus(TreeView tree)
    {
        var native = (ContextMenu)tree.Resources["NodeContextMenu"];
        // Reuse the real row style without changing either tree's current selection.
        var command = new { Name = "Open", Command = System.Windows.Input.ApplicationCommands.Open, ContextMenu = (object?)null };
        var nodes = new ContextMenu { ItemContainerStyle = native.ItemContainerStyle, DisplayMemberPath = "Name",
            ItemsSource = new[] { command, null, command } };
        var regular = new ContextMenu { Items = { new MenuItem { Header = "Open" }, new Separator(), new MenuItem { Header = "Save" } } };
        foreach (var menu in new[] { nodes, regular })
        {
            LayoutContextMenu(menu);
            if (menu.ItemContainerGenerator.ContainerFromIndex(1) is not FrameworkElement { Visibility: Visibility.Collapsed } ||
                menu.ItemContainerGenerator.ContainerFromIndex(0) is not MenuItem { Visibility: Visibility.Visible } ||
                menu.ItemContainerGenerator.ContainerFromIndex(2) is not MenuItem { Visibility: Visibility.Visible })
                throw new InvalidOperationException($"Unexpected separator row in {(menu == nodes ? tree.Name : "standard")} context menu. " +
                    string.Join(", ", Enumerable.Range(0, 3).Select(i => (menu.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement)?.Visibility)));
            CheckMenuRows(menu, menu);
        }
    }

    private static void LayoutContextMenu(ContextMenu menu)
    {
        if (!menu.IsInitialized)
        {
            menu.BeginInit();
            menu.EndInit();
        }
        menu.Visibility = Visibility.Visible;
        menu.ApplyTemplate();
        menu.Measure(new Size(360, 360));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
    }

    private void CheckKitbashMenus(string theme, Grid grid)
    {
        CheckContextMenus(CaptureSurface.Elements(grid).OfType<TreeView>().Single(t => t.Resources.Contains("NodeContextMenu")));
        var bar = CaptureSurface.Elements(grid).OfType<Menu>().Single(menu => menu.ItemsSource is IEnumerable<ToolbarItem>);
        var menus = new Dictionary<string, FrameworkElement>();
        var steps = new List<double>();
        foreach (var key in new[] { "File", "Debug", "Tools", "Rendering" })
        {
            var model = bar.Items.Cast<ToolbarItem>().Single(item => item.Name == _language.Get("KitbashTool.Menu." + key));
            var header = (MenuItem)bar.ItemContainerGenerator.ContainerFromItem(model);
            var (_, panel) = MeasureMenu(header);
            menus.Add(key, panel);
            var commands = model.Children.Where(item => !item.IsSeparator).ToArray();
            var rows = model.Children.Select(item => (MenuItem)header.ItemContainerGenerator.ContainerFromItem(item))
                .Where(row => row.Visibility != Visibility.Collapsed).ToArray();
            if (key == "File" && (commands.Length != 5 || model.Children.Count != 7) ||
                !rows.Select(row => row.DataContext).SequenceEqual(commands) ||
                rows.Any(row => !ReferenceEquals(row.Command, ((ToolbarItem)row.DataContext).Action?.Command)))
                throw new InvalidOperationException($"Kitbash {key}: unexpected menu order, visible separator or command binding.");
            var tops = rows.Select(row => row.TranslatePoint(default, panel).Y).ToArray();
            steps.AddRange(tops.Zip(tops.Skip(1), (a, b) => b - a));
            Console.WriteLine($"Kitbash {key}: row positions {string.Join(", ", tops)}");
        }
        if (steps.Min() <= 0 || steps.Max() - steps.Min() > 1)
            throw new InvalidOperationException($"Uneven Kitbash menu spacing: {string.Join(", ", steps)}");
        SaveMenuPair(menus["File"], menus["Tools"], new Point(menus["File"].ActualWidth + 10, 0),
            Path.Combine(output, "menus", $"{theme}-KitbashFileAndTools.png"));
    }

    // Measure the native template children in memory, without opening desktop popup windows.
    private static (Popup Popup, FrameworkElement Content) MeasureMenu(MenuItem item)
    {
        item.ApplyTemplate();
        if (item.Template.FindName("PART_Popup", item) is not Popup { Child: FrameworkElement content } popup ||
            BindingOperations.GetBinding(popup, Popup.IsOpenProperty)?.Path.Path != nameof(MenuItem.IsSubmenuOpen))
            throw new InvalidOperationException($"Missing menu popup binding on {item.Header}.");
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        content.Arrange(new Rect(content.DesiredSize));
        content.UpdateLayout();
        return (popup, content);
    }

    private static void SaveMenuPair(FrameworkElement parent, FrameworkElement child, Point origin, string path)
    {
        var surface = new DrawingVisual();
        var size = new Size(origin.X + child.ActualWidth + 16, Math.Max(parent.ActualHeight, origin.Y + child.ActualHeight) + 16);
        using (var draw = surface.RenderOpen())
        {
            draw.DrawRectangle((Brush)parent.FindResource("Appearance.Surface.Canvas"), null, new Rect(size));
            draw.DrawRectangle(new VisualBrush(parent) { AutoLayoutContent = false }, null, new Rect(new Point(8, 8), parent.RenderSize));
            draw.DrawRectangle(new VisualBrush(child) { AutoLayoutContent = false }, null, new Rect(origin + new Vector(8, 8), child.RenderSize));
        }
        var image = new RenderTargetBitmap((int)Math.Ceiling(size.Width * 1.5), (int)Math.Ceiling(size.Height * 1.5), 144, 144, PixelFormats.Pbgra32);
        image.Render(surface);
        CaptureSurface.WritePng(image, path);
    }
}
