using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Material.Icons;
using Shared.CoreLog;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles(ThemeStyles theme)
{
    internal const string FrameName = "AppearanceVisualEditorFrame";
    private const string Bmd = "Editors.BmdEditor.Views.BmdEditorView";
    private const string Csc = "Editors.CscEditor.Views.CscEditorView";
    private const string Vfx = "Editors.VfxEditor.Views.VfxEditorView";
    private const string Texture = "TextureEditor.Views.TexturePreviewView";
    private const string Twui = "Editors.Twui.Editor.Presentation.TwuiMainView";
    private readonly Dictionary<UserControl, EditorLayout> _views = [];
    private readonly HashSet<UserControl> _applying = [];
    private bool _active;

    internal sealed record Workspace(Border Surface, GridSplitter? RightGutter = null, GridSplitter? BottomGutter = null);

    internal static bool Matches(FrameworkElement view) => view.GetType().FullName is Bmd or Csc or Vfx or Texture or Twui;

    internal static bool IsInEditor(DependencyObject node)
    {
        for (var parent = VisualTreeHelper.GetParent(node); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is UserControl view && Matches(view))
                return true;
        return false;
    }

    public void Attach(Application app)
    {
        _active = true;
        foreach (Window window in app.Windows)
            foreach (var view in EditorSurfaceStyles.Descendants(window).OfType<UserControl>().Where(Matches).ToArray())
                TryApply(view);
    }

    public void Restore()
    {
        _active = false;
        foreach (var view in _views.Keys.ToArray())
            Detach(view);
    }

    internal Workspace? GetWorkspace(UserControl view) => _views.GetValueOrDefault(view)?.AccentWorkspace;

    private void Unloaded(object sender, RoutedEventArgs args) => Detach((UserControl)sender);

    private void Detach(UserControl view)
    {
        view.Unloaded -= Unloaded;
        if (_views.Remove(view, out var editor))
            editor.Restore();
    }

    internal bool TryApply(UserControl view)
    {
        if (!_active || !view.IsLoaded || !Matches(view))
            return false;
        if (_views.ContainsKey(view))
            return true;
        if (!_applying.Add(view))
            return false;
        var editor = new EditorLayout(view, theme);
        try
        {
            editor.Attach();
            _views.Add(view, editor);
            view.Unloaded += Unloaded;
            return true;
        }
        catch (Exception error)
        {
            editor.Restore();
            Logging.Create<Batch2EditorStyles>().Here().Error(error, "Could not adapt {View}", view.GetType().FullName);
            return false;
        }
        finally { _applying.Remove(view); }
    }

    private sealed partial class EditorLayout(UserControl view, ThemeStyles theme)
    {
        private readonly LayoutEdits _layout = new();
        private readonly Dictionary<FrameworkElement, LayoutEdits> _realized = [];
        private bool _refreshing;
        public Workspace? AccentWorkspace { get; private set; }

        public void Attach()
        {
            var selections = TreeSelections();
            var native = (Panel)view.Content;
            var frame = new Grid { Name = FrameName, UseLayoutRounding = false };
            _layout.WrapContent(view, frame);
            switch (view.GetType().FullName)
            {
                case Bmd: Scene((Grid)native, cinematic: false); break;
                case Csc: Scene((Grid)native, cinematic: true); break;
                case Vfx: Effects((DockPanel)native, frame); break;
                case Texture: TexturePreview((DockPanel)native, frame); break;
                case Twui: TwuiLayout((Grid)native); break;
            }
            view.LayoutUpdated += Refresh;
            _layout.OnRestore(() => view.LayoutUpdated -= Refresh);
            RestoreTreeSelections(selections);
        }

        public void Restore()
        {
            var selections = TreeSelections();
            view.LayoutUpdated -= Refresh;
            foreach (var edits in _realized.Values.Reverse())
                edits.Restore();
            _realized.Clear();
            _layout.Restore();
            if (view.IsLoaded)
                RestoreTreeSelections(selections);
        }

        private (TreeView Tree, object Selected)[] TreeSelections() =>
            EditorSurfaceStyles.Descendants(view).OfType<TreeView>().Where(tree => tree.SelectedItem != null)
                .Select(tree => (tree, tree.SelectedItem)).ToArray();

        private void RestoreTreeSelections((TreeView Tree, object Selected)[] selections)
        {
            if (selections.Length == 0)
                return;
            view.UpdateLayout();
            foreach (var (tree, selected) in selections)
            {
                if (tree.SelectedItem != null)
                    continue;
                var row = EditorSurfaceStyles.Descendants(tree).OfType<TreeViewItem>().FirstOrDefault(item =>
                    ReferenceEquals(item.DataContext, selected));
                row?.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
            }
        }

        private static string Loc(string name) =>
            (string)new LocExtension("Appearance.VisualEditors." + name).ProvideValue(null!);

        private static IEnumerable<FrameworkElement> Nodes(DependencyObject root) =>
            AnimationEditorForms.Nodes(root);

        private static string? Path(DependencyObject element, DependencyProperty property) =>
            BindingOperations.GetBinding(element, property)?.Path?.Path;

        private static string? Command(ButtonBase button) => Path(button, ButtonBase.CommandProperty);

        private static Border CreateCard(string name, bool workspace)
        {
            var card = new Border
            {
                Name = name, CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(workspace ? 0 : 1), Padding = new Thickness(workspace ? 1 : 0),
                SnapsToDevicePixels = true,
            };
            card.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
            card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
            Clip(card, 8);
            return card;
        }

        private static void Clip(Border card, double radius)
        {
            var clip = new RectangleGeometry { RadiusX = radius, RadiusY = radius };
            card.Clip = clip;
            card.SizeChanged += (_, _) => clip.Rect = new Rect(card.RenderSize);
        }

        private Border Card(Panel parent, FrameworkElement child, string name, bool workspace = false)
        {
            var card = CreateCard(name, workspace);
            Grid.SetColumn(card, Grid.GetColumn(child));
            Grid.SetRow(card, Grid.GetRow(child));
            Grid.SetRowSpan(card, Grid.GetRowSpan(child));
            Grid.SetColumnSpan(card, Grid.GetColumnSpan(child));
            DockPanel.SetDock(card, DockPanel.GetDock(child));
            _layout.Add(parent, card, parent.Children.IndexOf(child));
            _layout.MoveToChild(parent, card, child);
            return card;
        }

        private void Section(GroupBox group, string name)
        {
            _layout.Set(group, FrameworkElement.NameProperty, name);
            _layout.OverrideResourceValue(group, Control.TemplateProperty, theme.VisualTemplate("VisualGroup"));
            _layout.Set(group, FrameworkElement.MarginProperty, new Thickness(0));
            _layout.Set(group, Control.PaddingProperty, new Thickness(0));
        }

        private void Gutter(Grid grid, GridSplitter splitter, bool horizontal, Border[] before, Border[] after)
        {
            _layout.Set(splitter, FrameworkElement.NameProperty, "AppearanceVisualGutter");
            _layout.OverrideResourceValue(splitter, Control.TemplateProperty, theme.WorkspaceTemplate("GutterSplitter"));
            _layout.OverrideResourceValue(splitter, Control.BackgroundProperty, Brushes.Transparent);
            _layout.Set(splitter, Panel.ZIndexProperty, 3);
            _layout.Set(splitter, FrameworkElement.MarginProperty, new Thickness(0));
            _layout.Set(splitter, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _layout.Set(splitter, GridSplitter.ResizeBehaviorProperty, GridResizeBehavior.PreviousAndNext);
            _layout.Set(splitter, GridSplitter.ResizeDirectionProperty, horizontal ? GridResizeDirection.Rows : GridResizeDirection.Columns);
            _layout.Set(splitter, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            _layout.Set(splitter, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            _layout.Set(splitter, FrameworkElement.CursorProperty, horizontal ? Cursors.SizeNS : Cursors.SizeWE);
            if (horizontal)
                _layout.Set(grid.RowDefinitions[Grid.GetRow(splitter)], RowDefinition.HeightProperty, new GridLength(7));
            else
                _layout.Set(grid.ColumnDefinitions[Grid.GetColumn(splitter)], ColumnDefinition.WidthProperty, new GridLength(7));
            foreach (var card in before)
                new SplitterEdge(grid, card, left: false, _layout, horizontal, followCard: true).Splitter = splitter;
            foreach (var card in after)
                new SplitterEdge(grid, card, left: true, _layout, horizontal, followCard: true).Splitter = splitter;
        }

        private void Scroll(ScrollViewer scroll, LayoutEdits edits, Thickness padding)
        {
            edits.OverrideResourceValue(scroll, Control.TemplateProperty, theme.AnimationTemplate("SidebarScrollViewer"));
            edits.OverrideResourceValue(scroll, Control.BackgroundProperty, Brushes.Transparent);
            edits.Set(scroll, Control.PaddingProperty, padding);
            edits.Set(scroll, ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            edits.Set(scroll, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        }

        private void Toolbar(ToolBar bar)
        {
            ToolBand(bar, vertical: false);
            foreach (var button in bar.Items.OfType<ButtonBase>().Where(button => button is not CheckBox))
            {
                var icon = Command(button) switch
                {
                    "NewCommand" or "NewFileCommand" => MaterialIconKind.FilePlusOutline,
                    "OpenCommand" or "OpenFileCommand" => MaterialIconKind.FolderOpenOutline,
                    "RefreshCommand" => MaterialIconKind.Refresh,
                    "SaveCommand" or "SaveFileCommand" => MaterialIconKind.ContentSaveOutline,
                    "SaveFileAsCommand" => MaterialIconKind.ContentSaveEditOutline,
                    "ExportCommand" => MaterialIconKind.FileExportOutline,
                    "UndoCommand" => MaterialIconKind.UndoVariant,
                    "RedoCommand" => MaterialIconKind.RedoVariant,
                    "DeleteSelectedCommand" => MaterialIconKind.DeleteOutline,
                    // The CSC buttons commit the focused field in their native Click handlers.
                    null when view.GetType().FullName == Csc && Path(button, UIElement.IsEnabledProperty) == "CanUndo" =>
                        MaterialIconKind.UndoVariant,
                    null when view.GetType().FullName == Csc && Path(button, UIElement.IsEnabledProperty) == "CanRedo" =>
                        MaterialIconKind.RedoVariant,
                    _ => throw new InvalidOperationException("The native visual editor toolbar actions have changed."),
                };
                ToolbarButton(button, icon, vertical: false);
            }
            if (bar.Items.OfType<Menu>().SingleOrDefault() is { } menu)
                ToolbarMenu(menu);
            foreach (var item in bar.Items.OfType<FrameworkElement>().Where(item => item is TextBlock or ComboBox or CheckBox))
                _layout.Set(item, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        }

        private void ToolBand(ToolBar bar, bool vertical)
        {
            _layout.Set(bar, FrameworkElement.NameProperty, vertical ? "AppearanceVisualToolRailBand" : "AppearanceVisualToolBand");
            _layout.Set(bar, FrameworkElement.MarginProperty, new Thickness(0));
            if (!vertical)
                _layout.Set(bar, FrameworkElement.MinHeightProperty, 32d);
            _layout.Set(bar, Control.PaddingProperty, vertical ? new Thickness(4, 5, 4, 0) : new Thickness(6, 2, 4, 2));
            _layout.OverrideResourceValue(bar, Control.TemplateProperty, theme.KitbashTemplate("ToolBand"));
            _layout.OverrideResourceValue(bar, Control.BorderThicknessProperty, new Thickness(0));
            _layout.OverrideResourceValue(bar, Control.BackgroundProperty, Brushes.Transparent);
            foreach (var separator in bar.Items.OfType<Separator>())
            {
                _layout.Set(separator, FrameworkElement.LayoutTransformProperty, Transform.Identity);
                _layout.Set(separator, FrameworkElement.MarginProperty,
                    vertical ? new Thickness(0, 4, 0, 6) : new Thickness(5, 0, 5, 0));
                _layout.OverrideResourceValue(separator, Control.TemplateProperty,
                    theme.KitbashTemplate(vertical ? "ToolbarHorizontalRule" : "ToolbarVerticalRule"));
            }
        }

        private void ToolbarMenu(Menu menu)
        {
            _layout.Set(menu, FrameworkElement.MinHeightProperty, 0d);
            _layout.Set(menu, FrameworkElement.HeightProperty, 24d);
            _layout.Set(menu, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
            _layout.Set(menu, Control.PaddingProperty, new Thickness(0));
            var item = menu.Items.OfType<MenuItem>().Single();
            _layout.RemoveResource(item.Resources, typeof(MenuItem));
            _layout.ReplaceResourceReference(item, Control.BackgroundProperty, "Popup.Static.Background", Brushes.Transparent);
            // Resolve foreground from the active implicit MenuItem style, as the Kitbasher menu does.
            _layout.ReplaceResourceReference(item, Control.ForegroundProperty, "Popup.Static.Foreground", null);
            _layout.OverrideResourceValue(item, Control.TemplateProperty, theme.KitbashTemplate("ToolbarMenuHeader"));
            foreach (var action in item.Items.OfType<MenuItem>())
                _layout.OverrideResourceValue(action, Control.TemplateProperty, theme.CompactMenuItemTemplate);
        }

        private void ToolbarButton(ButtonBase button, MaterialIconKind kind, bool vertical)
        {
            Icon(button, kind, _layout, size: 17, width: vertical ? 30 : 28);
            if (button.Content is Material.Icons.WPF.MaterialIcon icon)
                icon.SetBinding(Control.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
            _layout.OverrideResourceValue(button, Control.BackgroundProperty, Brushes.Transparent);
            _layout.OverrideResourceValue(button, Control.BorderThicknessProperty, new Thickness(0));
            _layout.Set(button, FrameworkElement.MinHeightProperty, 0d);
            _layout.Set(button, FrameworkElement.MarginProperty, vertical ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 1, 0));
            _layout.Set(button, ToolTipService.ShowOnDisabledProperty, true);
        }

        private void ToolbarRule(DockPanel panel, int index)
        {
            var line = new Border
            {
                Name = "AppearanceVisualToolDivider", Height = 1, IsHitTestVisible = false, SnapsToDevicePixels = true,
            };
            line.SetResourceReference(Border.BackgroundProperty, "Appearance.Divider");
            DockPanel.SetDock(line, Dock.Top);
            _layout.Add(panel, line, index);
        }

        private void Icon(ButtonBase button, MaterialIconKind kind, LayoutEdits edits, string? playing = null,
            double size = 16, double width = 28)
        {
            if (button.ToolTip == null && button.Content is string caption)
                edits.Set(button, FrameworkElement.ToolTipProperty, caption);
            if (button.ToolTip == null && playing != null)
                edits.Set(button, FrameworkElement.ToolTipProperty, Loc("PlayPause"));
            if (string.IsNullOrEmpty(AutomationProperties.GetName(button)) &&
                (button.Content as string ?? button.ToolTip as string) is { } name)
                edits.Set(button, AutomationProperties.NameProperty, name);
            var icon = KitbashStyles.Icon(kind, size);
            if (playing != null)
                icon.SetBinding(Material.Icons.WPF.MaterialIcon.KindProperty, new Binding(playing) { Converter = new PlaybackGlyph() });
            edits.Set(button, ContentControl.ContentProperty, icon);
            edits.OverrideResourceValue(button, Control.TemplateProperty,
                theme.KitbashTemplate(button is ToggleButton ? "ToolSwitch" : "ToolButton"));
            edits.Set(button, FrameworkElement.WidthProperty, width);
            edits.Set(button, FrameworkElement.HeightProperty, 28d);
            edits.Set(button, Control.PaddingProperty, new Thickness(0));
            edits.Set(button, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
        }

        private static void ButtonHeight(ButtonBase button, LayoutEdits edits)
        {
            edits.Set(button, FrameworkElement.MinHeightProperty, 28d);
            edits.Set(button, Control.PaddingProperty, new Thickness(7, 2, 7, 2));
        }

        private sealed class PlaybackGlyph : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                value is true ? MaterialIconKind.Pause : MaterialIconKind.Play;

            public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                throw new NotSupportedException();
        }
    }
}
