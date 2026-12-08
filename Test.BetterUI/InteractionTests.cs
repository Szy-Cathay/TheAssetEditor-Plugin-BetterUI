using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using Editors.Appearance.Compatibility;
using Editors.Appearance.Settings;
using Editors.Appearance.Theme;
using Shared.Core.Settings;
using Shared.Ui.Common.DataTemplates;
using Test.Appearance.Renderer;

namespace Test.Appearance;

public partial class ThemeTests
{
    [TestCase("Button")]
    [TestCase("ToggleButton")]
    [TestCase("TabItem")]
    [TestCase("CheckBox")]
    [TestCase("RadioButton")]
    [TestCase("ComboBox")]
    [TestCase("TreeViewItem")]
    [TestCase("ListViewItem")]
    [TestCase("TextBox")]
    public void Pointer_focus_is_borderless_and_keyboard_Tab_uses_the_WPF_focus_adorner(string kind)
    {
        Apply(new AppearanceSettings());
        var seed = new Button { Content = "Start" };
        var (container, focus) = InputSurface(kind);
        var panel = new StackPanel { Margin = new Thickness(12) };
        panel.Children.Add(seed);
        panel.Children.Add(container);
        var window = OpenInputWindow(panel, 320);
        try
        {
            OffscreenInput.Click(seed);
            window.UpdateLayout();
            Assert.That(seed.IsKeyboardFocused, Is.True, "The starter button did not receive the simulated pointer click.");
            if (container is TreeView tree)
            {
                OffscreenInput.Click((TreeViewItem)tree.Items[0], 29);
                OffscreenInput.KeyPress(focus, Key.Down);
            }
            else
            {
                for (var i = 0; i < 5 && !focus.IsKeyboardFocused; i++)
                    OffscreenInput.KeyPress(focus, Key.Tab);
            }
            window.UpdateLayout();
            Assert.That(focus.IsKeyboardFocused, Is.True, $"Tab did not focus {kind}.");
            Assert.That(OffscreenInput.HasFocusRing(focus), Is.True, $"WPF did not create the keyboard adorner for {kind}.");

            OffscreenInput.Click(focus, container is TreeView ? 29 : null);
            if (focus is ComboBox combo)
                combo.IsDropDownOpen = false;
            window.UpdateLayout();
            Assert.That(focus.IsKeyboardFocusWithin, Is.True, $"The pointer did not reach {kind}.");
            Assert.That(OffscreenInput.HasFocusRing(focus), Is.False, $"Pointer interaction retained the keyboard adorner for {kind}.");
            foreach (var part in new[] { "Chrome", "Face", "border", "Bd", "Indicator" })
                if (focus.Template?.FindName(part, focus) is Border face &&
                    Equals(face.BorderBrush, focus.TryFindResource("Appearance.Focus")))
                    Assert.That(face.BorderThickness, Is.EqualTo(new Thickness(0)), $"Pointer state drew a border for {kind}.");
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void Inspector_masks_before_layout_ignores_stale_selections_and_restores_on_disable()
    {
        var content = new ContentControl { ContentTemplateSelector = new ViewTemplateDataSelector() };
        var body = new ScrollViewer { Content = content };
        var window = OpenInputWindow(body, 320);
        var adapted = new List<object>();
        var restored = new List<object>();
        var failures = new List<Exception>();
        var transition = new InspectorTransition(content, body, view =>
        {
            var model = view.DataContext;
            if (model is TestNode { Fails: true })
                throw new InvalidOperationException("fixture rejection");
            adapted.Add(model);
            return () => restored.Add(model);
        }, type => type == typeof(TransitionView), failures.Add);

        try
        {
            transition.Attach();
            var first = new TestNode();
            content.Content = first;
            var superseded = transition.Generation;
            Assert.That(body.Opacity, Is.Zero);
            Assert.That(body.IsHitTestVisible, Is.False);
            var visible = new TestNode();
            content.Content = visible;
            Assert.That(transition.Generation, Is.GreaterThan(superseded));
            window.UpdateLayout();
            PumpBindings();
            Assert.That(adapted, Is.EqualTo(new[] { visible }));
            Assert.That(body.Opacity, Is.EqualTo(1));

            content.Content = new TestNode(Fails: true);
            window.UpdateLayout();
            PumpBindings();
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(restored, Is.EqualTo(new[] { visible }));
            Assert.That(body.IsHitTestVisible, Is.True);

            content.Content = new TestNode();
            Assert.That(transition.Pending, Is.True);
            transition.Restore();
            window.UpdateLayout();
            PumpBindings();
            Assert.That(adapted, Has.Count.EqualTo(1));
            Assert.That(body.Opacity, Is.EqualTo(1));
            Assert.That(body.IsHitTestVisible, Is.True);
            Assert.That(transition.Pending, Is.False);
        }
        finally
        {
            transition.Restore();
            window.Close();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Styled_text_inputs_draw_exactly_one_validation_outline(bool animationFilter)
    {
        Apply(new AppearanceSettings());
        var input = new TextBox();
        if (animationFilter)
        {
            var host = HostTheme.Capture(_app.Resources, HostTheme.SupportedVersion, ThemeType.DarkTheme);
            var state = new ThemeBrushState(host.NativeBrushes);
            state.Update(host.NativeBrushes, active: true);
            var styles = new ThemeStyles(host, state);
            input.Style = styles.ExtendLocalTextBox((Style)_app.FindResource(typeof(TextBox)), animationFilter: true);
        }
        var binding = input.SetBinding(TextBox.TextProperty, new Binding(nameof(TextBlock.Text))
        {
            Source = new TextBlock { Text = "missing.dds" }, Mode = BindingMode.OneWay,
        });
        var window = OpenInputWindow(input, 260);
        try
        {
            Validation.MarkInvalid(binding, new ValidationError(new ExceptionValidationRule(), binding, "Missing texture", null));
            window.UpdateLayout();
            PumpBindings();
            var outline = (Border)input.Template.FindName("Chrome", input);
            Assert.Multiple(() =>
            {
                Assert.That(outline.BorderThickness, Is.EqualTo(new Thickness(1)));
                Assert.That(outline.BorderBrush, Is.EqualTo(input.FindResource("Appearance.Danger")));
                Assert.That(Validation.GetErrorTemplate(input), Is.Null);
                Assert.That(AdornerLayer.GetAdornerLayer(input)?.GetAdorners(input), Is.Null.Or.Empty);
            });
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void Narrow_inspector_uses_a_single_scrollable_header_row_and_restores_native_grid()
    {
        Apply(new AppearanceSettings { FontScale = 125 });
        var host = HostTheme.Capture(_app.Resources, HostTheme.SupportedVersion, ThemeType.DarkTheme);
        var styles = new ThemeStyles(host, new ThemeBrushState(host.NativeBrushes));
        var workspace = new Grid();
        for (int i = 0; i < 5; i++)
            workspace.RowDefinitions.Add(new RowDefinition { Height = i == 4 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        for (int i = 0; i < 3; i++)
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 2 ? 100 : 10) });
        var splitter = new GridSplitter();
        Grid.SetColumn(splitter, 1);
        Grid.SetRowSpan(splitter, 5);
        var body = new ScrollViewer();
        var inspector = new UserControl { Content = body };
        Grid.SetRow(inspector, 4);
        Grid.SetColumn(inspector, 2);
        workspace.Children.Add(splitter);
        workspace.Children.Add(inspector);
        var frame = new LayoutEdits();
        var node = new LayoutEdits();
        var tabs = new KitbashInspectorTabs(styles, inspector, frame);
        var pages = Enumerable.Range(0, 4).Select(i => new UserControl { Content = new TextBlock { Text = i.ToString() } }).ToArray();
        tabs.Show(pages, body, node);
        var window = OpenInputWindow(workspace, 180);
        try
        {
            var content = (Grid)inspector.Template.FindName("AppearanceKitbashInspectorLayout", inspector);
            var strip = (TabControl)inspector.Tag;
            var scroll = (ScrollViewer)strip.Template.FindName("AppearanceInspectorTabScroll", strip);
            Assert.That(workspace.RowDefinitions.Count, Is.EqualTo(5));
            Assert.That(workspace.RowDefinitions[4].Height.IsStar, Is.True);
            Assert.That(content.RowDefinitions[0].Height.IsAuto, Is.True);
            Assert.That(Grid.GetRow((UIElement)inspector.Template.FindName("AppearanceKitbashInspectorBodyHost", inspector)), Is.EqualTo(1));
            Assert.That(Grid.GetRow(inspector), Is.EqualTo(4));
            Assert.That(Grid.GetRowSpan(splitter), Is.EqualTo(5));
            Assert.That(body.TranslatePoint(new Point(), content).Y, Is.EqualTo(strip.ActualHeight).Within(0.5));
            Assert.That(scroll.ExtentWidth, Is.GreaterThan(scroll.ViewportWidth));
            var tabItems = strip.Items.OfType<TabItem>().ToArray();
            var y = tabItems[0].TranslatePoint(new Point(), strip).Y;
            Assert.That(tabItems.All(tab => Math.Abs(tab.TranslatePoint(new Point(), strip).Y - y) < 0.1), Is.True);
            strip.SelectedIndex = 3;
            window.UpdateLayout();
            PumpBindings();
            Assert.That(scroll.HorizontalOffset, Is.GreaterThan(0));
            Assert.That(pages.Select(page => page.Visibility),
                Is.EqualTo(new[] { Visibility.Collapsed, Visibility.Collapsed, Visibility.Collapsed, Visibility.Visible }));
        }
        finally
        {
            node.Restore();
            frame.Restore();
            window.Close();
        }
        Assert.That(workspace.Children.Cast<UIElement>(), Is.EqualTo(new UIElement[] { splitter, inspector }));
        Assert.That(inspector.Content, Is.SameAs(body));
        Assert.That(Grid.GetRow(inspector), Is.EqualTo(4));
        Assert.That(Grid.GetRowSpan(splitter), Is.EqualTo(5));
        Assert.That(pages.All(page => page.Visibility == Visibility.Visible), Is.True);
    }

    private static (Control Container, Control Focus) InputSurface(string kind) => kind switch
    {
        "Button" => Both(new Button { Content = "Button" }),
        "ToggleButton" => Both(new ToggleButton { Content = "Toggle" }),
        "CheckBox" => Both(new CheckBox { Content = "Check" }),
        "RadioButton" => Both(new RadioButton { Content = "Radio" }),
        "TextBox" => Both(new TextBox { Text = "Material path" }),
        "ComboBox" => Both(new ComboBox()),
        "TabItem" => In(new TabControl(), new TabItem { Header = "Mesh", Content = new TextBlock { Text = "Details" } }),
        "TreeViewItem" => TreeSurface(),
        "ListViewItem" => In(new ListView(), new ListViewItem { Content = "Mesh" }),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static (Control, Control) TreeSurface()
    {
        var tree = new TreeView();
        var target = new TreeViewItem { Header = "Mesh" };
        tree.Items.Add(new TreeViewItem { Header = "Start node" });
        tree.Items.Add(target);
        return (tree, target);
    }

    private static (Control, Control) Both(Control control) => (control, control);

    private static (Control, Control) In(ItemsControl container, Control item)
    {
        container.Items.Add(item);
        return (container, item);
    }

    private static Window OpenInputWindow(FrameworkElement content, double width)
    {
        var window = new Window
        {
            Content = content, Width = width, Height = 380, Top = -24000, Left = -24000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        window.UpdateLayout();
        PumpBindings();
        return window;
    }

    private sealed record TestNode(bool Fails = false) : IViewProvider<TransitionView>;

    public sealed class TransitionView : UserControl
    {
        public TransitionView() => Content = new TextBox { Text = "Native test inspector" };
    }
}
