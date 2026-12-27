using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using Editors.Appearance.Compatibility;
using Shared.Ui.BaseDialogs;
using ICSharpCode.AvalonEdit;
using Shared.Ui.BaseDialogs.PackFileTree;
using Shared.Ui.Common.Behaviors;

namespace Editors.Appearance.Theme;

internal sealed class ThemeStyles(HostTheme host, ThemeBrushState state)
{
    private Batch2EditorStyles? _visualEditors;
    public Batch2EditorStyles VisualEditors => _visualEditors ??= new(this);
    private Batch3AEditorStyles? _documentEditors;
    public Batch3AEditorStyles DocumentEditors => _documentEditors ??= new(this);
    private readonly Lazy<ResourceDictionary> _documentTemplates = new(() => new ResourceDictionary
    {
            Source = new Uri("/BetterUI;component/Theme/DocumentEditorTemplates.xaml", UriKind.Relative),
    });
    public ControlTemplate DocumentTemplate(string key) => (ControlTemplate)_documentTemplates.Value[key];
    public DataTemplate DocumentDataTemplate(string key) => (DataTemplate)_documentTemplates.Value[key];
    public ItemsPanelTemplate AudioLanguagePanel => (ItemsPanelTemplate)_documentTemplates.Value["AudioLanguages"];
    private readonly Lazy<ResourceDictionary> _dialogTemplates = new(() => new ResourceDictionary
    {
            Source = new Uri("/BetterUI;component/Theme/DialogTemplates.xaml", UriKind.Relative),
    });
    public DataTemplate DialogDataTemplate(string key) => (DataTemplate)_dialogTemplates.Value[key];
    public ControlTemplate DialogTemplate(string key) => (ControlTemplate)_dialogTemplates.Value[key];
    private readonly ResourceDictionary _visualTemplates = new()
    {
        Source = new Uri("/BetterUI;component/Theme/VisualEditorTemplates.xaml", UriKind.Relative),
    };
    public ControlTemplate VisualTemplate(string key) => (ControlTemplate)_visualTemplates[key];
    public DataTemplate VisualDataTemplate(string key) => (DataTemplate)_visualTemplates[key];
    private PackLabelStyles? _packLabels;
    public PackLabelStyles PackLabels => _packLabels ??= new PackLabelStyles(this);
    public CodeEditorStyles CodeEditors { get; } = new();
    private ViewportGridStyles? _viewportGrids;
    public ViewportGridStyles ViewportGrids => _viewportGrids ??= new(this);
    private SplitterStyles? _splitters;
    public SplitterStyles Splitters => _splitters ??= new(this);
    private WindowChromeStyles? _windows;
    public WindowChromeStyles Windows => _windows ??= new(this);
    private readonly ResourceDictionary _templates = new()
    {
        Source = new Uri("/BetterUI;component/Theme/ControlTemplates.xaml", UriKind.Relative),
    };
    private readonly ResourceDictionary _workspaceTemplates = new()
    {
        Source = new Uri("/BetterUI;component/Theme/WorkspaceTemplates.xaml", UriKind.Relative),
    };

    public ControlTemplate WorkspaceTemplate(string name) => (ControlTemplate)_workspaceTemplates[name];
    public ItemsPanelTemplate MainStatusColumns => (ItemsPanelTemplate)_workspaceTemplates["MainStatusColumns"];
    private readonly ResourceDictionary _packTemplates = new()
    {
        Source = new Uri("/BetterUI;component/Theme/PackTreeTemplates.xaml", UriKind.Relative),
    };
    public ControlTemplate PackTemplate(string name) => (ControlTemplate)_packTemplates[name];

