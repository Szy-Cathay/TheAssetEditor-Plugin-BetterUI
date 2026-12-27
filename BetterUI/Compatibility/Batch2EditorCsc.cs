using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Editors.Appearance.Settings;
using Shared.Ui.Common;
using Shared.Ui.Common.Timeline;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch2EditorStyles
{
    private sealed partial class EditorLayout
    {
        private static Binding CscBinding(string path, string mode) => new(path)
        {
            Mode = BindingMode.OneWay, Converter = CscDisplay.Instance, ConverterParameter = mode,
        };

        // Only look up known labels from the CSC editor's resource dictionary, never user content.
        private static readonly string[] CscKeys =
        [
            "Timeline.Elements", "Save", "Open", "New", "NewTooltip", "OpenTooltip", "Undo", "Redo",
            "UndoTooltip", "RedoTooltip", "Add", "Model", "VariantModel", "VFX", "SFX", "Animation",
            "PointLight", "SpotLight", "Camera", "CompositeScene", "Prefab", "GroupEmpty", "Delete",
            "Move", "Rotate", "Scale", "GizmoOffSelectionOnly", "Focus", "LookThroughCamera",
            "ResetView", "DetachMakeTopLevel", "FocusIn3DView", "Details", "Event1Stop", "Event2Start",
            "Event2Stop", "Timing", "Begin", "End", "Period", "Flag", "Speed", "OffsetS",
            "TransformChannels", "PosX", "RotX", "Weight", "BasePlacement",
            "TrailingFlagMeaningUnconfirmed", "AttachBoneIndex1Origin", "ReferencedSceneReadOnly",
            "DurationS", "FocusPoint", "RadiusDistance", "WeatherEnvironment", "Light", "Intensity",
            "RangeLen", "Inner", "Outer", "FOV", "Roll", "Near", "Far", "UnknownFlagMeaningUnconfirmed",
            "Splice", "SplicesThisAnimOntoTheGiven", "BoneId", "DepthA", "DepthB", "NodeTransform",
            "ThisElementSTransformCurvesAbove", "2ndSigned", "CompositeScene2",
            "ROOTHeaderFieldsIndependentOfThe", "Play", "Pause", "Stop", "UnsavedChanges",
        ];
        private readonly Dictionary<string, string> _cscLabels = new(StringComparer.Ordinal);

        private void CscLayout(Grid root, Grid main, TreeView tree, GroupBox[] groups, ToolBar toolbar)
        {
            foreach (var key in CscKeys)
            {
                var original = LocExtension.GetText("CscEditor." + key);
                var translated = CscDisplay.Caption(key);
                if (original != translated) _cscLabels[original] = translated;
            }

            SceneStart(root, "Csc", CscBinding("SceneData", "Empty"), CscDisplay.Text("Empty"), CscDisplay.Caption);
            _layout.Bind(main, UIElement.VisibilityProperty, CscBinding("SceneData", "Loaded"));
            SceneAdd(toolbar, CscDisplay.Caption("Add"));
            foreach (var button in toolbar.Items.OfType<Button>()) CscButton(button);
            foreach (var menu in toolbar.Items.OfType<Menu>().Cast<ItemsControl>().Append(tree.ContextMenu!))
            {
                if (menu == null) continue;
                foreach (var item in menu.Items.OfType<MenuItem>().SelectMany(m => m.Items.OfType<MenuItem>().Prepend(m)))
                    if (item.Header is string header && _cscLabels.TryGetValue(header, out var title))
                        _layout.Set(item, HeaderedItemsControl.HeaderProperty, title);
            }

            _layout.Set(tree, FrameworkElement.TagProperty, "Csc");
            foreach (var key in tree.Resources.Keys.OfType<DataTemplateKey>().ToArray())
            {
                if ((key.DataType as Type)?.Name == "CscSceneRootViewModel")
                    ReplaceTemplate(tree.Resources, key, "CscRoot");
                if ((key.DataType as Type)?.Name == "CscElementViewModel")
                    ReplaceTemplate(tree.Resources, key, "CscNode");
            }
            foreach (var group in groups) _layout.Set(group, FrameworkElement.TagProperty, "Bmd");
            _layout.Set(groups[0], HeaderedContentControl.HeaderProperty, CscDisplay.Text("Components"));
            _layout.Set(groups[0], FrameworkElement.ToolTipProperty, CscDisplay.Text("Hint"));
            _layout.Set(groups[1], HeaderedContentControl.HeaderProperty, CscDisplay.Caption("Details"));
        }

        private void CscButton(Button button)
        {
            if (button.ToolTip is string tip && _cscLabels.TryGetValue(tip, out var translated))
                _layout.Set(button, FrameworkElement.ToolTipProperty, translated);
            if (button.Content is not string label || !_cscLabels.TryGetValue(label, out var caption)) return;
            _layout.Set(button, AutomationProperties.NameProperty, caption);
            if (button.ToolTip == null) _layout.Set(button, FrameworkElement.ToolTipProperty, caption);
        }

        private void CscFields(FrameworkElement[] fields, LayoutEdits edits)
        {
            foreach (var text in fields.OfType<TextBlock>())
            {
                switch (Path(text, TextBlock.TextProperty))
                {
                    case "KindName":
                        edits.Rebind(text, TextBlock.TextProperty, CscBinding("KindName", "Type"));
                        edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Muted");
                        break;
                    case "AssetPathLabel":
                        edits.Rebind(text, TextBlock.TextProperty, CscBinding("AssetPathLabel", "Asset"));
                        break;
                    case "DisplayName":
                        edits.Rebind(text, TextBlock.TextProperty, new MultiBinding
                        {
                            Mode = BindingMode.OneWay, Converter = CscDisplay.Instance, ConverterParameter = "Inspector",
                            Bindings = { new Binding("DisplayName"), new Binding("KindName"),
                                new Binding("AssetPath"), new Binding("Element.HeaderString") },
                        });
                        edits.Set(text, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                        edits.Bind(text, FrameworkElement.ToolTipProperty, new Binding("DisplayName"));
                        break;
                    case null when _cscLabels.TryGetValue(text.Text, out var caption):
                        edits.Set(text, TextBlock.TextProperty, caption);
                        break;
                }
            }

            foreach (var input in fields.OfType<TextBox>())
            {
                if (Path(input, TextBox.TextProperty) is "AssetPath" or "SubSceneWeatherPath" or "WeatherPath")
                {
                    edits.OverrideResourceValue(input, Control.TemplateProperty, theme.AnimationTemplate("CscPath"));
                    edits.Bind(input, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = input });
                    edits.Set(input, ToolTipService.ShowOnDisabledProperty, true);
                }
                if (input.Parent is Grid)
                    edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
            }

            // Keep the native ComboBoxItems and their SelectedValuePath="Content".
            foreach (var combo in fields.OfType<ComboBox>())
            {
                if (Path(combo, Selector.SelectedValueProperty) is not ("TimingMode" or "AnchorMode") ||
                    combo.Parent is not UniformGrid grid) continue;
                var key = Path(combo, Selector.SelectedValueProperty)!;
                var caption = CscDisplay.Text(key);
                foreach (var item in combo.Items.OfType<ComboBoxItem>())
                    edits.Set(item, ContentControl.ContentTemplateProperty, theme.VisualDataTemplate("CscMode"));
                edits.Set(combo, FrameworkElement.MinHeightProperty, 24d);
                edits.Set(combo, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
                edits.Set(combo, AutomationProperties.NameProperty, caption);
                edits.Set(grid, UniformGrid.ColumnsProperty, 1);
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(107) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 6, 3), TextWrapping = TextWrapping.Wrap });
                edits.Add(grid, row, grid.Children.IndexOf(combo));
                edits.Move(grid, row, combo, 1);
                edits.Set(combo, Grid.ColumnProperty, 1);
            }
        }

        private void CscTransport(StatusBar status, Grid timeline, Grid transport)
        {
            var play = timeline.Children.OfType<StackPanel>().Single();
            _layout.Move(timeline, transport, play, 0);
            _layout.Set(play, FrameworkElement.MarginProperty, new Thickness(KitbashPanelHandles.EndInset, 1, 0, 2));
            foreach (var button in play.Children.OfType<Button>()) CscButton(button);
            var elements = timeline.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 1);
            _layout.Set(elements, TextBlock.TextProperty, CscDisplay.Caption("Timeline.Elements"));
            _layout.Resource(elements, TextBlock.ForegroundProperty, "Appearance.Muted");
            _layout.Set(elements, FrameworkElement.MarginProperty, new Thickness(6, 0, 4, 2));
            _layout.Set(elements, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            // Let long status messages elide before the time readout. Keep the original Run bindings.
            _layout.Collapse(status);
            var line = new Grid();
            Grid.SetColumn(line, 1);
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _layout.Add(transport, line, transport.Children.Count);
            var clock = timeline.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 0);
            _layout.Move(timeline, line, clock, 0);
            _layout.Set(clock, Grid.ColumnProperty, 3);
            _layout.Set(clock, FrameworkElement.MarginProperty, new Thickness(8, 0, 6, 0));
            var file = Label(0);
            file.MaxWidth = 190;
            file.SetBinding(TextBlock.TextProperty, new Binding("DisplayName"));
            var message = Label(1);
            message.SetBinding(TextBlock.TextProperty, CscBinding("StatusText", "Status"));
            message.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            var dirty = Label(2);
            dirty.ToolTip = CscDisplay.Caption("UnsavedChanges");
            dirty.Text = CscDisplay.Caption("UnsavedChanges");
            dirty.SetBinding(UIElement.VisibilityProperty, new Binding("HasUnsavedChanges") { Converter = new BooleanToVisibilityConverter() });
            dirty.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Warning");
            void Resize(object sender, SizeChangedEventArgs e)
            {
                file.Visibility = e.NewSize.Width >= 520 ? Visibility.Visible : Visibility.Collapsed;
                dirty.Text = e.NewSize.Width >= 420 ? CscDisplay.Caption("UnsavedChanges") : "●";
            }
            line.SizeChanged += Resize;
            TextBlock Label(int column)
            {
                var label = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                label.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text") { Source = label });
                Grid.SetColumn(label, column);
                line.Children.Add(label);
                return label;
            }
        }

        private void CscTimeline(Grid root, Grid main, Border bottom, GridSplitter splitter, SceneOverlay overlay)
        {
            var plots = ((DockPanel)bottom.Child).Children.OfType<ScrollViewer>().Single();
            var timeline = (Grid)plots.Content;
            var tracks = timeline.Children.OfType<TimelineControl>().Single();
            var curve = timeline.Children.OfType<FrameworkElement>().Single(c => c.Name == "CurveEditor");
            _layout.Set(curve, FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            _layout.Set(tracks, FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 2));
            // AE draws the vertical scale with a fixed number of ticks. Scroll in very short
            // windows rather than scaling the plot or changing its mouse coordinate system.
            _layout.Set(curve, FrameworkElement.MinHeightProperty, 158d);
            if (view.TryFindResource("Appearance.Surface.Panel") is SolidColorBrush { Color.R: > 150 })
            {
                _layout.Set(tracks, UIElement.EffectProperty, new CscPlotEffect());
                _layout.Set(curve, UIElement.EffectProperty, new CscPlotEffect());
            }
            var row = root.RowDefinitions[3];
            var gutter = root.RowDefinitions[2];
            var folded = new LayoutEdits();
            var limits = new LayoutEdits();
            var hidden = false;
            bool? shown = null;
            void Adjust()
            {
                // Keep the camera mask in the full viewport. Only constrain the panels drawn over it.
                var available = Math.Max(102, root.ActualHeight - 295);
                var count = Math.Clamp((int)((bottom.ActualHeight - 214) / tracks.RowHeight), 1, 6);
                if (available == row.MaxHeight && tracks.MaxVisibleRows == count) return;
                limits.Restore();
                limits.Set(row, RowDefinition.MaxHeightProperty, available);
                limits.Set(row, RowDefinition.MinHeightProperty, Math.Min(available, 234d));
                limits.Set(tracks, TimelineControl.MaxVisibleRowsProperty, count);
            }
            void Refresh(object? sender, EventArgs args)
            {
                var visible = !hidden && main.Visibility == Visibility.Visible;
                if (shown == visible) return;
                shown = visible;
                folded.Restore();
                if (visible) Adjust();
                else
                {
                    limits.Restore();
                    folded.Set(gutter, RowDefinition.HeightProperty, new GridLength(0));
                    folded.Set(row, RowDefinition.HeightProperty, new GridLength(0));
                    folded.Collapse(bottom);
                    folded.Collapse(splitter);
                }
            }
            void Resize(object sender, SizeChangedEventArgs args)
            {
                if (shown == true) Adjust();
            }
            bottom.SizeChanged += Resize;
            root.SizeChanged += Resize;
            view.LayoutUpdated += Refresh;
            _layout.OnRestore(() =>
            {
                view.LayoutUpdated -= Refresh;
                root.SizeChanged -= Resize;
                bottom.SizeChanged -= Resize;
                limits.Restore();
                folded.Restore();
            });
            overlay.Handles.Add(KitbashPanel.Timeline, bottom, hide =>
            {
                hidden = hide;
                Refresh(null, EventArgs.Empty);
            });
        }
    }
}
