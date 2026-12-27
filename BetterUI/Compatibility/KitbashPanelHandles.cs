using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Material.Icons;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Shared.Core.Settings;
using Shared.CoreLog;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashPanelHandles
{
    internal const double EndInset = 28;
    private readonly Canvas _layer = new() { ClipToBounds = true };
    private readonly List<Handle> _handles = [];
    internal Func<KitbashPanel, bool>? Available { get; set; }
    private readonly ThemeStyles _theme;
    private readonly string? _editor;
    private readonly ApplicationSettingsService? _store =
        (Application.Current as IAssetEditorMain)?.ServiceProvider.GetService<ApplicationSettingsService>();

    internal KitbashPanelHandles(Grid grid, ThemeStyles theme, LayoutEdits edits, string? editor = null, int firstRow = 1)
    {
        _theme = theme;
        _editor = editor;
        // The canvas has no background. Only the small visible buttons take pointer input.
        Grid.SetRow(_layer, firstRow);
        Grid.SetRowSpan(_layer, Math.Max(1, grid.RowDefinitions.Count - firstRow));
        Grid.SetColumnSpan(_layer, Math.Max(1, grid.ColumnDefinitions.Count));
        Panel.SetZIndex(_layer, 5);
        edits.Add(grid, _layer, grid.Children.Count);
        grid.IsVisibleChanged += VisibilityChanged;
        grid.LayoutUpdated += Layout;
        edits.OnRestore(() =>
        {
            grid.IsVisibleChanged -= VisibilityChanged;
            grid.LayoutUpdated -= Layout;
        });
    }

    private AppearanceSettings? Settings => _store?.GetPluginSettings<AppearanceSettings>(AppearancePlugin.Id);

    private KitbashPanel Hidden(AppearanceSettings settings) => _editor == null ? settings.HiddenKitbashPanels :
        settings.HiddenViewportPanels?.GetValueOrDefault(_editor) ?? KitbashPanel.None;

    public void Add(KitbashPanel part, FrameworkElement anchor, Action<bool>? change = null)
    {
        var button = new Button
        {
            Name = "AppearanceKitbashHandle" + part, Style = _theme.KitbashPanelHandleStyle,
            MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(0),
            Visibility = Visibility.Hidden, Focusable = false, IsTabStop = false, Cursor = Cursors.Hand,
        };
        var handle = new Handle(part, anchor, button, change ?? (hidden =>
            anchor.Visibility = !hidden ? Visibility.Visible :
                part == KitbashPanel.Player ? Visibility.Collapsed : Visibility.Hidden));
        _handles.Add(handle);
        _layer.Children.Add(button);
        handle.Apply(Settings is { } current && Hidden(current).HasFlag(part));
        button.Click += (_, e) =>
        {
            e.Handled = true;
            handle.Apply(!handle.Hidden);
            Arrange();
            if (Settings is not { } settings)
                return;
            var flags = handle.Hidden ? Hidden(settings) | part : Hidden(settings) & ~part;
            if (_editor == null)
                settings.HiddenKitbashPanels = flags;
            else if (flags == KitbashPanel.None)
                settings.HiddenViewportPanels?.Remove(_editor);
            else
                (settings.HiddenViewportPanels ??= [])[_editor] = flags;
            try { _store!.Save(); }
            catch (Exception error)
            {
                Logging.Create<KitbashPanelHandles>().Here().Warning(error, "Could not save viewport panel visibility");
            }
        };
    }

    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is true && Settings is { } settings)
            foreach (var handle in _handles)
                if (handle.Hidden != Hidden(settings).HasFlag(handle.Part))
                    handle.Apply(!handle.Hidden);
        Arrange();
    }

    private void Layout(object? sender, EventArgs args) => Arrange();

    private void Arrange()
    {
        if (!_layer.IsVisible || _layer.ActualWidth <= 0 || _layer.ActualHeight <= 0)
            return;
        foreach (var handle in _handles)
        {
            var button = handle.Button;
            var anchor = handle.Anchor;
            if (!anchor.IsDescendantOf((Grid)_layer.Parent))
                continue;
            var show = (handle.Hidden || anchor.IsVisible) && Available?.Invoke(handle.Part) != false;
            if (handle.Part == KitbashPanel.Options && anchor.Visibility == Visibility.Collapsed ||
                anchor.Parent is UIElement { IsVisible: false })
                show = false;
            if (show)
            {
                var bounds = new Rect(anchor.TranslatePoint(new Point(), _layer), anchor.RenderSize);
                var location = handle.Position(bounds, _layer.RenderSize);
                if (Canvas.GetLeft(button) != location.X) Canvas.SetLeft(button, location.X);
                if (Canvas.GetTop(button) != location.Y) Canvas.SetTop(button, location.Y);
            }
            if (show != (button.Visibility == Visibility.Visible))
                button.Visibility = show ? Visibility.Visible : Visibility.Hidden;
        }
    }

    private sealed class Handle(KitbashPanel part, FrameworkElement anchor, Button button, Action<bool> change)
    {
        public KitbashPanel Part => part;
        public FrameworkElement Anchor => anchor;
        public Button Button => button;
        public bool Hidden { get; private set; }

        public void Apply(bool hidden)
        {
            Hidden = hidden;
            change(hidden);
            var icon = part switch
            {
                KitbashPanel.Tools or KitbashPanel.Options =>
                    hidden ? MaterialIconKind.ChevronDown : MaterialIconKind.ChevronUp,
                KitbashPanel.Player or KitbashPanel.Timeline or KitbashPanel.Playback or KitbashPanel.Status =>
                    hidden ? MaterialIconKind.ChevronUp : MaterialIconKind.ChevronDown,
                KitbashPanel.Rail or KitbashPanel.Stats or KitbashPanel.Effects =>
                    hidden ? MaterialIconKind.ChevronRight : MaterialIconKind.ChevronLeft,
                _ => hidden ? MaterialIconKind.ChevronLeft : MaterialIconKind.ChevronRight,
            };
            var glyph = KitbashStyles.Icon(icon, 16);
            button.Tag = hidden || part is KitbashPanel.Axis or KitbashPanel.Stats ? "Scene" : null;
            glyph.SetBinding(Control.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
            button.Content = glyph;
            button.Height = hidden ? 26 : part switch
            {
                KitbashPanel.Axis => 17, // Inside the corner, outside the six camera targets.
                KitbashPanel.Stats => 19,
                KitbashPanel.Tools or KitbashPanel.Rail => EndInset,
                _ => 22,
            };
            button.Width = !hidden && part == KitbashPanel.Rail ? 30 : button.Height;
            var tip = string.Format(KitbashStyles.Loc(hidden ? "Panels.Show" : "Panels.Hide"),
                KitbashStyles.Loc("Panels." + part));
            button.ToolTip = tip;
            AutomationProperties.SetName(button, tip);
        }

        public Point Position(Rect area, Size viewport)
        {
            var w = button.Width;
            var h = button.Height;
            var cy = area.Top + (area.Height - h) / 2;
            var cx = area.Left + (area.Width - w) / 2;
            var point = Hidden ? part switch
            {
                KitbashPanel.Tools or KitbashPanel.Options => new Point(cx, 0),
                KitbashPanel.Player or KitbashPanel.Timeline or KitbashPanel.Playback or KitbashPanel.Status =>
                    new Point((viewport.Width - w) / 2, viewport.Height - h),
                KitbashPanel.Effects => new Point(0, area.Top + 1),
                KitbashPanel.Rail or KitbashPanel.Stats => new Point(0, cy),
                KitbashPanel.Axis => new Point(viewport.Width - w, cy),
                _ => new Point(viewport.Width - w, area.Top + 1),
            } : part switch
            {
                KitbashPanel.Tools or KitbashPanel.Options => new Point(area.Right - w - 4, cy),
                KitbashPanel.Rail => new Point(cx, area.Bottom - h - 4),
                KitbashPanel.Sidebar or KitbashPanel.Tree or KitbashPanel.Details => new Point(area.Right - w - 6, area.Top + 3),
                KitbashPanel.Effects or KitbashPanel.Player or KitbashPanel.Timeline or KitbashPanel.Playback or KitbashPanel.Status =>
                    new Point(area.Left + 6, area.Top + 3),
                KitbashPanel.Stats => new Point(Math.Min(area.Left + 72, area.Right - w), area.Top),
                _ => new Point(area.Right - w, area.Top),
            };
            return new Point(Math.Clamp(point.X, 0, Math.Max(0, viewport.Width - w)),
                Math.Clamp(point.Y, 0, Math.Max(0, viewport.Height - h)));
        }
    }
}
