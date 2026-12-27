using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Appearance.Theme;
using GameWorld.Core.SceneNodes;
using Material.Icons;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationEditorStyles
{
    private sealed partial class HostLayout
    {
        private void Skeleton()
        {
            if (_native is not DockPanel
                {
                    Children: [Label title, Grid assets, TreeView tree, Grid actions,
                        GroupBox { Content: Grid options } settings, GroupBox { Content: Grid fields } bone,
                        UniformGrid history, Button save]
                })
                throw new InvalidOperationException("The skeleton inspector has changed.");

            _layout.Collapse(_scene);
            _layout.Collapse(title);
            _layout.Collapse(settings);
            KeyframeDisplay.SetIsInspector(_workflow, true);
            SkeletonAssets(assets);

            var work = new StackPanel();
            var scroll = AddScroll(work, "AppearanceSkeletonBody");
            _pages.Add(scroll);
            // Keep the card edges fixed when the inspector is too short for both cards.
            KeyframeDisplay.SetIsInspector(scroll, false);
            var card = Forms.Card("AppearanceSkeletonTree");
            work.Children.Add(card);
            var list = new StackPanel();
            card.Child = list;
            Move(tree, list);
            Move(actions, list);
            Forms.Tree(tree, 110, skeletonSelection: true);
            _layout.Set(tree, FrameworkElement.MaxHeightProperty, double.PositiveInfinity);
            _layout.Set(actions, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 0));
            var buttons = actions.Children.OfType<Button>().OrderBy(Grid.GetColumn).ToArray();
            BoneAction(buttons[0], MaterialIconKind.Plus, "BoneNew");
            BoneAction(buttons[1], MaterialIconKind.ContentCopy, "BoneDuplicate");
            BoneAction(buttons[2], MaterialIconKind.DeleteOutline, "BoneDelete");
            BoneAction(buttons[3], MaterialIconKind.ClipboardTextOutline, "BoneCopy");
            BoneAction(buttons[4], MaterialIconKind.ContentPaste, "BonePaste");

            var selected = Forms.Group(_native, bone, work, true, "AppearanceSelectedBone");
            KeyframeDisplay.SetIsInspector(selected, true);
            selected.Header = Loc("BoneSelected");
            SkeletonFields(fields, options.Children.OfType<Button>().Single());
            _layout.Bind(tree, FrameworkElement.HeightProperty, new MultiBinding
            {
                Converter = new BoneTreeHeight(card, selected, actions),
                Bindings =
                {
                    new Binding(nameof(ScrollViewer.ViewportHeight)) { Source = scroll },
                    new Binding(nameof(FrameworkElement.ActualHeight)) { Source = selected },
                    new Binding(nameof(FrameworkElement.ActualHeight)) { Source = actions },
                }
            });

            SkeletonSettings(options);
            SkeletonFooter(history, save);
            Tabs("Scene", "BoneEdit", "BoneSettings");
        }

        private void SkeletonAssets(Grid assets)
        {
            var scene = new StackPanel();
            _pages.Add(AddScroll(scene, "AppearanceScenePage"));
            var card = Forms.Card("AppearanceSkeletonAssets");
            scene.Children.Add(card);
            var body = new Grid();
            card.Child = body;
            Move(assets, body);
            _layout.Set(assets, FrameworkElement.MarginProperty, new Thickness(0));
            Forms.SpaceVisibilityChecks(assets);
            _layout.Set(assets.ColumnDefinitions[4], ColumnDefinition.WidthProperty, GridLength.Auto);
            foreach (var label in assets.Children.OfType<Label>().Where(l => Grid.GetColumn(l) == 1))
                _layout.Set(label, ContentControl.ContentProperty, Loc(Grid.GetRow(label) == 0 ? "RiderSkeleton" : "BoneRefMesh"));
            foreach (var button in assets.Children.OfType<Button>())
                BoneAction(button, MaterialIconKind.FolderOpenOutline, Grid.GetRow(button) == 0 ? "BoneLoadSkeleton" : "BoneLoadMesh");
            foreach (var path in assets.Children.OfType<TextBlock>().ToArray())
            {
                var file = new ContentControl
                {
                    ContentTemplate = theme.AnimationDataTemplate("KeyframePath"),
                    VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Focusable = false,
                };
                file.SetBinding(ContentControl.ContentProperty, new Binding(nameof(TextBlock.Text)) { Source = path });
                var field = new Border
                {
                    Child = file, CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 0, 5, 0),
                    MinHeight = 26, Margin = new Thickness(0, 2, 3, 2),
                };
                field.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Control");
                field.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = path });
                Grid.SetRow(field, Grid.GetRow(path));
                Grid.SetColumn(field, Grid.GetColumn(path));
                _layout.Collapse(path);
                _layout.Add(assets, field, assets.Children.Count);
            }
            Forms.Fields(assets);
        }

        private void BoneAction(Button button, MaterialIconKind kind, string label)
        {
            var title = Loc(label);
            _layout.Set(button, AutomationProperties.NameProperty, title);
            _layout.Set(button, FrameworkElement.ToolTipProperty, title);
            _layout.Set(button, ContentControl.ContentProperty, KitbashStyles.Icon(kind, 16));
            _layout.Set(button, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
            _layout.Set(button, Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual);
            _layout.Set(button, FrameworkElement.MarginProperty, new Thickness(1, 0, 1, 0));
            _layout.Set(button, FrameworkElement.MinWidthProperty, 26d);
            _layout.Set(button, FrameworkElement.HeightProperty, 28d);
            _layout.Set(button, Control.PaddingProperty, new Thickness(0));
        }

        private void SkeletonFields(Grid fields, Button focus)
        {
            var labels = new[] { "BoneName", "BoneTransform", "BoneRotation", "", "BoneLength", "BoneTools" };
            foreach (var label in fields.Children.OfType<Label>().Where(l => Grid.GetColumn(l) == 0))
                _layout.Set(label, ContentControl.ContentProperty, Loc(labels[Grid.GetRow(label)]));
            var scale = fields.Children.OfType<DockPanel>().Single();
            var bake = scale.Children.OfType<Button>().Single();
            _layout.Set(bake, ContentControl.ContentProperty, Loc("BoneBake"));
            _layout.Set(bake, FrameworkElement.WidthProperty, double.NaN);
            _layout.Set(bake, FrameworkElement.MinWidthProperty, 60d);
            foreach (var element in fields.Children.OfType<FrameworkElement>().Where(e => Grid.GetColumn(e) >= 2))
            {
                _layout.Set(element, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
                _layout.Set(element, FrameworkElement.MinHeightProperty, 24d);
            }
            foreach (var element in scale.Children.OfType<FrameworkElement>())
                _layout.Set(element, FrameworkElement.MarginProperty, element == bake ? new Thickness(4, 0, 0, 0) : new Thickness(0));

            var tools = fields.Children.OfType<StackPanel>().Single();
            Forms.ViewTools(tools);
            var hints = new[] { "BoneSelectHint", "BoneMoveHint", "BoneRotateHint" };
            foreach (var (tool, key) in tools.Children.OfType<RadioButton>().Zip(hints))
            {
                _layout.Set(tool, FrameworkElement.ToolTipProperty, Loc(key));
                _layout.Set(tool, AutomationProperties.NameProperty, Loc(key));
            }
            var row = new DockPanel();
            Grid.SetRow(row, Grid.GetRow(tools));
            Grid.SetColumn(row, Grid.GetColumn(tools));
            _layout.Add(fields, row, fields.Children.Count);
            _layout.Move((Grid)focus.Parent, row, focus, 0);
            _layout.Set(focus, DockPanel.DockProperty, Dock.Right);
            BoneAction(focus, MaterialIconKind.CrosshairsGps, "BoneFocus");
            _layout.Move(fields, row, tools, 1);
            Forms.Fields(fields);
        }

        private void SkeletonSettings(Grid options)
        {
            var page = new StackPanel();
            _pages.Add(AddScroll(page, "AppearanceSkeletonSettings"));
            var source = Group("RiderSkeleton");
            Field(0, source, "BoneSource");
            Toggle(4, source, "BoneTech");
            var display = Group("BoneDisplay");
            Field(1, display, "BoneSize");
            Toggle(3, display, "BoneWorld");
            Toggle(5, display, "BoneAxes");
            Forms.Fields(page);

            StackPanel Group(string key)
            {
                var content = new StackPanel();
                page.Children.Add(new Expander { Header = Loc(key), IsExpanded = true, Content = content });
                return content;
            }

            void Field(int row, StackPanel group, string key)
            {
                var input = options.Children.OfType<TextBox>().Single(t => Grid.GetRow(t) == row);
                group.Children.Add(new Label { Content = Loc(key), Target = input });
                _layout.Move(options, group, input, group.Children.Count);
                _layout.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 6));
            }

            void Toggle(int row, StackPanel group, string key)
            {
                var check = options.Children.OfType<CheckBox>().Single(t => Grid.GetRow(t) == row);
                _layout.Move(options, group, check, group.Children.Count);
                _layout.Set(check, ContentControl.ContentProperty, Loc(key));
                if (key == "BoneAxes")
                    _layout.Set(check, FrameworkElement.ToolTipProperty, Loc("BoneAxesHint"));
                _layout.Set(check, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
            }
        }

        private void SkeletonFooter(UniformGrid history, Button save)
        {
            var footer = new StackPanel();
            AddStrip(footer, 3, "AppearanceAnimationFooter");
            var hint = new TextBlock
            {
                Name = "AppearanceBoneBakeHint", Text = Loc("BoneBakeHint"),
                Margin = new Thickness(3, 0, 3, 6), TextWrapping = TextWrapping.Wrap,
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Warning");
            footer.Children.Add(hint);

            // The editable skeleton, not the last value in the scale box, determines whether AE can save.
            // AE notifies CanUndo on every history change, including bake, undo, redo and replacement.
            var state = hint.SetBinding(UIElement.VisibilityProperty, new Binding("SceneObjects[0].Data")
            {
                Converter = new BakeRequired(), Mode = BindingMode.OneWay, FallbackValue = Visibility.Collapsed,
            });
            if (editor.DataContext is INotifyPropertyChanged model)
            {
                void RefreshScale(object? sender, PropertyChangedEventArgs args)
                {
                    if (args.PropertyName is "CanUndo" or "BoneScale" or "SkeletonName")
                        state.UpdateTarget();
                }
                model.PropertyChanged += RefreshScale;
                _layout.OnRestore(() => model.PropertyChanged -= RefreshScale);
            }

            var bar = new Grid();
            footer.Children.Add(bar);
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            Move(history, bar);
            Move(save, bar);
            _layout.Set(save, Grid.ColumnProperty, 1);
            _layout.Set(save, FrameworkElement.MarginProperty, new Thickness(5, 0, 0, 0));
            _layout.Set(save, ContentControl.ContentProperty, Loc("BoneSave"));
            _layout.Set(save, FrameworkElement.HeightProperty, 28d);
            Forms.Primary(save, 28, FontWeights.Normal);
            _layout.Set(history, FrameworkElement.MarginProperty, new Thickness(0));
            BoneAction((Button)history.Children[0], MaterialIconKind.UndoVariant, "BoneUndo");
            BoneAction((Button)history.Children[1], MaterialIconKind.RedoVariant, "BoneRedo");
        }

        private sealed class BakeRequired : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                value is ISkeletonProvider source && source.Skeleton?.HasBoneScale() == true
                    ? Visibility.Visible : Visibility.Collapsed;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        private sealed class BoneTreeHeight(Border card, Expander selected, Grid actions) : IMultiValueConverter
        {
            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            {
                if (values is not [double viewport, double properties, double buttons])
                    return 110d;
                var spacing = Vertical(card.BorderThickness) + Vertical(card.Padding) + Vertical(card.Margin)
                    + Vertical(selected.Margin) + Vertical(actions.Margin);
                return Math.Max(110, Math.Floor(viewport - properties - buttons - spacing));
            }

            private static double Vertical(Thickness value) => value.Top + value.Bottom;

            public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture) =>
                throw new NotSupportedException();
        }
    }
}
