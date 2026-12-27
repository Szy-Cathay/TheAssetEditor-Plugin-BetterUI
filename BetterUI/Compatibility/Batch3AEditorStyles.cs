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

internal sealed partial class Batch3AEditorStyles(ThemeStyles theme)
{
    private const string TextEditor = "Editors.Shared.Core.Editors.TextEditor.TextEditorView";
    private const string AnimationPack = "Editors.AnimationFragmentEditor.AnimationPack.AnimationPackView";
    private const string Metadata = "Editors.AnimationMeta.Presentation.View.MainEditorView";
    private const string AudioEditor = "Editors.Audio.AudioEditor.Presentation.AudioEditorView";
    private const string AudioExplorer = "Editors.Audio.AudioExplorer.AudioExplorerView";
    private const string Campaign = "Editors.CampaignAnimationSetEditor.Views.CampaignAnimationSetEditorView";
    private const string MusicProject = "Editors.MusicProjectEditor.Views.MusicProjectEditorView";
    private const string MusicDat = "Editors.MusicDatEditor.Views.MusicDatEditorView";
    private const string Exporter = "Editors.AnimationFragmentEditor.AnimationBatchExporter.AnimationBatchExportView";
    internal const string FrameName = "AppearanceDocumentFrame";

    private readonly Dictionary<UserControl, EditorLayout> _views = [];
    private bool _active;

    internal static bool Matches(UserControl view) =>
        view.GetType().FullName is TextEditor or AnimationPack or Metadata or AudioEditor or AudioExplorer or
            Campaign or MusicProject or MusicDat or Exporter;

    internal static bool OwnsSplitter(GridSplitter splitter)
    {
        if (splitter.Name == "AppearanceDocumentGutter")
            return true;
        for (var parent = VisualTreeHelper.GetParent(splitter); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is UserControl view && Matches(view) && view.GetType().FullName != Metadata)
                return true;
        return false;
    }

    internal Batch2EditorStyles.Workspace? GetWorkspace(UserControl view) => _views.GetValueOrDefault(view)?.Workspace;

    public void Attach() => _active = true;

    public void WatchWindow(Window window, LayoutEdits windowEdits)
    {
        // A standalone editor may be materialized or replaced after Window.Loaded.
        window.LayoutUpdated += Discover;
        windowEdits.OnRestore(() => window.LayoutUpdated -= Discover);
        Discover(null, EventArgs.Empty);

        void Discover(object? sender, EventArgs args)
        {
            if (_active && window.IsLoaded && window.Content is FrameworkElement content)
                foreach (var view in Nodes(content).OfType<UserControl>()
                    .Where(v => v.GetType().FullName is TextEditor or AnimationPack or Batch2EditorStyles.Texture).ToArray())
                    if (view.GetType().FullName == Batch2EditorStyles.Texture)
                        theme.VisualEditors.TryApply(view);
                    else if (view.GetType().FullName != TextEditor || !HasAnimationPackParent(view))
                        TryApply(view);
        }
    }

    public bool TryApply(UserControl view)
    {
        if (!_active || !view.IsLoaded || !Matches(view))
            return false;
        if (_views.ContainsKey(view))
            return true;

        var editor = new EditorLayout(view, theme);
        _views.Add(view, editor);
        try
        {
            editor.Attach();
            view.Unloaded += Unloaded;
            return true;
        }
        catch (Exception error)
        {
            Detach(view);
            Logging.Create<Batch3AEditorStyles>().Here().Error(error, "Could not adapt {View}", view.GetType().FullName);
            return false;
        }
    }

    public void Restore()
    {
        _active = false;
        foreach (var view in _views.Keys.ToArray())
            Detach(view);
    }

    private void Unloaded(object sender, RoutedEventArgs args) => Detach((UserControl)sender);

    private void Detach(UserControl view)
    {
        view.Unloaded -= Unloaded;
        if (_views.Remove(view, out var editor))
            editor.Restore();
    }

    private static bool HasAnimationPackParent(UserControl view)
    {
        for (DependencyObject? current = LogicalTreeHelper.GetParent(view); current != null; current = LogicalTreeHelper.GetParent(current))
            if (current.GetType().FullName == AnimationPack)
                return true;
        return false;
    }