    public Style ExtendPackTree(Style original) => Extend(original, active =>
    {
        ControlMetrics(active);
        active.Setters.Add(new Setter(Control.TemplateProperty, PackTemplate("PackItem")));
        active.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
        active.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        active.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0)));
    });
    public KeyboardFocusAppearance KeyboardFocus { get; } = new();
    private Style? _focusVisual;
    public Style KeyboardFocusVisual => _focusVisual ??= CreateFocusVisual();

    private Style CreateFocusVisual()
    {
        var style = new Style(typeof(Control), (Style)_templates["AppearanceKeyboardFocusVisual"]);
        var pointer = new DataTrigger
        {
            Binding = new Binding(nameof(KeyboardFocusAppearance.ShowRing)) { Source = KeyboardFocus },
            Value = false,
        };
        pointer.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        style.Triggers.Add(pointer);
        style.Seal();
        return style;
    }
    private readonly ResourceDictionary _kitbashTemplates = new()
    {
        Source = new Uri("/BetterUI;component/Theme/KitbashTemplates.xaml", UriKind.Relative),
    };

    private readonly ResourceDictionary _animationTemplates = new()
    {
        Source = new Uri("/BetterUI;component/Theme/AnimationEditorTemplates.xaml", UriKind.Relative),
    };

    public ControlTemplate AnimationTemplate(string name) => (ControlTemplate)_animationTemplates[name];
    public DataTemplate AnimationDataTemplate(string name) => (DataTemplate)_animationTemplates[name];
    public ItemsPanelTemplate AnimationItemsPanel(string name) => (ItemsPanelTemplate)_animationTemplates[name];

    public ControlTemplate KitbashTemplate(string name) => (ControlTemplate)_kitbashTemplates[name];
    public Style KitbashPanelHandleStyle => (Style)_kitbashTemplates["PanelHandle"];
    public Style KitbashTabStyle => (Style)_kitbashTemplates["InspectorTab"];
    public DataTemplate KitbashFieldLabel => (DataTemplate)_kitbashTemplates["FieldLabel"];
    private readonly Lazy<ResourceDictionary> _menuTemplates = new(() => new ResourceDictionary
    {
            Source = new Uri("/BetterUI;component/Theme/MenuTemplates.xaml", UriKind.Relative),
    });
    internal ControlTemplate CompactMenuItemTemplate => (ControlTemplate)_menuTemplates.Value["CompactMenuItem"];
    internal DataTemplate NodeMenuHeader => (DataTemplate)_menuTemplates.Value["NodeMenuHeader"];

    public void Install(ResourceDictionary resources)
    {
        // The host resolves these role templates by DynamicResource. The overlay lifetime
        // keeps both existing menus and future popup containers on the same theme.
        resources.Add("TopLevelMenuItemControlTemplate", KitbashTemplate("ToolbarMenuHeader"));
        resources.Add("SubLevelMenuItem_SubmenuHeader_ControlTemplate", CompactMenuItemTemplate);
        resources.Add("SubLevelMenuItem_SubmenuItem_ControlTemplate", CompactMenuItemTemplate);
        resources.Add("AppearanceKeyboardFocusVisual", KeyboardFocusVisual);
        resources.Add(SystemParameters.FocusVisualStyleKey, KeyboardFocusVisual);
        Add(resources, typeof(TextBlock), Font);
        resources.Add(typeof(GridSplitter), Splitters.CreateStyle());
        resources.Add(typeof(TextEditor), CodeEditors.CreateStyle());
        Add(resources, typeof(Label), Font);
        Add(resources, typeof(Button), style => Button(style, "ButtonChrome"));
        Add(resources, typeof(ToggleButton), style => Button(style, "ToggleChrome"));
        Add(resources, "NoBackgroundOnDisabledButton", style => ControlMetrics(style, "ButtonPadding"));
        Add(resources, typeof(CheckBox), style => Choice(style, "CheckChrome"));
        Add(resources, typeof(RadioButton), style => Choice(style, "RadioChrome"));
        Add(resources, typeof(TextBox), style => Input(style, "TextChrome"));
        Add(resources, "HintedTextBox", style => Input(style));
        Add(resources, "WatermarkTextBox", style => Input(style));
        Add(resources, typeof(PasswordBox), style => Input(style));
        Add(resources, typeof(RichTextBox), style => ControlMetrics(style, "InputPadding"));
        Add(resources, typeof(ComboBox), style => Input(style), withComboPopup: true);
        Add(resources, "WatermarkComboBox", style => Input(style));
        Add(resources, typeof(ComboBoxItem), style =>
        {
            Font(style);
            SetTemplate(style, "ComboItemChrome");
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 5, 8, 5)));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 26d));
        });
        Add(resources, typeof(Slider), Font);
        Add(resources, "AbletonLiveSlider", Font);

        foreach (object key in new object[] { typeof(GroupBox), "DefaultGroupbox" })
            Add(resources, key, style =>
            {
                ControlMetrics(style, "InputPadding");
                SetTemplate(style, "GroupChrome");
            });
        foreach (var key in new[] { "ThinGroupBox", "NoBorderGroupBox", "SquaredGroupBox" })
            Add(resources, key, style => ControlMetrics(style, "InputPadding"));
        foreach (object key in new object[] { typeof(Expander), "ExpanderWithBorderBackground" })
            Add(resources, key, style => ControlMetrics(style, "RowPadding"));

        Add(resources, typeof(Menu), style => ControlMetrics(style));
        Add(resources, typeof(MenuItem), style => ControlMetrics(style, "MenuPadding", "RowHeight"));
        var context = new Style(typeof(ContextMenu), Extend((Style)host.Controls[typeof(ContextMenu)], style =>
        {
            ControlMetrics(style);
            SetTemplate(style, "ContextMenuChrome");
        }));
        // Scope the separator key to context menus. The main Tools category headers
        // explicitly share this key with ordinary menu dividers.
        context.Resources.Add(MenuItem.SeparatorStyleKey, HiddenSeparator(MenuItem.SeparatorStyleKey));
        resources.Add(typeof(ContextMenu), context);
        Add(resources, typeof(TreeView), style => ControlMetrics(style));
        resources.Add(typeof(PackFileBrowserView), PackLabels.CreateStyle());
        Add(resources, typeof(TreeViewItem), style => ContainerMetrics(style, typeof(TreeViewItem)));
        Add(resources, "TreeViewItemStretchedContent", style => ContainerMetrics(style, typeof(TreeViewItem)));
        // The expander's own native template carries tree keyboard and mouse semantics.
        Add(resources, "ExpandCollapseToggleStyle", style =>
        {
            style.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true));
            style.Setters.Add(Resource(Control.ForegroundProperty, "Muted"));
        });
        Add(resources, typeof(ListBox), style => ControlMetrics(style));
        Add(resources, typeof(ListView), style => ControlMetrics(style));
        Add(resources, typeof(ListBoxItem), style => ControlMetrics(style, "RowPadding", "RowHeight"));
        Add(resources, typeof(ListViewItem), style => ControlMetrics(style, "RowPadding", "RowHeight"));
        Add(resources, typeof(GridViewColumnHeader), style => ControlMetrics(style, "RowPadding", "RowHeight"));

        Add(resources, typeof(DataGrid), style =>
        {
            ControlMetrics(style);
            style.Setters.Add(Resource(DataGrid.MinRowHeightProperty, "RowHeight"));
        });
        Add(resources, typeof(DataGridRow), style => ControlMetrics(style));
        Add(resources, typeof(DataGridCell), style => ControlMetrics(style, "RowPadding"));
        Add(resources, typeof(DataGridColumnHeader), style => ControlMetrics(style, "RowPadding", "RowHeight"));
        Add(resources, typeof(DataGridRowHeader), style => ControlMetrics(style, "RowPadding"));
        Add(resources, "DataGridTextColumnElementStyle", style => Font(style));
        Add(resources, "DataGridTextColumnEditingElementStyle", style => Input(style));
        Add(resources, "DataGridComboBoxColumnEditingElementStyle", style => Input(style));

        Add(resources, typeof(TabItem), style => ContainerMetrics(style, typeof(TabItem)));
        Add(resources, "NoOffsetTabItem", style => ContainerMetrics(style, typeof(TabItem)));
        Add(resources, typeof(StatusBar), style => ControlMetrics(style, "RowPadding", "RowHeight"));
        Add(resources, typeof(ToolTip), style =>
        {
            ControlMetrics(style, "RowPadding");
            SetTemplate(style, "ToolTipChrome");
        });
        Add(resources, typeof(Separator), style =>
            style.Setters.Add(Resource(Control.BackgroundProperty, "Border")));
        Add(resources, "VerticalSeparator", style =>
            style.Setters.Add(Resource(Control.BackgroundProperty, "Border")));
        Add(resources, typeof(ProgressBar), style =>
        {
            style.Setters.Add(Resource(Control.ForegroundProperty, "Focus"));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 6d));
        });

        Add(resources, typeof(ScrollBar), ScrollBarStyle);
        Add(resources, "CompactScrollBarStyle", ScrollBarStyle);
        Add(resources, typeof(ScrollViewer), style => style.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true)));
        Add(resources, "CompactBarsScrollViewerStyle", style => style.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true)));

        Add(resources, typeof(ToolBar), style => ControlMetrics(style, "ToolPadding"));
        Add(resources, ToolBar.ButtonStyleKey, style => Button(style, "ButtonChrome", "ToolPadding"));
        Add(resources, ToolBar.ToggleButtonStyleKey, style => Button(style, "ToggleChrome", "ToolPadding"));
        Add(resources, ToolBar.CheckBoxStyleKey, style => Choice(style, "CheckChrome"));
        Add(resources, ToolBar.RadioButtonStyleKey, style => Choice(style, "RadioChrome"));
        Add(resources, ToolBar.ComboBoxStyleKey, style => Input(style), withComboPopup: true);
        Add(resources, ToolBar.TextBoxStyleKey, style => Input(style, "TextChrome"));
        resources.Add(ToolBar.SeparatorStyleKey, HiddenSeparator(ToolBar.SeparatorStyleKey));

        // Preserve the identity of these behavior-bearing resources for views that reference them explicitly.
        var nativeWindowStyle = (Style)host.Controls["CustomWindowStyle"];
        var windowStyle = new Style(typeof(Window), nativeWindowStyle);
        var textInput = WhenActive();
        textInput.Conditions.Add(new Condition(new Binding(".")
        {
            RelativeSource = RelativeSource.Self,
            Converter = new IsTextInputWindow(),
        }, true));
        textInput.Setters.Add(new Setter(Window.SizeToContentProperty, SizeToContent.Height));
        windowStyle.Triggers.Add(textInput);
        windowStyle.Seal();
        resources.Add("CustomWindowStyle", windowStyle);
        AddWindowClient(resources, typeof(ControllerHostWindow));
        Alias<ControlTemplate>(resources, host.Controls, "ComboBoxTemplate");
        Alias<Geometry>(resources, host.Controls, "TreeArrow");
        foreach (var key in new[]
        {
            "BoolToCollapsedConverter", "BoolToHiddenConverter", "InvBoolToHiddenConverter",
            "NullToVisibilityConverter", "InvBoolConverter", "BoolToChangedPrefixStr",
            "ColourConverter_black_red", "BoolToColour_white_red", "BoolToColour_black_gray",
        })
            Alias<IValueConverter>(resources, host.Converters, key);
        Alias<DataTemplateSelector>(resources, host.Converters, "ViewTemplateDataSelector");
    }

    public Style ExtendContainer(Style original, Type type) =>
        Extend(original, style => ContainerMetrics(style, type));

    public Style ExtendWorkspaceTab(Style original)
    {
        var result = new Style(typeof(TabItem), Extend(original, active =>
        {
            ControlMetrics(active, "TabPadding");
            active.Setters.Add(new Setter(Control.TemplateProperty, WorkspaceTemplate("WorkspaceTab")));
            active.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0)));
            active.Setters.Add(Resource(Control.ForegroundProperty, "Muted"));
        }));
        var current = WhenActive();
        current.Conditions.Add(new Condition(new Binding(nameof(TabItem.IsSelected)) { RelativeSource = RelativeSource.Self }, true));
        current.Setters.Add(Resource(Control.ForegroundProperty, "Text"));
        result.Triggers.Add(current);
        result.Seal();
        return result;
    }

    public Style ExtendMenuItem(Style original) =>
        Extend(original, style => ControlMetrics(style, "MenuPadding", "RowHeight"));

    public Style ExtendSceneRadio(Style original) =>
        Extend(original, style => Choice(style, "RadioChrome"));

    public Style ExtendSceneName(Style original)
    {
        var result = new Style(typeof(TextBlock), original);
        var name = WhenActive();
        name.Setters.Add(Resource(TextBlock.ForegroundProperty, "Text"));
        result.Triggers.Add(name);
        var reference = WhenActive();
        reference.Conditions.Add(new Condition(new Binding("IsReference"), true));
        reference.Setters.Add(Resource(TextBlock.ForegroundProperty, "Muted"));
        result.Triggers.Add(reference);
        result.Seal();
        return result;
    }

    public Style ExtendLocalTextBox(Style original, bool animationFilter) => Extend(original, active =>
    {
        ControlMetrics(active, animationFilter ? "InputPadding" : "NumericPadding");
        SetTemplate(active, animationFilter ? "AnimationFilterChrome" : "TextChrome");
        active.Setters.Add(new Setter(Validation.ErrorTemplateProperty, null));
        if (animationFilter)
            active.Setters.Add(new Setter(FrameworkElement.TagProperty, new Binding
            {
                RelativeSource = RelativeSource.Self,
                Path = new PropertyPath("(0)", TextBoxExtensions.WatermarkProperty),
            }));
        else
            active.Setters.Add(Resource(Control.BackgroundProperty, "Surface.Control"));
        active.Setters.Add(Resource(Control.ForegroundProperty, "Text"));
        active.Setters.Add(Resource(Control.BorderBrushProperty, "Border"));
        active.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
    }, withInputHeight: animationFilter);

    public Style ExtendLocalItem(Style original, bool animationFile = false)
    {
        // The host ListViewItem template presents GridView columns. Animation Pack supplies an ItemTemplate.
        var templateType = animationFile ? typeof(ListBoxItem) : original.TargetType;
        var template = ((Style)host.Controls[templateType]).Setters.OfType<Setter>()
            .Last(setter => setter.Property == Control.TemplateProperty).Value;
        var themed = Extend(original, active =>
        {
            active.Setters.Add(new Setter(Control.TemplateProperty, template));
            active.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            active.Setters.Add(Resource(Control.ForegroundProperty, "Text"));
        });
        if (!animationFile)
            return themed;
        var result = new Style(original.TargetType, themed);
        var unknown = WhenActive();
        unknown.Conditions.Add(new Condition(new Binding("IsUnknownFile"), true));
        unknown.Setters.Add(Resource(Control.ForegroundProperty, "Warning"));
        result.Triggers.Add(unknown);
        result.Seal();
        return result;
    }

    public Style ExtendSectionGroup(Style original) => Extend(original, active =>
    {
        ControlMetrics(active, "InputPadding");
        SetTemplate(active, "GroupChrome");
        active.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
    });

    public ControlTemplate Template(string key) => (ControlTemplate)_templates[key];
    public DataTemplate FileNameHeader => (DataTemplate)_templates["FileNameHeader"];

    public Style ExtendDirtyLabel(Style original, string flag)
    {
        var result = new Style(typeof(TextBlock), original);
        var dirty = WhenActive();
        dirty.Conditions.Add(new Condition(new Binding(flag), true));
        dirty.Setters.Add(Resource(TextBlock.ForegroundProperty, "Warning"));
        result.Triggers.Add(dirty);
        result.Seal();
        return result;
    }

    public Style ExtendWorkspaceTitle(Style original)
    {
        var result = new Style(typeof(TextBlock), original);
        var active = WhenActive();
        active.Setters.Add(new Setter(TextBlock.ForegroundProperty, new Binding(nameof(Control.Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(TabItem), 1),
        }));
        result.Triggers.Add(active);
        result.Seal();
        return result;
    }

    private void ContainerMetrics(DataTrigger trigger, Type type)
    {
        if (type == typeof(TabItem))
        {
            ControlMetrics(trigger, "TabPadding");
            SetTemplate(trigger, "TabChrome");
        }
        else
            ControlMetrics(trigger, "RowPadding", "RowHeight");
    }

    private Style HiddenSeparator(ResourceKey key) =>
        Extend(Application.Current.TryFindResource(key) as Style ?? (Style)host.Controls[typeof(Separator)],
            change => change.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed)));

    private void Add(ResourceDictionary resources, object key, Action<DataTrigger> configure, bool withComboPopup = false)
    {
        if (!host.Controls.Contains(key) || host.Controls[key] is not Style original)
            throw new InvalidDataException($"The host style {key} is missing or changed type.");
        resources.Add(key, Extend(original, configure, withComboPopup));
    }

    private Style Extend(Style original, Action<DataTrigger> configure, bool withComboPopup = false, bool withInputHeight = true)
    {
        var result = new Style(original.TargetType, original);
        var active = new DataTrigger { Binding = new Binding(nameof(ThemeBrushState.IsActive)) { Source = state }, Value = true };
        configure(active);
        if (typeof(Control).IsAssignableFrom(original.TargetType))
            active.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, KeyboardFocusVisual));
        result.Triggers.Add(active);
        if (withComboPopup)
            SetTemplate(active, "EditableComboChrome");
        if (withInputHeight && (typeof(TextBox).IsAssignableFrom(original.TargetType) ||
            typeof(ComboBox).IsAssignableFrom(original.TargetType) || original.TargetType == typeof(PasswordBox)))
        {
            var autoHeight = WhenActive();
            autoHeight.Conditions.Add(new Condition(new Binding(nameof(FrameworkElement.Height)) { RelativeSource = RelativeSource.Self }, double.NaN));
            autoHeight.Setters.Add(Resource(FrameworkElement.MinHeightProperty, "ControlHeight"));
            result.Triggers.Add(autoHeight);
        }
        result.Seal();
        return result;
    }

    private static void AddWindowClient(ResourceDictionary resources, Type type)
    {
        var style = new Style(type);
        style.Setters.Add(Resource(Control.BackgroundProperty, "Surface.Panel"));
        style.Setters.Add(Resource(Control.ForegroundProperty, "Text"));
        resources.Add(type, style);
    }

    private MultiDataTrigger WhenActive()
    {
        var trigger = new MultiDataTrigger();
        trigger.Conditions.Add(new Condition(new Binding(nameof(ThemeBrushState.IsActive)) { Source = state }, true));
        return trigger;
    }

    private static void Alias<T>(ResourceDictionary destination, ResourceDictionary original, string key)
    {
        if (!original.Contains(key) || original[key] is not T value)
            throw new InvalidDataException($"Host resource {key} is missing or changed type.");
        destination.Add(key, value);
    }

    private void Button(DataTrigger style, string template, string padding = "ButtonPadding")
    {
        ControlMetrics(style, padding);
        SetTemplate(style, template);
    }

    private void Choice(DataTrigger style, string template)
    {
        Font(style);
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        SetTemplate(style, template);
    }

    private void Input(DataTrigger style, string? template = null)
    {
        ControlMetrics(style, "InputPadding");
        if (template == "TextChrome")
            style.Setters.Add(new Setter(Validation.ErrorTemplateProperty, null));
        if (template != null)
            SetTemplate(style, template);
    }

    private void ScrollBarStyle(DataTrigger style)
    {
        SetTemplate(style, "ScrollChrome");
        style.Setters.Add(new Setter(UIElement.SnapsToDevicePixelsProperty, true));
    }

    private void SetTemplate(DataTrigger style, string key) =>
        style.Setters.Add(new Setter(Control.TemplateProperty, (ControlTemplate)_templates[key]));

    private static void Font(DataTrigger style)
    {
        style.Setters.Add(Resource(TextElement.FontFamilyProperty, "Font"));
        style.Setters.Add(Resource(TextElement.FontSizeProperty, "TextSize"));
    }

    private static void ControlMetrics(DataTrigger style, string? padding = null, string? minimum = null)
    {
        Font(style);
        if (padding != null)
            style.Setters.Add(Resource(Control.PaddingProperty, padding));
        if (minimum != null)
            style.Setters.Add(Resource(FrameworkElement.MinHeightProperty, minimum));
    }

    private static Setter Resource(DependencyProperty property, string name) =>
        new(property, new DynamicResourceExtension("Appearance." + name));

    private sealed class IsTextInputWindow : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is TextInputWindow;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
