using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using GameWorld.Core.Components.Gizmo;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles
{
    private sealed partial class EditorLayout
    {
        private static Binding BmdBinding(string path, string mode) => new(path)
        {
            Mode = BindingMode.OneWay, Converter = BmdDisplay.Instance, ConverterParameter = mode,
        };

        private void BmdLayout(Grid root, Grid main, TreeView tree, GroupBox[] sections, ToolBar toolbar,
            Border status, ScrollViewer scroll)
        {
            BmdCaptions(toolbar);
            SceneStart(root, "Bmd", BmdBinding("BmdFile", "Empty"), BmdDisplay.Text("Empty"), BmdDisplay.Caption);
            _layout.Bind(main, UIElement.VisibilityProperty, BmdBinding("BmdFile", "Loaded"));
            status.HorizontalAlignment = HorizontalAlignment.Center;
            status.Padding = new Thickness(KitbashPanelHandles.EndInset, 0, 9, 0);
            var bar = (StatusBar)status.Child;
            var file = (TextBlock)bar.Items.OfType<StatusBarItem>().Single().Content;
            _layout.Set(file, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            _layout.Bind(file, FrameworkElement.ToolTipProperty, new Binding("DisplayName"));
            _layout.Set(file, FrameworkElement.MaxWidthProperty, 360d);
            _layout.Set(bar, Control.BorderThicknessProperty, new Thickness());
            _layout.Set(bar, Control.PaddingProperty, new Thickness());
            _layout.Set(bar, Control.FontWeightProperty, FontWeights.Normal);
            _layout.OverrideResourceValue(bar, Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent);

            SceneAdd(toolbar, BmdDisplay.Caption("Add"));
            var delete = toolbar.Items.OfType<Button>().Single(b => Command(b) == "DeleteSelectedCommand");
            _layout.Bind(delete, FrameworkElement.ToolTipProperty, BmdBinding("SelectedComponent", "Delete"));

            // Keep the native collections and the hierarchical bindings for deployment and BMD children.
            var inspector = (ContentControl)scroll.Content;
            foreach (var key in tree.Resources.Keys.OfType<DataTemplateKey>().ToArray())
            {
                var name = (key.DataType as Type)?.Name;
                var template = name == "BmdCategoryGroupViewModel" ? "BmdGroup" :
                    tree.Resources[key] is HierarchicalDataTemplate ? "BmdBranch" : "BmdLabel";
                ReplaceTemplate(tree.Resources, key, template);
            }
            foreach (var key in inspector.Resources.Keys.OfType<DataTemplateKey>()
                         .Where(k => (k.DataType as Type)?.Name == "BmdElementViewModel").ToArray())
                ReplaceTemplate(inspector.Resources, key, "BmdReadOnly");

            _layout.Set(sections[0], HeaderedContentControl.HeaderProperty, BmdDisplay.Caption("Components"));
            foreach (var group in sections)
                _layout.Set(group, FrameworkElement.TagProperty, "Bmd");
            // Selecting a category in the tree does not change AE's edit/delete target.
            _layout.Bind(sections[1], HeaderedContentControl.HeaderProperty, BmdBinding("SelectedComponent", "Title"));
        }

        private void ReplaceTemplate(ResourceDictionary resources, DataTemplateKey key, string template)
        {
            var original = resources[key];
            resources[key] = theme.VisualDataTemplate(template);
            _layout.OnRestore(() => resources[key] = original);
        }

        private void SceneAdd(ToolBar toolbar, string caption)
        {
            var add = toolbar.Items.OfType<Menu>().Single().Items.OfType<MenuItem>().Single();
            _layout.Set(add, HeaderedItemsControl.HeaderTemplateProperty, theme.VisualDataTemplate("BmdAdd"));
            _layout.Set(add, FrameworkElement.HeightProperty, 28d);
            _layout.Set(add, Control.PaddingProperty, new Thickness(4, 0, 4, 0));
            _layout.Set(add, FrameworkElement.ToolTipProperty, caption);
            _layout.Set(add, AutomationProperties.NameProperty, caption);
        }

        private void SceneStart(Grid root, string editor, Binding visibility, string message, Func<string, string> caption)
        {
            var card = SceneOverlay.PanelCard("Appearance" + editor + "Start");
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Padding = new Thickness(20, 14, 20, 16);
            card.SetBinding(UIElement.VisibilityProperty, visibility);
            Grid.SetRow(card, 1);
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = message, FontWeight = FontWeights.Normal,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 12) });
            var actions = new UniformGrid { Columns = 2 };
            foreach (var key in new[] { "New", "Open" })
            {
                var button = new Button { Content = caption(key), ToolTip = caption(key + "Tooltip"),
                    MinWidth = 100, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(4, 0, 4, 0),
                    FontWeight = FontWeights.Normal };
                button.SetBinding(ButtonBase.CommandProperty, new Binding(key + "Command"));
                if (key == "Open")
                    new AnimationEditorForms(theme, _layout).Primary(button, 30, FontWeights.Normal);
                actions.Children.Add(button);
            }
            body.Children.Add(actions);
            card.Child = body;
            _layout.Add(root, card, root.Children.Count);
        }

        // AE 0.81 supplies only English and Chinese BMD resources. Adapt static captions locally.
        private readonly Dictionary<string, string> _bmdLabels = new(StringComparer.Ordinal);

        private void BmdCaptions(ToolBar toolbar)
        {
            string[] keys = [
                "Refresh", "Save", "Undo", "Redo", "UndoTooltip", "RedoTooltip", "Open", "New",
                "NewTooltip", "OpenTooltip", "Export", "Add", "Prop", "Decal", "VFX", "Sound",
                "PointLight", "SpotLight", "LightProbe", "TerrainHole", "PolyMesh", "CompositeScene",
                "Delete", "DeleteTheSelectedElementDelIn", "Move", "Rotate", "Scale",
                "GizmoOffSelectionOnly", "Components", "ModelPath", "Transform", "Flags", "IsDecal",
                "Animated", "CastsShadow", "VisibleInShroud", "ApplyToTerrain", "NoCulling",
                "IncludeInFog", "RenderAboveSnow", "UseDynamicShadows", "RenderFlags", "AllowInOutfield",
                "ClampToWater", "SeasonSpring", "SeasonSummer", "SeasonAutumn", "SeasonWinter",
                "VisibleInTactical", "OnlyVisibleInTactical", "HeightMode", "VFXPath", "Properties",
                "EmissionRate", "InstanceName", "ParentId", "Autoplay", "VisibleWithoutShroud", "Radius",
                "ColorScale", "AnimationType", "AnimSpeed1", "AnimSpeed2", "ColorMin", "RandomOffset",
                "LightProbeOnly", "ClampToSurface", "Length", "InnerAngleRad", "OuterAngleRad", "Falloff",
                "Volumetric", "SoundEvent", "Type", "InnerRadius", "OuterRadius",
                "PointsRigidMoveViaGizmoOr", "Material", "RotateScaleDisabledBelowFormatV4", "Primary",
                "IsCylinder", "VerticesEachIndependentlyDraggable", "SceneFile", "ScriptId",
                "ParentScriptId", "HoldFirst", "HoldLast",
            ];
            foreach (var key in keys)
            {
                var original = LocExtension.GetText("BmdEditor." + key);
                var value = BmdDisplay.Caption(key);
                if (original != value) _bmdLabels[original] = value;
            }
            foreach (var button in toolbar.Items.OfType<Button>())
            {
                if (Command(button) != "DeleteSelectedCommand" && button.ToolTip is string tip &&
                    _bmdLabels.TryGetValue(tip, out var translated))
                    _layout.Set(button, FrameworkElement.ToolTipProperty, translated);
                if (button.Content is string label && _bmdLabels.TryGetValue(label, out var caption))
                {
                    // Icon() will replace the content and derive the accessible name.
                    _layout.Set(button, AutomationProperties.NameProperty, caption);
                    if (button.ToolTip == null) _layout.Set(button, FrameworkElement.ToolTipProperty, caption);
                }
            }
            foreach (var add in toolbar.Items.OfType<Menu>().SelectMany(m => m.Items.OfType<MenuItem>()))
                foreach (var item in add.Items.OfType<MenuItem>().Prepend(add))
                    if (item.Header is string label && _bmdLabels.TryGetValue(label, out var caption))
                        _layout.Set(item, HeaderedItemsControl.HeaderProperty, caption);
        }

        private void SceneGizmo(ToolBar band)
        {
            // Read the current mode after AE's own command, including when returning to a tab.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var vm = view.DataContext;
            var component = vm?.GetType().GetField("_gizmo", flags)?.GetValue(vm);
            var enabled = component?.GetType().GetField("_enabled", flags);
            var gizmo = component?.GetType().GetProperty("Gizmo", flags);
            if (enabled == null || gizmo == null) return;
            var buttons = band.Items.OfType<Button>().ToDictionary(b => Command(b)!);
            Button? active = null;
            void Update(object? sender, EventArgs e)
            {
                if (!band.IsVisible) return;
                GizmoMode? current = enabled.GetValue(component) is true && gizmo.GetValue(component) is Gizmo target
                    ? target.ActiveMode : null;
                var key = current switch
                {
                    GizmoMode.Translate => "GizmoTranslateCommand",
                    GizmoMode.Rotate => "GizmoRotateCommand",
                    GizmoMode.NonUniformScale => "GizmoScaleCommand",
                    _ => "GizmoOffCommand",
                };
                var next = buttons[key].IsEnabled ? buttons[key] : buttons["GizmoOffCommand"];
                if (active == next) return;
                active?.ClearValue(FrameworkElement.TagProperty);
                active = next;
                active.Tag = "SceneToolSelected";
            }
            // AE stores the mode in a field. Changing it alone need not cause another layout pass.
            void Watch(object sender, DependencyPropertyChangedEventArgs e)
            {
                System.Windows.Media.CompositionTarget.Rendering -= Update;
                if (!band.IsVisible) return;
                Update(null, EventArgs.Empty);
                System.Windows.Media.CompositionTarget.Rendering += Update;
            }
            band.IsVisibleChanged += Watch;
            Watch(band, default);
            _layout.OnRestore(() =>
            {
                band.IsVisibleChanged -= Watch;
                System.Windows.Media.CompositionTarget.Rendering -= Update;
                active?.ClearValue(FrameworkElement.TagProperty);
            });
        }

        private static string? BmdAxisTitle(TextBox first, string? caption) => Path(first, TextBox.TextProperty) switch
        {
            "FirstVertX" => "V1",
            "SecondVertX" => "V2",
            "ThirdVertX" => "V3",
            "RotationXDegrees" => Loc("Rotation") + " (°)",
            _ => caption == null ? null : Loc(caption),
        };

        private void BmdSoundPoint(StackPanel point, TextBlock index, LayoutEdits edits)
        {
            edits.Rebind(index, TextBlock.TextProperty, new Binding("Index") { StringFormat = BmdDisplay.Text("Point") });
            edits.Set(index, FrameworkElement.WidthProperty, double.NaN);
            edits.Set(index, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
            edits.Resource(index, TextBlock.ForegroundProperty, "Appearance.Muted");
            ReplaceAxisRow(point, point.Children.OfType<TextBox>().ToArray(), ["X", "Y", "Z"], edits, insertAt: 1);
        }

        private void BmdFields(FrameworkElement[] fields, LayoutEdits edits)
        {
            foreach (var text in fields.OfType<TextBlock>())
            {
                if (Path(text, TextBlock.TextProperty) == "Description")
                    edits.Rebind(text, TextBlock.TextProperty, BmdBinding("Description", "Description"));
                else if (!BindingOperations.IsDataBound(text, TextBlock.TextProperty) &&
                         _bmdLabels.TryGetValue(text.Text, out var value))
                    edits.Set(text, TextBlock.TextProperty, value);
                if (text.FontStyle == FontStyles.Italic)
                {
                    edits.Set(text, TextBlock.FontStyleProperty, FontStyles.Normal);
                    edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Muted");
                }
            }
            foreach (var check in fields.OfType<CheckBox>())
                if (check.Content is string label && _bmdLabels.TryGetValue(label, out var caption))
                    edits.Set(check, ContentControl.ContentProperty, caption);
            foreach (var grid in fields.OfType<Grid>().Where(g => g.ColumnDefinitions.Count == 2))
            {
                var rgb = grid.Children.OfType<StackPanel>().FirstOrDefault(row =>
                    row.Children.OfType<TextBox>().Count(input => input.Width == 50) == 3);
                if (rgb != null)
                {
                    // Preserve the original lost-focus handlers, validation and three numeric bindings.
                    var index = Grid.GetRow(rgb);
                    var label = grid.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == index);
                    edits.Set(label, TextBlock.TextProperty, BmdDisplay.Text("Color"));
                    edits.Set(label, Grid.ColumnSpanProperty, 2);
                    var extra = new RowDefinition { Height = GridLength.Auto };
                    grid.RowDefinitions.Insert(index + 1, extra);
                    edits.OnRestore(() => grid.RowDefinitions.Remove(extra));
                    foreach (var child in grid.Children.OfType<FrameworkElement>().Where(c => Grid.GetRow(c) > index))
                        edits.Set(child, Grid.RowProperty, Grid.GetRow(child) + 1);
                    edits.Set(rgb, Grid.RowProperty, index + 1);
                    edits.Set(rgb, Grid.ColumnProperty, 0);
                    edits.Set(rgb, Grid.ColumnSpanProperty, 2);
                    edits.Set(rgb, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
                }
                foreach (var field in grid.Children.OfType<Control>().Where(c => Grid.GetColumn(c) == 1))
                {
                    edits.Set(field, FrameworkElement.MinHeightProperty, 24d);
                    edits.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 3));
                }
            }
        }
    }
}