    private static IEnumerable<FrameworkElement> Nodes(DependencyObject root) => AnimationEditorForms.Nodes(root);

    private sealed partial class EditorLayout(UserControl view, ThemeStyles theme)
    {
        private readonly LayoutEdits _edits = new();
        private readonly Dictionary<FrameworkElement, LayoutEdits> _realized = [];
        private bool _refreshing;
        public Batch2EditorStyles.Workspace? Workspace { get; private set; }

        public void Attach()
        {
            var native = (Panel)view.Content;
            var type = view.GetType().FullName;
            var wrapper = new Grid { Name = FrameName };
            _edits.WrapContent(view, wrapper);
            if (type is not (Metadata or AudioExplorer))
                Card(wrapper, native, "AppearanceDocumentWorkspace", outer: true);

            switch (type)
            {
                case TextEditor: TextToolBar((DockPanel)native); break;
                case AnimationPack: AnimationPackLayout((Grid)native); break;
                case Metadata: MetadataLayout(wrapper, (Grid)native); break;
                case AudioEditor: AudioEditorLayout((Grid)native); break;
                case AudioExplorer: AudioExplorerLayout((Grid)native); break;
                case Campaign: CampaignLayout((Grid)native); break;
                case MusicProject: MusicProjectLayout((Grid)native); break;
                case MusicDat: MusicDatLayout((Grid)native); break;
                case Exporter: ExportLayout((Grid)native); break;
            }

            view.LayoutUpdated += Refresh;
            _edits.OnRestore(() => view.LayoutUpdated -= Refresh);
        }

        public void Restore()
        {
            view.LayoutUpdated -= Refresh;
            foreach (var edits in _realized.Values.Reverse())
                edits.Restore();
            _realized.Clear();
            _edits.Restore();
        }

        private static string? Path(DependencyObject source, DependencyProperty property) =>
            BindingOperations.GetBinding(source, property)?.Path?.Path;

        private static string Loc(string key) => (string)new LocExtension(key).ProvideValue(null!);

        private static string Caption(string value) => value.TrimEnd().TrimEnd(':', '：').TrimEnd();

        private Border Card(Panel parent, FrameworkElement child, string name, bool outer = false)
        {
            var card = _edits.Gate(parent, child);
            card.Name = name;
            card.CornerRadius = new CornerRadius(8);
            card.BorderThickness = outer ? new Thickness(0) : new Thickness(1);
            card.SetResourceReference(Border.BackgroundProperty, outer ? "Appearance.Surface.Panel" : "Appearance.Surface.Card");
            card.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
            card.SnapsToDevicePixels = true;
            if (!outer)
            {
                // Replace the clip on resize. Mutating the shared geometry can keep the
                // previous bounds in the rendered card after a splitter is moved.
                card.SizeChanged += (_, _) => card.Clip = new RectangleGeometry(new Rect(card.RenderSize), 8, 8);
            }
            return card;
        }

