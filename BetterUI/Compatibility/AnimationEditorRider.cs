using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using Editors.Appearance.Theme;
using Material.Icons;
using Shared.Ui.Common;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationEditorStyles
{
    private sealed partial class HostLayout
    {
        private static string RiderText(string key) => LocExtension.GetText("MountAnimationCreator." + key);

        private void Rider()
        {
            if (_native is not StackPanel
                {
                    Children: [TextBlock title, Expander { Content: StackPanel notes } intro, TabControl { Items.Count: 3 } modes,
                        UserControl output, UserControl preview, Button reset]
                })
                throw new InvalidOperationException("The rider inspector has changed.");

            KeyframeDisplay.SetIsInspector(_workflow, true);
            _layout.Collapse(title);
            _layout.Set(_native, FrameworkElement.MarginProperty, new Thickness(0));
            Forms.NativeTabs(modes, ["MountChange", "AttachedMountChange", "AttachConversion"]);
            RiderHelp(intro, notes, modes);
            RiderFields(output, preview, reset);
            modes.ApplyTemplate();
            if (modes.Template.FindName("ModeInstructions", modes) is Border slot)
                _layout.MoveToChild(_native, slot, intro);

            // The three native mode contents and their bindings stay inside the original tab control.
            AddScenePage();
            var work = NewScroll("AppearanceRiderBody");
            _pages.Add(work);
            _layout.Add(_workflow, work, _workflow.Children.Count);
            _layout.MoveToContent(_workflow, work, _native);

            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition());
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(page, 2);
            _layout.Add(_workflow, page, _workflow.Children.Count);
            _pages.Add(page);
            var scroll = NewScroll("AppearanceRiderOutput");
            Grid.SetRow(scroll, 0);
            page.Children.Add(scroll);
            var fields = new StackPanel();
            scroll.Content = fields;
            _layout.Move(_native, fields, output, 0);
            _layout.Move(_native, fields, preview, 1);
            _layout.Set(reset, Grid.RowProperty, 1);
            _layout.Move(_native, page, reset, 1);
            Tabs("Scene", "RiderWork", "RiderOutput");
            EditorCaption("Rider Animation Editor", RiderText("Title"));
        }

        private void EditorCaption(string original, string translated)
        {
            // Localize only the default tab caption; leave the tool's identity and model untouched.
            for (var parent = VisualTreeHelper.GetParent(host); parent != null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (parent is not TabControl tabs || tabs.ItemContainerGenerator.ContainerFromItem(host.DataContext) is not TabItem tab)
                    continue;
                var caption = EditorSurfaceStyles.Descendants(tab).OfType<TextBlock>().FirstOrDefault(t =>
                    ReferenceEquals(t.DataContext, host.DataContext) && t.Text == original &&
                    BindingOperations.GetBinding(t, TextBlock.TextProperty)?.Path.Path == "DisplayName");
                if (caption != null)
                    _layout.SubstituteBinding(caption, TextBlock.TextProperty, translated);
                return;
            }
        }

        private void RiderHelp(Expander intro, StackPanel notes, TabControl modes)
        {
            _layout.Set(intro, FrameworkElement.NameProperty, "AppearanceRiderHelp");
            _layout.Set(intro, HeaderedContentControl.HeaderProperty, KeyframeDisplay.Label("Help"));
            _layout.Set(intro, Expander.IsExpandedProperty, false);
            _layout.Set(intro, Control.TemplateProperty, theme.AnimationTemplate("InlineFieldSection"));
            _layout.Set(intro, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
            _layout.Set(notes.Children.OfType<TextBlock>().First(), TextBlock.TextProperty, Loc("RiderIntro"));
            foreach (var run in notes.Children.OfType<TextBlock>().SelectMany(t => t.Inlines.OfType<Run>()))
                _layout.Set(run, TextElement.FontWeightProperty, FontWeights.Normal);

            for (var i = 0; i < modes.Items.Count; i++)
            {
                var tab = (TabItem)modes.Items[i];
                var body = (StackPanel)(tab.Content is UserControl control ? control.Content : tab.Content);
                var parts = AnimationEditorForms.Nodes(body).ToArray();
                var help = new StackPanel();
                var style = new Style(typeof(StackPanel));
                style.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
                var active = new DataTrigger { Binding = new Binding(nameof(TabControl.SelectedIndex)) { Source = modes }, Value = i };
                active.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
                style.Triggers.Add(active);
                help.Style = style;
                _layout.Add(notes, help, 1 + i);
                var text = body.Children.OfType<TextBlock>().First();
                if (i < 2)
                    _layout.Set(text, TextBlock.TextProperty, Loc(i == 0 ? "RiderSyncHelp" : "RiderAttachedHelp"));
                _layout.Move(body, help, text, 0);
                if (i == 0)
                {
                    var vertex = parts.OfType<TextBlock>().Single(t => t.Parent is Grid && Grid.GetColumnSpan(t) == 3);
                    _layout.Move((Grid)vertex.Parent, help, vertex, help.Children.Count);
                }

                // Only explanatory paragraphs move. Keep AE's live validation labels beside their actions.
                if (parts.OfType<Expander>().Where(e => e.Content is StackPanel).ToArray() is not
                    [{ Header: TextBlock current }, { Content: StackPanel batch } wholeSet])
                    throw new InvalidOperationException("The rider action sections have changed.");
                _layout.Set(current, TextBlock.TextProperty, Loc("RiderSlot"));
                _layout.Set(wholeSet, Expander.IsExpandedProperty, false);
                var info = batch.Children.OfType<TextBlock>().First();
                _layout.Move(batch, help, info, help.Children.Count);
                if (batch.Children.OfType<Button>().SingleOrDefault() is { } refit)
                    _layout.Set(refit, FrameworkElement.ToolTipProperty, Loc("RiderBatchTip"));
            }
        }

        private void RiderFields(UserControl output, UserControl preview, Button reset)
        {
            var forms = Forms;
            var fields = AnimationEditorForms.Nodes(_native).ToArray();
            foreach (var vector in fields.OfType<UserControl>().Where(v => v.GetType().Name == "Vector3View"))
            {
                forms.Vector(vector);
                _formatted.Add(vector);
            }
            foreach (var section in fields.OfType<Expander>())
                if (section.Content is Grid grid)
                    RiderGrid(grid);

            foreach (var button in fields.OfType<Button>())
                forms.RiderAction(button);
            foreach (var text in fields.OfType<TextBlock>())
            {
                if (BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path is not { } path ||
                    !path.EndsWith("Status.Value", StringComparison.Ordinal)) continue;
                _layout.Rebind(text, TextBlock.TextProperty, new Binding(path) { Mode = BindingMode.OneWay, Converter = new RiderStatus() });
                _layout.Resource(text, TextBlock.ForegroundProperty, "Appearance.Warning");
                _layout.Set(text, FrameworkElement.MarginProperty, new Thickness(2, 3, 2, 2));
            }

            var version = AnimationEditorForms.Nodes(output).OfType<ComboBox>().Single();
            _layout.Set(version, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            var copy = AnimationEditorForms.Nodes(preview).OfType<Button>().Single();
            _layout.Set(copy, ContentControl.ContentProperty, Loc("RiderCopy"));
            _layout.Set(copy, FrameworkElement.ToolTipProperty, Loc("RiderCopyTip"));
            _layout.Set(copy, FrameworkElement.MarginProperty, new Thickness(2, 6, 2, 2));
            _layout.Set(reset, ContentControl.ContentProperty, Loc("RiderReset"));
            _layout.Set(reset, FrameworkElement.ToolTipProperty, Loc("RiderResetTip"));
            _layout.Set(reset, ContentControl.ContentTemplateProperty, theme.AnimationDataTemplate("ResetLabel"));
            _layout.Set(reset, FrameworkElement.HeightProperty, 28d);
            _layout.Set(reset, FrameworkElement.MarginProperty, new Thickness(8, 6, 12, 8));
            _layout.Set(reset, FrameworkElement.NameProperty, "AppearanceRiderReset");
            forms.Fields(_native);
        }

        private void RiderGrid(Grid grid)
        {
            _layout.Set(grid.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(78));
            var offsets = grid.Children.OfType<UserControl>().Where(c => c.GetType().Name == "Vector3View")
                .Select(Grid.GetRow).ToArray();
            foreach (var label in grid.Children.OfType<Label>())
            {
                _layout.Set(label, ContentControl.ContentTemplateProperty, theme.AnimationDataTemplate("RiderFieldLabel"));
                if (offsets.Length == 2 && offsets.Contains(Grid.GetRow(label)))
                    _layout.Set(label, ContentControl.ContentProperty, Loc(Grid.GetRow(label) == offsets[0] ? "RiderPosition" : "RiderRotation"));
            }

            foreach (var field in grid.Children.OfType<FrameworkElement>().Where(f => f is TextBox or ComboBox or UserControl))
                _layout.Set(field, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
            if (grid.ColumnDefinitions.Count != 3) return;
            _layout.Set(grid.ColumnDefinitions[2], ColumnDefinition.WidthProperty, GridLength.Auto);
            var action = grid.Children.OfType<Button>().Single();
            var value = grid.Children.OfType<TextBox>().Single();
            _layout.Set(action, FrameworkElement.MarginProperty, new Thickness(4, 2, 0, 2));
            if (BindingOperations.GetBinding(value, TextBox.TextProperty)?.Path.Path == "AttachSkeletonName.Value")
            {
                _layout.Set(action, ContentControl.ContentTemplateProperty, null);
                Forms.Icon(action, MaterialIconKind.FolderOpenOutline);
                _layout.Set(value, Control.TemplateProperty, theme.AnimationTemplate("KeyframeInput"));
                _layout.Bind(value, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBox.Text))
                {
                    Source = value, Converter = new KeyframeDisplay(), ConverterParameter = value.ToolTip as string ?? "",
                });
            }
            else
            {
                _layout.Set(action, FrameworkElement.MinWidthProperty, 48d);
                _layout.Set(action, FrameworkElement.MinHeightProperty, 24d);
            }
        }

        private sealed class RiderStatus : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                var message = value as string ?? "";
                var prefix = RiderText("Needs");
                if (!message.StartsWith(prefix, StringComparison.Ordinal)) return message;
                var needs = message[prefix.Length..].TrimStart().Replace(RiderText("Needs.RiderSet"), Loc("RiderSet"))
                    .Replace(RiderText("Needs.MountSet"), Loc("MountSet"));
                return prefix.EndsWith('：') ? prefix + needs.Replace(", ", "、") : prefix + " " + needs;
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }
    }
}
