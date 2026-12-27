using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using Shared.Ui.BaseDialogs.FilterDialog;
using Editors.Appearance.Theme;
using Material.Icons;

namespace Editors.Appearance.Compatibility;

internal sealed class KitbashAnimationPlayer(ThemeStyles theme, LayoutEdits edits)
{
    internal void Attach(UserControl playerView)
    {
        if (playerView.Content is not Grid { RowDefinitions.Count: 2, Children: [ToggleButton bar, Grid body] } player ||
            body.Children is not [StackPanel frame, StackPanel transport, GroupBox { Content: Expander selector } group] ||
            transport.Children.Count != 5)
            return;

        edits.Set(player.RowDefinitions[0], RowDefinition.HeightProperty, new GridLength(26));
        edits.Set(player.RowDefinitions[1], RowDefinition.HeightProperty, GridLength.Auto);
        edits.Set(bar, Control.TemplateProperty, theme.KitbashTemplate("KitbashAnimationBar"));
        edits.Set(bar, FrameworkElement.NameProperty, "AppearanceKitbashAnimationBar");
        edits.Set(bar, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(bar, FrameworkElement.MinHeightProperty, 0d);
        edits.Set(bar, FrameworkElement.HeightProperty, 26d);

        edits.Set(body, FrameworkElement.MarginProperty, new Thickness(8, 4, 8, 6));
        edits.Set(body.ColumnDefinitions[0], ColumnDefinition.WidthProperty, GridLength.Auto);
        edits.Set(body.RowDefinitions[0], RowDefinition.HeightProperty, GridLength.Auto);
        edits.Set(body.RowDefinitions[1], RowDefinition.HeightProperty, GridLength.Auto);
        edits.Set(body.RowDefinitions[2], RowDefinition.HeightProperty, new GridLength(0));
        foreach (var width in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
        {
            var column = new ColumnDefinition { Width = width };
            body.ColumnDefinitions.Add(column);
            edits.OnRestore(() => body.ColumnDefinitions.Remove(column));
        }
        edits.Set(transport, Grid.RowProperty, 0);
        edits.Set(transport, FrameworkElement.NameProperty, "AppearanceKitbashTransport");
        edits.Set(transport, FrameworkElement.MarginProperty, new Thickness(0));
        edits.Set(frame, Grid.ColumnProperty, 2);
        edits.Set(frame, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        edits.Set(frame, FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
        edits.Collapse(frame.Children.OfType<TextBlock>().First());
        edits.Set(frame, Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
        edits.Resource(frame, TextElement.ForegroundProperty, "Appearance.Muted");
        SetTransport(transport);

        var progress = new ProgressBar
        {
            Name = "AppearanceKitbashPlaybackProgress", Height = 4, MinHeight = 0, Minimum = 0, Margin = new Thickness(14, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Template = theme.KitbashTemplate("AnimationProgress"),
        };
        progress.SetBinding(RangeBase.MaximumProperty, new Binding("MaxFrames"));
        progress.SetBinding(RangeBase.ValueProperty, new Binding("CurrentFrame"));
        Add(body, progress, 1);

        var badge = new Border
        {
            CornerRadius = new CornerRadius(4), MaxWidth = 192, Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(7, 3, 7, 3), VerticalAlignment = VerticalAlignment.Center,
            Child = AnimationName(),
        };
        badge.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Control");
        badge.SetBinding(FrameworkElement.ToolTipProperty, new Binding("SelectedAnimation.FullPath"));
        Add(body, badge, 3);

        var toggle = new ToggleButton
        {
            Name = "AppearanceKitbashSelectorToggle", Content = Loc("Selector"), MinHeight = 24,
            Padding = new Thickness(7, 1, 7, 1), VerticalAlignment = VerticalAlignment.Center,
        };
        toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(Expander.IsExpanded))
        {
            Source = selector, Mode = BindingMode.TwoWay,
        });
        Add(body, toggle, 4);

        edits.Set(group, Grid.RowProperty, 1);
        edits.Set(group, Grid.ColumnSpanProperty, 5);
        edits.Set(group, FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));
        edits.Set(group, Control.TemplateProperty, theme.KitbashTemplate("AnimationSelectorGroup"));
        edits.Set(selector, Control.TemplateProperty, theme.KitbashTemplate("FieldSection"));
        var header = new DockPanel();
        var title = new TextBlock { Text = Loc("Selector"), FontWeight = FontWeights.SemiBold };
        var animation = AnimationName();
        animation.MaxWidth = 230;
        animation.HorizontalAlignment = HorizontalAlignment.Right;
        animation.Margin = new Thickness(12, 0, 8, 0);
        DockPanel.SetDock(title, Dock.Left);
        header.Children.Add(title);
        header.Children.Add(animation);
        edits.Set(selector, HeaderedContentControl.HeaderProperty, header);
        if (selector.Content is Grid rows && rows.Children is [Grid skeleton, DockPanel animationRow] &&
            skeleton.Children is [DockPanel skeletonRow])
        {
            FormatPicker(skeletonRow, "AppearanceKitbashSkeletonPicker");
            FormatPicker(animationRow, "AppearanceKitbashAnimationPicker");
        }
    }

    private void SetTransport(StackPanel transport)
    {
        var glyphs = new[]
        {
            (MaterialIconKind.SkipPrevious, "FirstFrame"), (MaterialIconKind.StepBackward, "PreviousFrame"),
            (MaterialIconKind.PlayPause, "PlayPause"), (MaterialIconKind.StepForward, "NextFrame"),
            (MaterialIconKind.SkipNext, "LastFrame"),
        };
        for (var i = 0; i < glyphs.Length; i++)
        {
            var button = (ButtonBase)transport.Children[i];
            IconButton(button, glyphs[i].Item1, glyphs[i].Item2);
            if (button is ToggleButton)
            {
                edits.Set(button, FrameworkElement.WidthProperty, 34d);
                edits.Set(button, Control.TemplateProperty, theme.KitbashTemplate("AnimationTransportToggle"));
            }
            else
                edits.Set(button, Control.TemplateProperty, theme.KitbashTemplate("ToolButton"));
        }
    }

    private void FormatPicker(DockPanel row, string name)
    {
        if (row.Children is not [TextBlock caption, TextBlock colon, CollapsableFilterControl picker])
            return;
        edits.Set(row, FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 5));
        edits.Set(caption, FrameworkElement.WidthProperty, 56d);
        edits.Set(caption, FrameworkElement.HeightProperty, double.NaN);
        edits.Set(caption, FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0));
        edits.Resource(caption, TextBlock.ForegroundProperty, "Appearance.Muted");
        edits.Collapse(colon);
        edits.Set(picker, FrameworkElement.NameProperty, name);
        if (picker.FindName("SelectedFileName") is TextBox path &&
            picker.FindName("BrowseButton") is Button browse && picker.FindName("ClearButton") is Button clear)
        {
            edits.Set(path, FrameworkElement.HeightProperty, 24d);
            edits.Set(path, Control.PaddingProperty, new Thickness(6, 1, 6, 1));
            edits.Set(path, Control.TemplateProperty, theme.KitbashTemplate("FieldInput"));
            edits.Bind(path, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBox.Text)) { Source = path });
            KitbashMaterialStyles.ShowPathEnd(path, edits);
            PickerButton(browse, MaterialIconKind.FolderOpenOutline, "Browse");
            PickerButton(clear, MaterialIconKind.Close, "Clear");
        }
        if (picker.FindName("FilterBox") is FilterUserControl filter &&
            filter.FindName("SearchTextBox") is TextBox search &&
            filter.FindName("ResultList") is ListView list)
        {
            if (search.Parent is DockPanel searchRow)
                foreach (var label in searchRow.Children.OfType<Label>())
                    edits.Collapse(label);
            edits.Set(search, Control.TemplateProperty, theme.WorkspaceTemplate("AnimationBrowserSearch"));
            edits.Set(search, FrameworkElement.HeightProperty, 26d);
            edits.Set(search, Control.PaddingProperty, new Thickness(0));
            edits.Set(search, FrameworkElement.TagProperty, Loc("Search"));
            edits.Set(list, Control.TemplateProperty, theme.KitbashTemplate("AnimationBrowserList"));
            edits.Set(list, FrameworkElement.HeightProperty, 142d);
            edits.Set(list, ScrollViewer.CanContentScrollProperty, true);
            var itemStyle = new Style(typeof(ListViewItem), list.ItemContainerStyle);
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, theme.KitbashTemplate("AnimationBrowserItem")));
            itemStyle.Setters.Add(new Setter(FrameworkElement.HeightProperty, 26d));
            itemStyle.Setters.Add(new Setter(Control.FocusVisualStyleProperty, theme.KeyboardFocusVisual));
            edits.Set(list, ItemsControl.ItemContainerStyleProperty, itemStyle);
        }
    }

    private void PickerButton(Button button, MaterialIconKind icon, string tooltip)
    {
        // The host changes Content between Browse and Hide when opening its filter.
        edits.Set(button, FrameworkElement.TagProperty, KitbashStyles.Icon(icon, 16));
        edits.Set(button, FrameworkElement.HeightProperty, 26d);
        edits.Set(button, FrameworkElement.WidthProperty, 28d);
        edits.Set(button, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
        edits.Set(button, FrameworkElement.ToolTipProperty, Loc(tooltip));
        edits.Set(button, Control.TemplateProperty, theme.KitbashTemplate("AnimationPickerButton"));
    }

    private void IconButton(ButtonBase button, MaterialIconKind icon, string tooltip)
    {
        edits.Set(button, ContentControl.ContentProperty, KitbashStyles.Icon(icon, 16));
        edits.Set(button, FrameworkElement.HeightProperty, 26d);
        if (button is not ToggleButton)
            edits.Set(button, FrameworkElement.WidthProperty, 28d);
        edits.Set(button, FrameworkElement.MarginProperty, new Thickness(2, 0, 2, 0));
        edits.Set(button, FrameworkElement.ToolTipProperty, Loc(tooltip));
        edits.Set(button, Control.FontSizeProperty, 12d);
    }

    private static TextBlock AnimationName()
    {
        var name = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        name.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
        name.SetBinding(TextBlock.TextProperty, new Binding("SelectedAnimation.AnimationFile")
        {
            Converter = new FileNameConverter(), ConverterParameter = Loc("NoAnimation"), FallbackValue = Loc("NoAnimation"),
        });
        name.SetBinding(FrameworkElement.ToolTipProperty, new Binding("SelectedAnimation.FullPath"));
        return name;
    }

    private void Add(Grid grid, FrameworkElement element, int column)
    {
        Grid.SetColumn(element, column);
        edits.Add(grid, element, grid.Children.Count);
    }

    private static string Loc(string key) => KitbashStyles.Loc("Player." + key);
}
