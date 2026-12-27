using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using GameWorld.Core.WpfWindow;

namespace Editors.Appearance.Compatibility;

// The camera surface spans the overlay rows. Only the floating controls and
// their resize grips intercept pointer input over the scene.
internal sealed class SceneOverlay
{
    internal const double Inset = KitbashViewportLayout.Inset;
    internal const double Axis = KitbashHud.AxisSize;
    internal KitbashPanelHandles Handles { get; }

    internal SceneOverlay(Grid grid, FrameworkElement viewport, int firstRow, string editor, ThemeStyles theme, LayoutEdits edits)
    {
        var host = viewport as ContentControl ?? ((Grid)viewport).Children.OfType<ContentControl>().Single();
        var game = (WpfGame)host.Content;
        edits.Set(viewport, Grid.RowProperty, firstRow);
        edits.Set(viewport, Grid.RowSpanProperty, Math.Max(1, grid.RowDefinitions.Count - firstRow));
        edits.Set(viewport, Grid.ColumnProperty, 0);
        edits.Set(viewport, Grid.ColumnSpanProperty, Math.Max(1, grid.ColumnDefinitions.Count));
        edits.Set(viewport, Panel.ZIndexProperty, -1);
        Round(viewport, edits);
        Handles = new KitbashPanelHandles(grid, theme, edits, editor, firstRow);
        KitbashHud.Attach(grid, game, edits, Handles, firstRow, editor is "Bmd" or "Csc" ?
            stats => BmdDisplay.Stats(stats, BmdDisplay.Text) : null);
    }

    internal static void Round(FrameworkElement element, LayoutEdits edits)
    {
        var clip = new RectangleGeometry(new Rect(element.RenderSize), 8, 8);
        void Resize(object sender, SizeChangedEventArgs e) => clip.Rect = new Rect(e.NewSize);
        edits.Set(element, UIElement.ClipProperty, clip);
        element.SizeChanged += Resize;
        edits.OnRestore(() => element.SizeChanged -= Resize);
    }

    internal static Border PanelCard(string name)
    {
        var card = new Border
        {
            Name = name, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            SnapsToDevicePixels = true,
        };
        card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
        card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
        return card;
    }

    internal void Player(Grid grid, UserControl player, LayoutEdits edits)
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            BorderThickness = default, Padding = default, Focusable = false,
        };
        var card = PanelCard("AppearanceEditorHostPlayerCard");
        card.Margin = new Thickness(Inset, 0, Inset, Inset);
        card.Child = scroll;
        Grid.SetRow(card, Grid.GetRow(player));
        Grid.SetColumnSpan(card, grid.ColumnDefinitions.Count);
        edits.Add(grid, card, grid.Children.Count);
        edits.MoveToContent(grid, scroll, player);
        Round(card, edits);
        Handles.Add(KitbashPanel.Player, card);
        void Limit() => card.MaxHeight = Math.Max(32, grid.ActualHeight - Axis - 200);
        void Resize(object sender, SizeChangedEventArgs e) => Limit();
        Limit();
        grid.SizeChanged += Resize;
        edits.OnRestore(() => grid.SizeChanged -= Resize);
    }
}