        private GridSplitter Split(Grid grid, FrameworkElement before, FrameworkElement after, Border first, Border second,
            bool rows = false, bool autoGutter = false)
        {
            var slot = rows ? Grid.GetRow(before) + 1 : Grid.GetColumn(before) + 1;
            var splitter = grid.Children.OfType<GridSplitter>().SingleOrDefault(item =>
                rows ? Grid.GetRow(item) == slot : Grid.GetColumn(item) == slot);
            if (splitter == null)
            {
                splitter = new GridSplitter();
                if (rows && Grid.GetRow(after) == slot)
                {
                    var track = new RowDefinition { Height = new GridLength(7) };
                    grid.RowDefinitions.Insert(slot, track);
                    _edits.OnRestore(() => grid.RowDefinitions.Remove(track));
                    _edits.Set(second, Grid.RowProperty, slot + 1);
                    _edits.Set(after, Grid.RowProperty, slot + 1);
                }
                else if (!rows && Grid.GetColumn(after) == slot)
                {
                    var track = new ColumnDefinition { Width = new GridLength(7) };
                    grid.ColumnDefinitions.Insert(slot, track);
                    _edits.OnRestore(() => grid.ColumnDefinitions.Remove(track));
                    _edits.Set(second, Grid.ColumnProperty, slot + 1);
                    _edits.Set(after, Grid.ColumnProperty, slot + 1);
                }
                if (rows)
                    Grid.SetRow(splitter, slot);
                else
                    Grid.SetColumn(splitter, slot);
                _edits.Add(grid, splitter, grid.Children.Count);
            }
            if (rows)
            {
                foreach (var row in grid.RowDefinitions)
                    PreserveLength(row, RowDefinition.HeightProperty);
                _edits.Set(splitter, Grid.ColumnProperty, Grid.GetColumn(first));
                _edits.Set(splitter, Grid.ColumnSpanProperty, Grid.GetColumnSpan(first));
                _edits.Set(grid.RowDefinitions[slot], RowDefinition.HeightProperty, autoGutter ? GridLength.Auto : new GridLength(7));
                _edits.Set(splitter, FrameworkElement.HeightProperty, 7d);
            }
            else
            {
                foreach (var column in grid.ColumnDefinitions)
                    PreserveLength(column, ColumnDefinition.WidthProperty);
                _edits.Set(splitter, Grid.RowProperty, Grid.GetRow(first));
                _edits.Set(splitter, Grid.RowSpanProperty, Grid.GetRowSpan(first));
                _edits.Set(grid.ColumnDefinitions[slot], ColumnDefinition.WidthProperty, new GridLength(7));
                _edits.Set(splitter, FrameworkElement.WidthProperty, 7d);
            }

            _edits.Set(splitter, FrameworkElement.NameProperty, "AppearanceDocumentGutter");
            _edits.OverrideResourceValue(splitter, Control.TemplateProperty, theme.WorkspaceTemplate("GutterSplitter"));
            _edits.OverrideResourceValue(splitter, Control.BackgroundProperty, Brushes.Transparent);
            _edits.Set(splitter, Panel.ZIndexProperty, 3);
            _edits.Set(splitter, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(splitter, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _edits.Set(splitter, GridSplitter.ResizeBehaviorProperty, GridResizeBehavior.PreviousAndNext);
            _edits.Set(splitter, GridSplitter.ResizeDirectionProperty, rows ? GridResizeDirection.Rows : GridResizeDirection.Columns);
            _edits.Set(splitter, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            _edits.Set(splitter, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            _edits.Set(splitter, FrameworkElement.CursorProperty, rows ? Cursors.SizeNS : Cursors.SizeWE);
            new SplitterEdge(grid, first, left: false, _edits, rows, followCard: true).Splitter = splitter;
            new SplitterEdge(grid, second, left: true, _edits, rows, followCard: true).Splitter = splitter;
            return splitter;
        }

        private void PreserveLength(DependencyObject track, DependencyProperty dimension)
        {
            var original = track.ReadLocalValue(dimension);
            if (original is GridLength || original == DependencyProperty.UnsetValue)
                _edits.OnRestore(() =>
                {
                    if (original == DependencyProperty.UnsetValue)
                        track.ClearValue(dimension);
                    else
                        track.SetValue(dimension, original);
                });
        }

        private Border Rule()
        {
            var line = new Border { Name = "AppearanceDocumentDivider", Height = 1, IsHitTestVisible = false };
            line.SetResourceReference(Border.BackgroundProperty, "Appearance.Divider");
            return line;
        }

        private Border BandFrame(Panel parent, FrameworkElement band)
        {
            var frame = _edits.Gate(parent, band);
            frame.Name = "AppearanceDocumentToolDivider";
            frame.BorderThickness = new Thickness(0, 0, 0, 1);
            frame.SetResourceReference(Border.BorderBrushProperty, "Appearance.Divider");
            return frame;
        }

        private void ToolBand(ToolBar bar)
        {
            _edits.Set(bar, FrameworkElement.NameProperty, "AppearanceDocumentToolBand");
            _edits.Set(bar, FrameworkElement.MinHeightProperty, 32d);
            _edits.Set(bar, Control.PaddingProperty, new Thickness(6, 2, 5, 2));
            _edits.Set(bar, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.OverrideResourceValue(bar, Control.TemplateProperty, theme.KitbashTemplate("ToolBand"));
            _edits.OverrideResourceValue(bar, Control.BackgroundProperty, Brushes.Transparent);
            _edits.OverrideResourceValue(bar, Control.BorderThicknessProperty, new Thickness(0));

            foreach (var item in bar.Items.OfType<Separator>())
                _edits.Collapse(item);

            foreach (var button in bar.Items.OfType<Button>())
            {
                var path = Path(button, ButtonBase.CommandProperty);
                if (path == "SaveCommand" && view.GetType().FullName == AnimationPack)
                {
                    PackApplyButton(button);
                    continue;
                }
                var icon = path switch
                {
                    "NewCommand" => MaterialIconKind.FilePlusOutline,
                    "OpenCommand" => MaterialIconKind.FolderOpenOutline,
                    "SaveCommand" or "SaveClickedCommand" or "SaveProjectCommand" => MaterialIconKind.ContentSaveOutline,
                    "SaveAsClickedCommand" => MaterialIconKind.ContentSaveEditOutline,
                    "UndoCommand" => MaterialIconKind.UndoVariant,
                    "RedoCommand" => MaterialIconKind.RedoVariant,
                    "BuildCommand" => MaterialIconKind.HammerWrench,
                    _ => (MaterialIconKind?)null,
                };
                FlatButton(button, icon.HasValue ? new Thickness(0) : new Thickness(8, 0, 8, 0));
                if (icon is { } kind)
                    SetIcon(button, kind, button.Content as string ?? Loc("MetadataEditor.Buttons.Save"));
                else if (button.Content is TextBlock text)
                {
                    _edits.Set(text, TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
                    _edits.Set(text, FrameworkElement.WidthProperty, double.NaN);
                    if (button.ToolTip == null)
                        _edits.Bind(button, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = text });
                }
            }
        }

        private void FlatButton(Button button, Thickness padding)
        {
            _edits.OverrideResourceValue(button, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
            _edits.OverrideResourceValue(button, Control.BackgroundProperty, Brushes.Transparent);
            _edits.OverrideResourceValue(button, Control.BorderThicknessProperty, new Thickness(0));
            _edits.Set(button, FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _edits.Resource(button, Control.ForegroundProperty, "Appearance.Text");
            _edits.Set(button, FrameworkElement.MinHeightProperty, 0d);
            _edits.Set(button, FrameworkElement.HeightProperty, 28d);
            _edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0, 0, 1, 0));
            _edits.Set(button, Control.PaddingProperty, padding);
            _edits.Set(button, ToolTipService.ShowOnDisabledProperty, true);
        }

        private void SetIcon(Button button, MaterialIconKind kind, string caption)
        {
            var icon = KitbashStyles.Icon(kind, 17);
            icon.SetBinding(Control.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
            _edits.Set(button, ContentControl.ContentProperty, icon);
            _edits.Set(button, FrameworkElement.WidthProperty, 28d);
            if (button.ToolTip == null)
                _edits.Set(button, FrameworkElement.ToolTipProperty, caption);
            _edits.Set(button, AutomationProperties.NameProperty, button.ToolTip as string ?? caption);
        }

        private void MenuBar(Menu menu)
        {
            _edits.CompactMenu(menu, LocExtension.GetText("AudioEditor.Menu.Tools"));
            _edits.OverrideResourceValue(menu, Control.BackgroundProperty, Brushes.Transparent);
            _edits.OverrideResourceValue(menu, Control.BorderThicknessProperty, new Thickness(0));
            _edits.Set(menu, FrameworkElement.MarginProperty, new Thickness(4, 0, 4, 0));
            foreach (var item in menu.Items.OfType<MenuItem>())
                _edits.OverrideResourceValue(item, Control.TemplateProperty, theme.KitbashTemplate("ToolbarMenuHeader"));
        }
    }
}
