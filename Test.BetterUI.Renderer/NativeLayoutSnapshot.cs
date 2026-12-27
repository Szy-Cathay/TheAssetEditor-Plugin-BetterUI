using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace Test.Appearance.Renderer;

internal sealed class NativeLayoutSnapshot
{
    private readonly Panel _cache;
    private readonly Style _tabStyle;
    private readonly object _cacheClip;
    private readonly (Panel Panel, UIElement[] Children)[] _panels;
    private readonly (ContentControl Control, FrameworkElement Content)[] _contents;
    private readonly (FrameworkElement Element, DependencyProperty Property, BindingBase Binding)[] _bindings;
    private readonly (ButtonBase Button, System.Windows.Input.ICommand Command)[] _commands;
    private readonly Dictionary<FrameworkElement, DependencyObject?> _parents;
    private readonly (FrameworkElement Element, DependencyProperty Property, BindingExpressionBase Expression)[] _expressions;
    private readonly (FrameworkElement Element, DependencyProperty Property, object Expression)[] _backgroundResources;
    private readonly (Grid Grid, RowDefinition[] Rows, ColumnDefinition[] Columns, (UIElement Child, int Row, int Span, int Column, int ColumnSpan)[] Placement)[] _grids;
    private readonly (ScrollViewer Body, double Opacity, bool HitTest)[] _inspectors;
    private readonly (GameWorld.Core.Components.BaseComponent Component, bool Visible)[] _overlays;

    public NativeLayoutSnapshot(Window main)
    {
        _cache = Cache(main);
        _overlays = CaptureSurface.Elements(_cache).OfType<GameWorld.Core.WpfWindow.WpfGame>()
            .SelectMany(game => game.Components.OfType<GameWorld.Core.Components.BaseComponent>())
            .Where(component => component.GetType().Name is "ViewportGizmo" or "FpsComponent" or "SceneInformationComponent")
            .Select(component => (component, component.Visible)).ToArray();
        _cacheClip = _cache.ReadLocalValue(UIElement.ClipProperty);
        _tabStyle = ((TabControl)main.FindName("EditorsTabControl")).ItemContainerStyle;
        var native = CaptureSurface.Elements(_cache).OfType<UserControl>()
            .SelectMany(Logical).Distinct().ToArray();
        _panels = native.OfType<Panel>().Select(panel => (panel, panel.Children.Cast<UIElement>().ToArray())).ToArray();
        _contents = native.OfType<ContentControl>().Where(control => control.Content is FrameworkElement)
            .Select(control => (control, (FrameworkElement)control.Content)).ToArray();
        _bindings = native.SelectMany(ReadBindings).ToArray();
        _parents = native.ToDictionary(element => element, LogicalTreeHelper.GetParent);
        _backgroundResources = native.Where(element => element is Panel or Label)
            .Select(element => (Element: element, Property: element is Panel ? Panel.BackgroundProperty : Control.BackgroundProperty))
            .Where(entry => DependencyPropertyHelper.GetValueSource(entry.Element, entry.Property) is { IsExpression: true } &&
                !BindingOperations.IsDataBound(entry.Element, entry.Property))
            .Select(entry => (entry.Element, entry.Property, entry.Element.ReadLocalValue(entry.Property)))
            .Where(entry => entry.Item3 != DependencyProperty.UnsetValue).ToArray();
        _expressions = _bindings.Select(entry => (entry.Element, entry.Property,
            BindingOperations.GetBindingExpressionBase(entry.Element, entry.Property)!)).ToArray();
        _grids = native.OfType<Grid>().Select(grid => (grid, grid.RowDefinitions.ToArray(), grid.ColumnDefinitions.ToArray(),
            grid.Children.Cast<UIElement>().Select(child => (child, Grid.GetRow(child), Grid.GetRowSpan(child), Grid.GetColumn(child), Grid.GetColumnSpan(child))).ToArray())).ToArray();
        _inspectors = native.OfType<UserControl>().Where(view => view.GetType().Name == "SceneItemEditorView")
            .Select(view => (ScrollViewer)view.Content).Select(body => (body, body.Opacity, body.IsHitTestVisible)).ToArray();
        _commands = native.OfType<ButtonBase>().Where(button => button.Command != null)
            .Select(button => (button, button.Command)).ToArray();
    }

    public string[] CheckMaterialOwnership(UserControl material)
    {
        var branch = Logical(material).ToHashSet();
        return branch.Where(element => _parents.TryGetValue(element, out var parent) &&
                !ReferenceEquals(parent, LogicalTreeHelper.GetParent(element)))
            .Select(element => $"Native material parent changed for {element.GetType().Name}.")
            .Concat(_expressions.Where(entry => branch.Contains(entry.Element) &&
                    !ReferenceEquals(entry.Expression, BindingOperations.GetBindingExpressionBase(entry.Element, entry.Property)))
                .Select(entry => $"Live binding changed for {entry.Element.GetType().Name}.{entry.Property.Name}."))
            .Distinct().ToArray();
    }

