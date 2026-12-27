using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashViewportLayout(ThemeStyles theme, LayoutEdits edits, Action requestScan)
{
    internal const double Inset = 10;
    private const double Radius = 8;
    private const double MenuHeight = 30;
    private const double ToolHeight = 36;
    private const double RailTop = Inset + ToolHeight + Inset;
    private KitbashPanelHandles _handles = null!;

    public void Attach(Grid grid, UserControl explorer, UserControl inspector, ContentControl node)
    {
        var menuView = grid.Children.OfType<UserControl>().Single(item => item.GetType().Name == "MenuBarView");
        var menu = (DockPanel)menuView.Content;
        var strip = menu.Children.OfType<Grid>().Single(row => row.Children.OfType<ToolBarTray>().Any());
        var viewport = grid.Children.OfType<Grid>().Single(row => row.Children.OfType<ToolBarTray>().Any());
        var player = viewport.Children.OfType<UserControl>().Single(view => view.GetType().Name == "AnimationPlayerView");

        // All six rows below the menu share one scene. Expanding the player only
        // changes the available overlay area, never the camera's render target.
        edits.Set(grid.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(MenuHeight));
        edits.Set(grid.RowDefinitions[1], RowDefinition.HeightProperty, new GridLength(Inset));
        AddRow(new GridLength(KitbashHud.AxisSize));
        AddRow(GridLength.Auto);
        _handles = new KitbashPanelHandles(grid, theme, edits);
        PlaceAnimation(grid, viewport, player);

        edits.Set(viewport, Grid.ColumnSpanProperty, 3);
        edits.Set(viewport, Grid.RowSpanProperty, 6);
        edits.Set(viewport, Panel.ZIndexProperty, -1);
        edits.Set(viewport.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(0));
        Round(viewport);
        PlaceInspector(grid, explorer, inspector, node);
        KitbashHud.Attach(grid, viewport, edits, _handles);
        // Contextual prompts and numeric transforms stay in the free space left of the inspector.
        foreach (var panel in viewport.Children.OfType<FrameworkElement>().Where(item =>
                     Grid.GetColumn(item) == 1 && item is Grid or Border).ToArray())
        {
            edits.Move(viewport, grid, panel, grid.Children.Count);
            edits.Set(panel, Grid.ColumnProperty, 0);
            edits.Set(panel, Grid.RowProperty, 1);
            edits.Set(panel, Grid.RowSpanProperty, 4);
            edits.Set(panel, FrameworkElement.MarginProperty, new Thickness(56, RailTop, 4, 0));
            if (panel is Border prompt)
            {
                edits.Set(prompt, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Bottom);
                edits.Set(prompt, Border.CornerRadiusProperty, new CornerRadius(Radius));
            }
        }
        PlaceTools(grid, viewport, menuView, menu, strip);

        void AddRow(GridLength height)
        {
            var row = new RowDefinition { Height = height };
            grid.RowDefinitions.Add(row);
            edits.OnRestore(() => grid.RowDefinitions.Remove(row));
        }
    }

    private void PlaceAnimation(Grid grid, Grid viewport, UserControl player)
    {
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(0), BorderThickness = new Thickness(0), Focusable = false,
        };
        var card = new Border
        {
            Name = "AppearanceKitbashPlayer", CornerRadius = new CornerRadius(Radius),
            BorderThickness = new Thickness(1), Margin = new Thickness(Inset, 0, Inset, Inset),
            Child = scroll,
        };
        card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
        card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
        Grid.SetRow(card, 6);
        Grid.SetColumnSpan(card, 3);
        edits.Add(grid, card, grid.Children.Count);
        edits.MoveToContent(viewport, scroll, player);
        new KitbashAnimationPlayer(theme, edits).Attach(player);
        Round(card);
        _handles.Add(KitbashPanel.Player, card);

        // Keep the header and axis reachable even when both file pickers are expanded.
        void LimitHeight() => card.MaxHeight = Math.Max(32, grid.ActualHeight - MenuHeight - KitbashHud.AxisSize - 180);
        void Resize(object sender, SizeChangedEventArgs args) => LimitHeight();
        LimitHeight();
        grid.SizeChanged += Resize;
        edits.OnRestore(() => grid.SizeChanged -= Resize);
    }

    private void PlaceInspector(Grid grid, UserControl explorer, UserControl inspector, ContentControl node)
    {
        var gutter = grid.Children.OfType<GridSplitter>().Single(item => Grid.GetColumn(item) == 1);
        var rightMargin = new Thickness(0, 0, Inset, 0);
        edits.Set(gutter, Grid.RowProperty, 2);
        edits.Set(gutter, Grid.RowSpanProperty, 3);
        edits.Set(explorer, Grid.RowProperty, 2);
        edits.Set(explorer, Grid.RowSpanProperty, 1);
        edits.Set(explorer, FrameworkElement.MarginProperty, rightMargin);
        edits.Set(inspector, FrameworkElement.MarginProperty, rightMargin);
        Round(explorer);
        Round(inspector, top: false);

        var surface = new Border { Name = "AppearanceKitbashSidebarSurface", CornerRadius = new CornerRadius(Radius) };
        surface.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
        var card = new Border
        {
            Name = "AppearanceKitbashSidebarCard", CornerRadius = new CornerRadius(Radius),
            BorderThickness = new Thickness(1), IsHitTestVisible = false, SnapsToDevicePixels = true,
        };
        card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
        foreach (var layer in new[] { surface, card })
        {
            Grid.SetColumn(layer, 2);
            Grid.SetRow(layer, 2);
            Grid.SetRowSpan(layer, 3);
            layer.Margin = rightMargin;
        }
        edits.Add(grid, surface, 0);
        Panel.SetZIndex(card, 1);
        edits.Add(grid, card, grid.Children.Count);
        var edge = new SplitterEdge(grid, card, left: true, edits) { Splitter = gutter };
        var divider = grid.Children.OfType<GridSplitter>().Single(item => Grid.GetRow(item) == 3);
        var empty = new LayoutEdits();
        var hidden = false;
        void SelectionChanged(object? sender, EventArgs args)
        {
            empty.Restore();
            if (hidden)
            {
                foreach (var layer in new UIElement[] { gutter, explorer, divider, inspector, surface, card })
                    empty.Set(layer, UIElement.VisibilityProperty, Visibility.Hidden);
                return;
            }
            if (node.Content != null)
                return;
            empty.Set(inspector, UIElement.VisibilityProperty, Visibility.Collapsed);
            empty.Set(divider, UIElement.VisibilityProperty, Visibility.Collapsed);
            foreach (var layer in new FrameworkElement[] { surface, card, edge, gutter })
                empty.Set(layer, Grid.RowSpanProperty, 1);
        }
        var content = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(ContentControl));
        content.AddValueChanged(node, SelectionChanged);
        edits.OnRestore(() =>
        {
            content.RemoveValueChanged(node, SelectionChanged);
            empty.Restore();
        });
        _handles.Add(KitbashPanel.Sidebar, card, hide =>
        {
            hidden = hide;
            SelectionChanged(null, EventArgs.Empty);
        });
    }

    private void PlaceTools(Grid grid, Grid viewport, UserControl menuView, DockPanel menu, Grid strip)
    {
        // Keep MenuBarRoot, its input handlers and the provider's ElementName binding intact.
        // A null background lets input in the gaps reach the scene underneath.
        edits.Set(menuView, Grid.RowSpanProperty, 3);
        edits.Set(menuView, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
        edits.Set(menuView, Control.BackgroundProperty, null);
        edits.Set(menu, Panel.BackgroundProperty, null);
        edits.Set(menu, DockPanel.LastChildFillProperty, false);
        var items = menu.Children.OfType<Menu>().Single();
        HideFileSeparators(items);
        edits.Set(items, FrameworkElement.MinHeightProperty, 0d);
        edits.Set(items, FrameworkElement.HeightProperty, MenuHeight - 5);
        edits.Set(items, FrameworkElement.MarginProperty, new Thickness(4, 5, 0, 0));
        edits.Set(items, Control.PaddingProperty, new Thickness(0));
        edits.Set(items, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        edits.Set(strip, FrameworkElement.MarginProperty, new Thickness(Inset, Inset, 3, 0));

        var top = strip.Children.OfType<ToolBarTray>().Single();
        var side = viewport.Children.OfType<ToolBarTray>().Single();
        StyleTray(top, false);
        StyleTray(side, true);
        var tools = Wrap(strip, top, "AppearanceKitbashTools", 0);
        // Keep a final button slot outside the tray's overflow calculation.
        tools.Padding = new Thickness(0, 0, KitbashPanelHandles.EndInset, 0);
        tools.VerticalAlignment = VerticalAlignment.Center;
        var rail = Wrap(viewport, side, "AppearanceKitbashRail", 0);
        rail.Padding = new Thickness(0, 0, 0, KitbashPanelHandles.EndInset);
        edits.Move(viewport, grid, rail, grid.Children.Count);
        Grid.SetRow(rail, 1);
        Grid.SetRowSpan(rail, 5);
        rail.Margin = new Thickness(Inset, RailTop, 0, 56);
        rail.VerticalAlignment = VerticalAlignment.Top;
        Round(rail);
        Panel.SetZIndex(rail, 1);
        _handles.Add(KitbashPanel.Tools, tools);
        _handles.Add(KitbashPanel.Rail, rail);

        if (strip.Children.OfType<ContentControl>().SingleOrDefault() is { } widget)
        {
            var options = Wrap(strip, widget, "AppearanceKitbashViewportOptions", 1);
            options.Padding = new Thickness(7, 4, KitbashPanelHandles.EndInset, 4);
            options.Margin = new Thickness(Inset, 0, 0, 0);
            options.MinHeight = ToolHeight;
            options.VerticalAlignment = VerticalAlignment.Center;
            // A provider may withdraw its widget. In that case there is nothing to restore.
            var hidden = false;
            void WidgetChanged(object? sender, EventArgs args) =>
                options.Visibility = hidden && widget.Visibility == Visibility.Visible ? Visibility.Hidden : widget.Visibility;
            var visible = DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty, typeof(ContentControl));
            visible.AddValueChanged(widget, WidgetChanged);
            edits.OnRestore(() => visible.RemoveValueChanged(widget, WidgetChanged));
            _handles.Add(KitbashPanel.Options, options, hide =>
            {
                hidden = hide;
                WidgetChanged(null, EventArgs.Empty);
            });
        }
    }

    private Border Wrap(Grid owner, FrameworkElement control, string name, int column)
    {
        var card = new Border
        {
            Name = name, CornerRadius = new CornerRadius(Radius), HorizontalAlignment = HorizontalAlignment.Left,
            BorderThickness = new Thickness(1), SnapsToDevicePixels = true,
        };
        card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
        card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
        card.Resources["ToolBarTrayBackground"] = Brushes.Transparent;
        Grid.SetColumn(card, column);
        edits.Add(owner, card, owner.Children.IndexOf(control));
        edits.MoveToChild(owner, card, control);
        return card;
    }

    private void HideFileSeparators(Menu menu)
    {
        if (menu.Resources[typeof(MenuItem)] is not Style native)
            return;

        // Each separator occupies a full MenuItem row. Collapse the container, preserving the native commands.
        var rows = new Style(typeof(MenuItem), native);
        var separator = new DataTrigger { Binding = new Binding("IsSeparator"), Value = true };
        separator.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        rows.Triggers.Add(separator);

        var headers = new Style(typeof(MenuItem), native);
        var file = new DataTrigger
        {
            Binding = new Binding("NameAttribute.Value"),
            Value = new LocExtension("KitbashTool.Menu.File").ProvideValue(null!),
        };
        file.Setters.Add(new Setter(ItemsControl.ItemContainerStyleProperty, rows));
        headers.Triggers.Add(file);
        edits.Set(menu, ItemsControl.ItemContainerStyleProperty, headers);
    }

    private void StyleTray(ToolBarTray tray, bool vertical)
    {
        // Compacting the first buttons can bring additional items out of WPF overflow.
        void RefreshBands(object sender, SizeChangedEventArgs args) => requestScan();
        tray.SizeChanged += RefreshBands;
        edits.OnRestore(() => tray.SizeChanged -= RefreshBands);
        edits.Set(tray, ToolBarTray.IsLockedProperty, true);
        foreach (var band in tray.ToolBars)
        {
            edits.Set(band, Control.TemplateProperty, theme.KitbashTemplate("ToolBand"));
            edits.Set(band, Control.BackgroundProperty, Brushes.Transparent);
            edits.Set(band, Control.BorderThicknessProperty, new Thickness(0));
            edits.Set(band, Control.PaddingProperty, vertical ? new Thickness(4, 4, 4, 2) : new Thickness(5, 3, 4, 3));
        }
    }

    private void Round(FrameworkElement element, bool top = true, bool bottom = true)
    {
        var clip = new RectangleGeometry { RadiusX = Radius, RadiusY = Radius };
        void Update() => clip.Rect = new Rect(0, top ? 0 : -Radius, element.ActualWidth,
            element.ActualHeight + (top && bottom ? 0 : Radius));
        void Resized(object sender, SizeChangedEventArgs args) => Update();
        Update();
        edits.Set(element, UIElement.ClipProperty, clip);
        element.SizeChanged += Resized;
        edits.OnRestore(() => element.SizeChanged -= Resized);
    }
}
