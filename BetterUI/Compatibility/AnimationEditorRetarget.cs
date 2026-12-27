using System.Collections;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Appearance.Theme;
using GameWorld.Core.WpfWindow;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationEditorStyles
{
    private sealed partial class HostLayout
    {
        private void Retarget(Grid grid, ContentControl viewport)
        {
            if (_native is not DockPanel { Children: [UserControl settings, Button apply, Button save, Button mapping, UserControl bones] } ||
                settings.Content is not DockPanel sections ||
                bones.Content is not Expander { Content: Grid { Children: [TreeView tree, UserControl selected] } body } ||
                selected.Content is not Grid { Children: [StackPanel fields] })
                throw new InvalidOperationException("The retarget inspector has changed.");

            KeyframeDisplay.SetIsInspector(_workflow, true);
            EditorCaption("Animation transfer tool", Loc("RetargetTitle"));
            AddScenePage();
            AddFormPage("AppearanceRetargetSettings", settings);
            RetargetSettings(sections);
            RetargetBones(body, tree, selected, fields);
            _layout.Collapse(bones);

            var footer = new UniformGrid { Rows = 1 };
            AddStrip(footer, 3, "AppearanceAnimationFooter");
            foreach (var (button, key) in new[] { (mapping, "Map"), (apply, "Apply"), (save, "Save") })
            {
                Move(button, footer);
                _layout.Set(button, ContentControl.ContentProperty, Loc("Retarget" + key));
                _layout.Set(button, FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0));
                _layout.Set(button, FrameworkElement.HeightProperty, 30d);
                _layout.Set(button, Control.FontWeightProperty, FontWeights.Normal);
                _layout.Set(button, Control.PaddingProperty, new Thickness(4, 2, 4, 2));
            }
            Forms.Primary(save, weight: FontWeights.Normal);
            Tabs("Scene", "Transfer", "Bones");
            if (viewport.Content is WpfGame game)
                RetargetMarkers.Attach(grid, game, _sidebar, _layout);
        }

        private void RetargetSettings(DockPanel sections)
        {
            var groups = sections.Children.OfType<Expander>().ToArray();
            string[][] labels = [["Mesh", "Skeleton", "Space"], ["Scale", "Speed", "Zero", "Relative"]];
            for (var i = 0; i < groups.Length; i++)
            {
                _layout.Set(groups[i], HeaderedContentControl.HeaderProperty, Loc(i == 0 ? "RetargetDisplay" : "RetargetAnimation"));
                var rows = ((StackPanel)groups[i].Content).Children.OfType<DockPanel>().ToArray();
                for (var j = 0; j < rows.Length; j++)
                {
                    var row = rows[j];
                    var label = row.Children.OfType<Label>().First();
                    var field = (Control)row.Children[^1];
                    _layout.Set(label, ContentControl.ContentProperty, Loc("Retarget" + labels[i][j]));
                    _layout.Set(label, FrameworkElement.WidthProperty, 144d);
                    _layout.Set(label, ContentControl.ContentTemplateProperty, theme.AnimationDataTemplate("RetargetLabel"));
                    _layout.Set(row, FrameworkElement.MinHeightProperty, 32d);
                    _layout.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 3));
                    _layout.Set(field, FrameworkElement.MinHeightProperty, 26d);
                }
            }
            Forms.Fields(sections);
        }

        private void RetargetBones(Grid body, TreeView tree, UserControl selected, StackPanel fields)
        {
            var page = new Grid { Margin = new Thickness(8) };
            page.RowDefinitions.Add(new RowDefinition());
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(page, 2);
            _layout.Add(_workflow, page, _workflow.Children.Count);
            _pages.Add(page);

            var card = Forms.Card("AppearanceRetargetTree");
            card.Padding = new Thickness(6, 7, 6, 5);
            page.Children.Add(card);
            var treePanel = new DockPanel();
            card.Child = treePanel;
            var header = new DockPanel { Margin = new Thickness(4, 0, 4, 5) };
            DockPanel.SetDock(header, Dock.Top);
            treePanel.Children.Add(header);
            var count = new TextBlock { Name = "AppearanceRetargetCount", FontWeight = FontWeights.Normal };
            count.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            DockPanel.SetDock(count, Dock.Right);
            header.Children.Add(count);
            header.Children.Add(new TextBlock { Text = Loc("RetargetTree"), FontWeight = FontWeights.Normal });
            var summary = new MappingSummary(count);
            count.SetBinding(FrameworkElement.TagProperty, new Binding("BoneManager.FlatBones") { NotifyOnTargetUpdated = true });
            count.TargetUpdated += summary.Rebuild;
            _layout.OnRestore(() =>
            {
                count.TargetUpdated -= summary.Rebuild;
                summary.Detach();
            });
            summary.Refresh();

            _layout.Move(body, treePanel, tree, treePanel.Children.Count);
            _layout.SubstituteBinding(tree, FrameworkElement.MaxHeightProperty, double.PositiveInfinity);
            Forms.Tree(tree, 70, skeletonSelection: true, template: "RetargetBone");

            var properties = Forms.Card("AppearanceRetargetSelectedBone");
            properties.Margin = default;
            properties.Padding = new Thickness(8, 7, 4, 7);
            Grid.SetRow(properties, 1);
            page.Children.Add(properties);
            var scroll = NewScroll("AppearanceRetargetProperties");
            scroll.Padding = new Thickness(0, 0, 6, 0);
            properties.Child = scroll;
            _layout.MoveToContent(body, scroll, selected);
            void Limit(object? sender, SizeChangedEventArgs args) =>
                properties.MaxHeight = Math.Max(72, page.ActualHeight - 145);
            page.SizeChanged += Limit;
            _layout.OnRestore(() => page.SizeChanged -= Limit);
            var visible = new Style(typeof(Border));
            var empty = new DataTrigger { Binding = new Binding("BoneManager.SelectedBone"), Value = null };
            empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            visible.Triggers.Add(empty);
            properties.Style = visible;
            RetargetFields(fields);
        }

        private void RetargetFields(StackPanel fields)
        {
            var rows = fields.Children.OfType<DockPanel>().ToArray();
            _layout.Collapse(rows[0]);
            var title = new TextBlock
            {
                Name = "AppearanceRetargetName", FontWeight = FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 0, 2, 4),
            };
            title.SetBinding(TextBlock.TextProperty, new Binding("BoneManager.SelectedBone.BoneName"));
            title.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = title });
            _layout.Add(fields, title, 0);

            foreach (var (index, name) in new[] { (1, "Position"), (2, "Rotation"), (3, "Length"), (10, "Parent") })
            {
                var row = rows[index];
                var label = row.Children.OfType<Label>().First();
                _layout.Set(label, ContentControl.ContentProperty, Loc("Retarget" + name));
                _layout.Set(label, FrameworkElement.WidthProperty, 92d);
                _layout.Set(row, FrameworkElement.MinHeightProperty, 29d);
            }
            var switches = new[] { "FreezePosition", "FreezeRotation", "FreezeZ", "World", "Translate", "Rotate" };
            UniformGrid pair = null!;
            for (var i = 0; i < switches.Length; i++)
            {
                var row = rows[4 + i];
                var toggle = row.Children.OfType<CheckBox>().Single();
                if (i % 2 == 0)
                {
                    pair = new UniformGrid { Rows = 1, Columns = 2, Margin = new Thickness(2, i == 2 ? 0 : 4, 0, 0) };
                    _layout.Add(fields, pair, fields.Children.IndexOf(row));
                }
                _layout.Move(row, pair, toggle, pair.Children.Count);
                _layout.Collapse(row);
                _layout.Set(toggle, ContentControl.ContentProperty, Loc("Retarget" + switches[i]));
                _layout.Set(toggle, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
                _layout.Set(toggle, ContentControl.ContentTemplateProperty, theme.AnimationDataTemplate("RetargetLabel"));
            }
            var clear = rows[10].Children.OfType<Button>().Single();
            _layout.Set(rows[10], FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 3));
            _layout.Set(clear, ContentControl.ContentProperty, Loc("RetargetClear"));
            _layout.Set(clear, FrameworkElement.WidthProperty, double.NaN);
            _layout.Set(fields.Children.OfType<Button>().Single(), ContentControl.ContentProperty, Loc("RetargetReset"));
            Forms.Fields(fields);
            _layout.RegularHeadings(AnimationEditorForms.Nodes(fields));
        }

        // The tree can be collapsed or virtualized. Observe AE's complete target list
        // and individual mapping changes, without changing the selection or config.
        private sealed class MappingSummary(TextBlock text)
        {
            private readonly Dictionary<INotifyPropertyChanged, bool> _bones = [];
            private int _mapped;

            public void Rebuild(object? sender, DataTransferEventArgs args)
            {
                if (args.Property == FrameworkElement.TagProperty) Refresh();
            }

            public void Refresh()
            {
                Detach();
                if (text.Tag is IEnumerable items)
                    foreach (var bone in items.OfType<INotifyPropertyChanged>())
                    {
                        _bones.Add(bone, false);
                        if (Mapped(bone))
                        {
                            _bones[bone] = true;
                            _mapped++;
                        }
                        bone.PropertyChanged += Changed;
                    }
                Update();
            }

            private void Changed(object? sender, PropertyChangedEventArgs args)
            {
                if (sender is not INotifyPropertyChanged bone || args.PropertyName != "HasMapping") return;
                var value = Mapped(bone);
                if (_bones[bone] == value) return;
                _bones[bone] = value;
                _mapped += value ? 1 : -1;
                Update();
            }

            private static bool Mapped(object bone) => bone.GetType().GetProperty("HasMapping")?.GetValue(bone) is true;
            private void Update() => text.Text = string.Format(Loc("RetargetCount"), _mapped, _bones.Count);
            public void Detach()
            {
                foreach (var bone in _bones.Keys) bone.PropertyChanged -= Changed;
                _bones.Clear();
                _mapped = 0;
            }
        }
    }
}