    public string[] Check(Window main)
    {
        var issues = new List<string>();
        if (_overlays.Any(item => item.Component.Visible != item.Visible) ||
            CaptureSurface.Elements(_cache).OfType<GameWorld.Core.WpfWindow.WpfGame>()
                .Any(game => game.Components.Any(component => component.GetType().Name == "KitbashHud")))
            issues.Add("The native Kitbash viewport overlays were not restored.");
        if (!ReferenceEquals(_cacheClip, _cache.ReadLocalValue(UIElement.ClipProperty)))
            issues.Add("The plugin clip survived on the native editor cache.");
        if (!ReferenceEquals(Cache(main), _cache))
            issues.Add("The native cache panel was replaced.");
        if (!ReferenceEquals(((TabControl)main.FindName("EditorsTabControl")).ItemContainerStyle, _tabStyle))
            issues.Add("The native workspace tab style was not restored.");
        if (CaptureSurface.Elements(main).Any(node => node.Name.StartsWith("AppearanceInspector", StringComparison.Ordinal) ||
            node.Name.StartsWith("AppearanceKitbash", StringComparison.Ordinal) || node.Name.StartsWith("AppearanceSplitter", StringComparison.Ordinal) ||
            node.Name.StartsWith("AppearanceEditorHost", StringComparison.Ordinal) ||
            node.Name.StartsWith("AppearanceAnimation", StringComparison.Ordinal) ||
            node.Name is "AppearanceWorkspaceCard" or "AppearanceWorkspaceSurfaceBounds"))
            issues.Add("An appearance inspector visual remains after restoring native layout.");
        issues.AddRange(_panels.Where(entry => !entry.Children.SequenceEqual(entry.Panel.Children.Cast<UIElement>()))
            .Select(entry => $"Native children changed for {entry.Panel.GetType().Name}.{entry.Panel.Name}."));
        issues.AddRange(_contents.Where(entry => !ReferenceEquals(entry.Content, entry.Control.Content))
            .Select(entry => $"Native content changed for {entry.Control.GetType().Name}.{entry.Control.Name}."));
        issues.AddRange(_bindings.Where(entry => !ReferenceEquals(entry.Binding, BindingOperations.GetBindingBase(entry.Element, entry.Property)))
            .Select(entry => $"Native binding changed for {entry.Element.GetType().Name}.{entry.Property.Name}."));
        issues.AddRange(_backgroundResources.Where(entry =>
                !ReferenceEquals(entry.Expression, entry.Element.ReadLocalValue(entry.Property)))
            .Select(entry => $"Native background expression changed for {entry.Element.GetType().Name}."));
        issues.AddRange(_commands.Where(entry => !ReferenceEquals(entry.Command, entry.Button.Command))
            .Select(entry => $"Native command changed for {entry.Button.Content}."));
        issues.AddRange(_grids.Where(entry => !entry.Rows.SequenceEqual(entry.Grid.RowDefinitions) || !entry.Columns.SequenceEqual(entry.Grid.ColumnDefinitions) ||
                entry.Placement.Any(child => child.Row != Grid.GetRow(child.Child) || child.Span != Grid.GetRowSpan(child.Child) ||
                    child.Column != Grid.GetColumn(child.Child) || child.ColumnSpan != Grid.GetColumnSpan(child.Child)))
            .Select(entry => $"Native grid rows or spans changed for {entry.Grid.Name}."));
        if (_inspectors.Any(item => item.Opacity != item.Body.Opacity || item.HitTest != item.Body.IsHitTestVisible))
            issues.Add("The inspector transition mask survived native restoration.");
        return issues.Distinct().ToArray();
    }

    private static Panel Cache(Window main)
    {
        var tabs = (TabControl)main.FindName("EditorsTabControl");
        return (Panel)tabs.Template.FindName("PART_ItemsHolder", tabs);
    }

    internal static IEnumerable<FrameworkElement> Logical(FrameworkElement root)
    {
        yield return root;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<FrameworkElement>())
            foreach (var item in Logical(child))
                yield return item;
    }

    private static IEnumerable<(FrameworkElement Element, DependencyProperty Property, BindingBase Binding)> ReadBindings(FrameworkElement element)
    {
        var values = element.GetLocalValueEnumerator();
        while (values.MoveNext())
        {
            var property = values.Current.Property;
            // WPF replaces this internal binding when the selected header is laid out again.
            if (property.OwnerType == typeof(KeyboardNavigation) && property.Name == "DirectionalNavigationMargin")
                continue;
            if (BindingOperations.GetBindingBase(element, property) is { } binding)
                yield return (element, property, binding);
        }
    }
}
