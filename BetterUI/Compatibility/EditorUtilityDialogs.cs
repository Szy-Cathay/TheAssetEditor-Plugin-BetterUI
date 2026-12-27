using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

internal sealed partial class StandaloneDialogStyles
{
    private void RetargetSave(Window window, StackPanel root)
    {
        var form = root.Children.OfType<StackPanel>().Single();
        var batch = form.Children.OfType<GroupBox>().Single();
        var fields = (StackPanel)batch.Content;
        var single = form.Children.OfType<DockPanel>().ToArray();
        var close = root.Children.OfType<DockPanel>().Single().Children.OfType<Button>().Single();
        var save = single[2].Children.OfType<Button>().Single();
        var run = fields.Children.OfType<Button>().Single();

        edits.Set(window, Window.TitleProperty, UtilityText("SaveAnimations"));
        edits.Set(window, Window.SizeToContentProperty, SizeToContent.Height);
        edits.Set(window, FrameworkElement.MinWidthProperty, 520d);
        var scroll = new ScrollViewer
        {
            MaxHeight = Math.Max(180, SystemParameters.WorkArea.Height - 150),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        edits.Add(root, scroll, 0);
        edits.MoveToContent(root, scroll, form);
        var card = new AnimationEditorForms(theme, edits).Card("AppearanceSingleAnimation");
        card.Padding = new Thickness(12);
        card.Margin = new Thickness(0, 0, 0, 8);
        var top = new StackPanel();
        card.Child = top;
        edits.Add(form, card, 0);
        foreach (var row in single)
        {
            edits.Move(form, top, row, top.Children.Count);
            edits.Set(row, FrameworkElement.MarginProperty, new Thickness(0, row == single[0] ? 0 : 8, 0, 0));
            foreach (var label in row.Children.OfType<Label>())
            {
                if (label.Content is ":")
                {
                    edits.Collapse(label);
                    continue;
                }
                var key = row == single[1] ? "Generated" : DockPanel.GetDock(label) == Dock.Right ? "Format" : "SavePrefix";
                edits.Set(label, ContentControl.ContentProperty, UtilityText(key));
                edits.Set(label, Control.FontWeightProperty, FontWeights.Normal);
                edits.Set(label, ContentControl.ContentTemplateProperty, theme.DialogDataTemplate("AudioField"));
                edits.Set(label, Control.PaddingProperty, new Thickness(DockPanel.GetDock(label) == Dock.Right ? 12 : 0, 0, 8, 0));
                edits.Set(label, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
                if (DockPanel.GetDock(label) == Dock.Left)
                    edits.Set(label, FrameworkElement.WidthProperty, 166d);
            }
        }
        var format = single[0].Children.OfType<ComboBox>().Single();
        edits.Set(format, FrameworkElement.WidthProperty, 76d);
        edits.Set(format, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(single[1].Children.OfType<CheckBox>().Single(), FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));

        edits.Set(batch, HeaderedContentControl.HeaderProperty, UtilityText("BatchTitle"));
        edits.Set(batch, Control.TemplateProperty, theme.DialogTemplate("UtilityGroup"));
        edits.Set(batch, Control.FontWeightProperty, FontWeights.Normal);
        edits.Set(batch, FrameworkElement.MarginProperty, new Thickness(0));
        var note = fields.Children.OfType<TextBlock>().Single();
        edits.Set(note, TextBlock.TextProperty, UtilityText("BatchHint"));
        edits.Set(note, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 8));
        edits.Resource(note, TextBlock.ForegroundProperty, "Appearance.Muted");
        foreach (var radio in fields.Children.OfType<RadioButton>())
        {
            var source = radio.GetBindingExpression(ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == "BatchUseSourcePath";
            edits.Set(radio, ContentControl.ContentProperty, UtilityText(source ? "Source" : "Target"));
            edits.Set(radio, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 6));
            edits.Set(radio, ContentControl.ContentTemplateProperty, theme.DialogDataTemplate("AudioField"));
        }
        var folder = fields.Children.OfType<DockPanel>().Single();
        edits.Set(folder, FrameworkElement.MarginProperty, new Thickness(22, 0, 0, 8));
        var path = folder.Children.OfType<TextBox>().Single();
        edits.Set(path, Control.TemplateProperty, theme.DialogTemplate("AudioPath"));
        edits.Bind(path, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = path });
        var browse = folder.Children.OfType<Button>().Single();
        CompactAction(browse);
        edits.Set(browse, ContentControl.ContentProperty, UtilityText("Browse"));
        edits.Set(browse, FrameworkElement.WidthProperty, double.NaN);
        edits.Set(browse, FrameworkElement.MinWidthProperty, 86d);
        edits.Set(browse, FrameworkElement.MarginProperty, new Thickness(6, 0, 0, 0));
        edits.Set(browse, Control.FontWeightProperty, FontWeights.Normal);
        var overwrite = fields.Children.OfType<CheckBox>().Single();
        edits.Set(overwrite, ContentControl.ContentProperty, UtilityText("Overwrite"));
        edits.Set(overwrite, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(close, ContentControl.ContentProperty, UtilityText("Close"));

        foreach (var button in new[] { save, run, close })
        {
            UtilityAction(button, button == save, button == close ? 104 : 140);
            edits.Set(button, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(0, button == save ? 0 : 10, 0, 0));
        }
        edits.Set(save, ContentControl.ContentProperty, UtilityText("SaveCurrent"));
        edits.Set(run, ContentControl.ContentProperty, UtilityText("Batch"));
    }

    private void VertexDebugger(Window window, Grid root)
    {
        var area = SystemParameters.WorkArea;
        edits.Set(window, FrameworkElement.HeightProperty, Math.Min(780, area.Height * 0.86));
        edits.Set(window, FrameworkElement.WidthProperty, Math.Min(1100, area.Width * 0.94));
        edits.Set(window, FrameworkElement.MinWidthProperty, 500d);
        edits.Set(window, FrameworkElement.MinHeightProperty, 250d);
        var tools = root.Children.OfType<StackPanel>().Single();
        var table = root.Children.OfType<DataGrid>().Single();
        var scale = tools.Children.OfType<Label>().Single();
        edits.Set(window, Window.TitleProperty, UtilityText("VertexTitle"));
        edits.Set(scale, ContentControl.ContentProperty, UtilityText("Scale"));
        edits.Set(scale, Control.PaddingProperty, new Thickness(0, 0, 8, 0));
        edits.Set(scale, Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        var stats = tools.Children.OfType<Button>().Single();
        edits.Set(stats, ContentControl.ContentProperty, UtilityText("Stats"));
        UtilityAction(stats);
        edits.Set(stats, FrameworkElement.MarginProperty, new Thickness(10, 0, 0, 0));
        edits.Set(tools, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 10));
        var count = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };
        CountLabel(count, new Binding("Items.Count") { Source = table, StringFormat = UtilityText("Vertices") });
        edits.Add(root, count, root.Children.Count);
        Card(root, table, "AppearanceVertices").Padding = new Thickness(6);
        Table(table, new Thickness(0, 1, 0, 1));
        edits.Resource(table, Control.ForegroundProperty, "Appearance.Text");
        edits.Set(table, DataGrid.AlternatingRowBackgroundProperty, Brushes.Transparent);
        edits.Set(table, DataGrid.HeadersVisibilityProperty, DataGridHeadersVisibility.Column);
        edits.Set(table, DataGrid.MinColumnWidthProperty, 56d);
        edits.Set(table, DataGrid.RowHeightProperty, 26d);
        edits.Set(table, DataGrid.FrozenColumnCountProperty, 1);
        edits.Set(table, DataGrid.EnableColumnVirtualizationProperty, true);
        edits.Set(table, DataGrid.EnableRowVirtualizationProperty, true);
        void Headers(object? sender, EventArgs e)
        {
            foreach (var column in table.Columns)
                if (column.Header is string name && name is "Id" or "AnimIndecies" or "AnimWeights" or "TotalWeight" or
                    "Normal" or "NormalLength" or "BiNormal" or "BiNormalLength" or "Tangent" or "TangentLength" or
                    "Position" or "Uv0" or "Uv1" or "Colour")
                    edits.Set(column, DataGridColumn.HeaderProperty, UtilityText(name));
        }
        Headers(null, EventArgs.Empty);
        table.AutoGeneratedColumns += Headers;
        edits.OnRestore(() => table.AutoGeneratedColumns -= Headers);
        EmptyHint(root, table, UtilityText("NoVertices"));
    }
}
