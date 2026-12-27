using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

namespace Editors.Appearance.Compatibility;

internal sealed partial class StandaloneDialogStyles
{
    private void ErrorReport(Window window, Grid root)
    {
        var view = root.Children.OfType<UserControl>().Single();
        if (view.Content is not Grid body || body.Children.OfType<ListView>().SingleOrDefault() is not { View: GridView grid } list)
            return;

        edits.Set(window, FrameworkElement.MinWidthProperty, 470d);
        edits.Set(window, FrameworkElement.MinHeightProperty, 250d);
        Card(root, view, "AppearanceErrorReport").Padding = new Thickness(6);
        edits.Set(list, Control.BackgroundProperty, Brushes.Transparent);
        edits.Set(list, Control.BorderThicknessProperty, new Thickness(0));
        // Keep the original GridView and bindings for sorting, sizing, and the saved report.
        var rows = new Style(typeof(ListViewItem))
        {
            Setters =
            {
                new Setter(Control.TemplateProperty, theme.DialogTemplate("ReportRow")),
                new Setter(Control.ForegroundProperty, new DynamicResourceExtension("Appearance.Text")),
                new Setter(FrameworkElement.FocusVisualStyleProperty, theme.KeyboardFocusVisual),
                new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1)),
            }
        };
        edits.Set(list, ItemsControl.ItemContainerStyleProperty, rows);
        foreach (var column in grid.Columns)
        {
            if (column.DisplayMemberBinding is not Binding { Path.Path: "ErrorType" or "ItemName" or "Description" } source)
                continue;

            var key = source.Path.Path;
            var template = theme.DialogDataTemplate("Report" + key);
            edits.OnRestore(() =>
            {
                if (column.CellTemplate == template)
                {
                    column.ClearValue(GridViewColumn.CellTemplateProperty);
                    column.DisplayMemberBinding = source;
                }
            });
            column.DisplayMemberBinding = null;
            column.CellTemplate = template;
            edits.Bind(column, GridViewColumn.WidthProperty, new Binding("ActualWidth")
            {
                Source = list, Mode = BindingMode.OneWay, Converter = new UtilityDialogDisplay(), ConverterParameter = key
            });
            if (column.Header is GridViewColumnHeader header)
            {
                if (key != "Description")
                    edits.Set(header, ContentControl.ContentProperty, UtilityText(key == "ErrorType" ? "Level" : "Item"));
                edits.Set(header, Control.FontWeightProperty, FontWeights.Normal);
                edits.Set(header, Control.PaddingProperty, new Thickness(8, 4, 4, 4));
            }
        }
        EmptyHint(body, list, UtilityText("NoResults"));
        var actions = root.Children.OfType<StackPanel>().Single();
        edits.Set(actions, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(0, 10, 0, 0));
        foreach (var button in actions.Children.OfType<Button>())
        {
            var save = actions.Children.IndexOf(button) == 1;
            edits.Set(button, ContentControl.ContentProperty, UtilityText(save ? "Report" : "Close"));
            UtilityAction(button, save, 126);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(save ? 8 : 0, 0, 0, 0));
        }
    }

    private void ExceptionDetails(Window window, DockPanel root)
    {
        var buttons = root.Children.OfType<Button>().ToArray();
        var force = buttons[0];
        var close = buttons[1];
        var copy = buttons[2];
        edits.Set(copy, ContentControl.ContentProperty, UtilityText("Copy"));
        edits.Set(close, ContentControl.ContentProperty, UtilityText("Close"));
        if (window.Title.Contains("Error - v", StringComparison.Ordinal))
            edits.Set(window, Window.TitleProperty, window.Title.Replace("Error - v", UtilityText("Error") + " - v", StringComparison.Ordinal));
        var actions = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(actions, Dock.Bottom);
        edits.Add(root, actions, 0);
        edits.Set(window, FrameworkElement.MinWidthProperty, 610d);
        edits.Set(window, FrameworkElement.MinHeightProperty, 410d);
        edits.Set(window, FrameworkElement.HeightProperty, Math.Min(560, SystemParameters.WorkArea.Height * 0.84));
        foreach (var button in new[] { copy, close, force })
        {
            edits.Move(root, actions, button, actions.Children.Count);
            edits.Set(button, DockPanel.DockProperty, Dock.Right);
            edits.Set(button, FrameworkElement.MarginProperty, new Thickness(button == copy ? 8 : 0, 0, 0, 0));
            UtilityAction(button, button == copy, 122);
        }
        // Preserve AE's Visibility decision and confirmation for the emergency action.
        edits.Set(force, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        edits.Set(force, ContentControl.ContentProperty, UtilityText("ForceClose"));
        edits.Resource(force, Control.ForegroundProperty, "Appearance.Danger");
        var help = root.Children.OfType<TextBox>().First();
        edits.Set(help, Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
        edits.Resource(help, Control.ForegroundProperty, "Appearance.Muted");
        edits.Set(help, FrameworkElement.MaxHeightProperty, 120d);
        edits.Set(help, Control.TemplateProperty, theme.DialogTemplate("ReportText"));
        var more = root.Children.OfType<Expander>().Single();
        edits.Set(more, HeaderedContentControl.HeaderProperty, UtilityText("Extra"));
        edits.Set(more, Control.TemplateProperty, theme.DialogTemplate("MusicDisclosure"));
        edits.Set(more, FrameworkElement.MarginProperty, new Thickness(0, 6, 0, 0));
        var extra = (TextBox)more.Content;
        edits.Set(extra, FrameworkElement.MaxHeightProperty, 108d);
        edits.Set(extra, TextBox.TextWrappingProperty, TextWrapping.Wrap);
        foreach (var input in root.Children.OfType<TextBox>().Append(extra))
        {
            edits.Set(input, FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));
            edits.Set(input, Control.VerticalContentAlignmentProperty, VerticalAlignment.Top);
            edits.Set(input, TextBoxBase.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        }
        edits.RegularHeadings(Nodes(root));
        var message = root.Children.OfType<TextBlock>().Single();
        edits.Set(message, TextBlock.TextProperty, UtilityText("Message"));
        edits.Set(message, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
    }

    private void TaskProgress(StackPanel root)
    {
        var status = root.Children.OfType<TextBlock>().First();
        var detail = root.Children.OfType<TextBlock>().Last();
        var progress = root.Children.OfType<ProgressBar>().Single();
        foreach (var line in new[] { status, detail })
        {
            edits.Set(line, TextBlock.FontWeightProperty, FontWeights.Normal);
            edits.Bind(line, FrameworkElement.ToolTipProperty, new Binding("Text") { Source = line });
        }
        edits.Set(detail, UIElement.OpacityProperty, 1d);
        edits.Resource(detail, TextBlock.ForegroundProperty, "Appearance.Muted");
        edits.Set(detail, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 10));
        var heading = new DockPanel();
        edits.Add(root, heading, 0);
        var amount = new TextBlock { Margin = new Thickness(10, 0, 0, 0), IsHitTestVisible = false };
        amount.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        amount.SetBinding(TextBlock.TextProperty, new MultiBinding
        {
            StringFormat = "{0:0} / {1:0}",
            Bindings = { new Binding("Value") { Source = progress }, new Binding("Maximum") { Source = progress } }
        });
        amount.Style = new Style(typeof(TextBlock))
        {
            Triggers = { new DataTrigger
            {
                Binding = new Binding("IsIndeterminate") { Source = progress }, Value = true,
                Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) }
            } }
        };
        DockPanel.SetDock(amount, Dock.Right);
        heading.Children.Add(amount);
        edits.Move(root, heading, status, 1);
        edits.Set(progress, FrameworkElement.HeightProperty, 8d);
        edits.Set(progress, Control.TemplateProperty, theme.DialogTemplate("TaskProgress"));
        var cancel = root.Children.OfType<Button>().Single();
        edits.Set(cancel, ContentControl.ContentProperty, UtilityText("Cancel"));
        UtilityAction(cancel);
    }

    private void UpdateNotes(Window window, Grid root)
    {
        var scroll = root.Children.OfType<ScrollViewer>().Single();
        var items = (ItemsControl)scroll.Content;
        edits.Set(window, FrameworkElement.WidthProperty, Math.Min(860, SystemParameters.WorkArea.Width * 0.9));
        edits.Set(scroll, FrameworkElement.MaxHeightProperty, Math.Clamp(SystemParameters.WorkArea.Height - 240, 150, 460));
        foreach (var text in root.Children.OfType<TextBlock>())
        {
            edits.Set(text, TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            edits.Set(text, TextBlock.FontWeightProperty, FontWeights.Normal);
            edits.Resource(text, TextBlock.FontSizeProperty, "Appearance.TextSize");
            edits.Set(text, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 10));
            if (Grid.GetRow(text) == 0)
                edits.Resource(text, TextBlock.ForegroundProperty, "Appearance.Muted");
        }

        // Keep the host's Markdown viewers, hyperlinks, wheel forwarding and list formatting.
        var size = window.TryFindResource("Appearance.TextSize") is double fontSize ? fontSize : window.FontSize;
        void FormatNotes()
        {
            for (var i = 0; i < items.Items.Count; i++)
            {
                if (items.ItemContainerGenerator.ContainerFromIndex(i) is not ContentPresenter item ||
                    VisualTreeHelper.GetChildrenCount(item) == 0 || VisualTreeHelper.GetChild(item, 0) is not Border border)
                    continue;
                edits.Set(border, Border.CornerRadiusProperty, new CornerRadius(8));
                edits.Set(border, Border.PaddingProperty, new Thickness(12, 8, 12, 8));
                edits.Set(border, FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 8));
                edits.Resource(border, Border.BackgroundProperty, "Appearance.Surface.Card");
                if (window.TryFindResource("Appearance.Divider") is Brush divider)
                    edits.OverrideResourceValue(border, Border.BorderBrushProperty, divider);
                if (border.Child is not StackPanel release)
                    continue;
                foreach (var viewer in release.Children.OfType<FlowDocumentScrollViewer>())
                {
                    if (viewer.Document is not { } doc)
                        continue;
                    edits.Set(doc, FlowDocument.PagePaddingProperty, new Thickness(0));
                    // Markdown can put bold spans inside lists and links as well as headings.
                    for (var cursor = doc.ContentStart; cursor != null; cursor = cursor.GetNextContextPosition(LogicalDirection.Forward))
                    {
                        if (cursor.GetPointerContext(LogicalDirection.Forward) != TextPointerContext.ElementStart ||
                            cursor.GetAdjacentElement(LogicalDirection.Forward) is not TextElement element)
                            continue;
                        if (element.FontWeight != FontWeights.Normal)
                            edits.Set(element, TextElement.FontWeightProperty, FontWeights.Normal);
                        if (element is Paragraph p)
                        {
                            edits.Set(p, Block.MarginProperty, new Thickness(0, 3, 0, 3));
                            var heading = p.Tag is string tag && tag.StartsWith("Heading", StringComparison.Ordinal);
                            edits.Set(p, TextElement.FontSizeProperty, heading ? size + 2 : size);
                        }
                    }
                }
            }
        }
        var ready = window.Dispatcher.InvokeAsync(FormatNotes, System.Windows.Threading.DispatcherPriority.Loaded);
        edits.OnRestore(() => ready.Abort());
        var skip = root.Children.OfType<Button>().Single();
        edits.Set(skip, ContentControl.ContentProperty, UtilityText("Skip"));
        UtilityAction(skip);
        UtilityFooter(root.Children.OfType<StackPanel>().Single());
    }
}
