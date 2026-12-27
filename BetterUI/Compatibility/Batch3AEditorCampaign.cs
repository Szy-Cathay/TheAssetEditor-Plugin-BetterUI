using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Editors.Appearance.Theme;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch3AEditorStyles
{
    private sealed partial class EditorLayout
    {
        private static string CampaignText(string key) => Loc("Appearance.Campaign." + key);

        private void CampaignLayout(Grid grid)
        {
            CampaignToolbar(grid);
            var warning = grid.Children.OfType<Border>().First(item => item.Child is TextBlock);
            _edits.Set(warning, UIElement.SnapsToDevicePixelsProperty, true);
            _edits.Resource(warning, Border.BackgroundProperty, "Appearance.Surface.Control");
            _edits.Resource((TextBlock)warning.Child, TextBlock.ForegroundProperty, "Appearance.Warning");

            var body = grid.Children.OfType<Grid>().Single(g => Grid.GetRow(g) == 2);
            var statuses = body.Children.OfType<DockPanel>().Single();
            var right = body.Children.OfType<Grid>().Single();
            var leftCard = Card(body, statuses, "AppearanceCampaignStatuses");
            // Keep a plain layout boundary so the splitter can track the entire column.
            var rightEdge = _edits.Gate(body, right);
            rightEdge.Name = "AppearanceCampaignSections";
            _edits.Set(body.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 224d);
            _edits.Set(body.ColumnDefinitions[2], ColumnDefinition.MinWidthProperty, 270d);
            Split(body, statuses, right, leftCard, rightEdge);

            var list = statuses.Children.OfType<ListBox>().Single();
            var labels = statuses.Children.OfType<TextBlock>().ToArray();
            CampaignHeader(statuses, CampaignText("Statuses"), list);
            _edits.Remove(statuses, labels[0]);
            var hint = labels[1];
            Muted(hint);
            _edits.Set(hint, FrameworkElement.NameProperty, "AppearanceCampaignHint");
            _edits.Set(hint, TextBlock.FontStyleProperty, FontStyles.Normal);
            _edits.Set(hint, FrameworkElement.MinHeightProperty, 34d);
            _edits.Set(hint, FrameworkElement.MarginProperty, new Thickness(10, 0, 10, 6));
            _edits.Bind(hint, TextBlock.TextProperty, new Binding("SelectedStatus.Name")
            {
                Mode = BindingMode.OneWay, Converter = new CampaignStatusDescription(), FallbackValue = "",
            });
            Selection(list, theme.DocumentTemplate("DocumentListRow"));
            _edits.Set(list, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            _edits.Set(list, ItemsControl.ItemTemplateProperty, theme.DocumentDataTemplate("CampaignStatus"));
            _edits.Set(list, ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);

            foreach (var scroll in right.Children.OfType<ScrollViewer>())
            {
                Scroll(scroll, new Thickness(0));
                // Keep the outer edges aligned when a short list needs no scrollbar.
                var sections = (StackPanel)scroll.Content;
                _edits.Bind(sections, FrameworkElement.MarginProperty, new Binding(nameof(ScrollViewer.ComputedVerticalScrollBarVisibility))
                {
                    Source = scroll, Converter = CampaignScrollInset.Instance,
                });
                var groups = sections.Children.OfType<GroupBox>().ToArray();
                foreach (var group in groups)
                {
                    var card = Card(sections, group, "AppearanceCampaignSection");
                    if (group != groups[^1]) card.Margin = new Thickness(0, 0, 0, 7);
                    _edits.OverrideResourceValue(group, Control.TemplateProperty, theme.DocumentTemplate("CampaignGroup"));
                    _edits.Set(group, FrameworkElement.MarginProperty, new Thickness(0));
                    var content = (DockPanel)group.Content;
                    var table = content.Children.OfType<DataGrid>().Single();
                    var key = table.Name switch
                    {
                        "PersistentMetaGrid" => "PersistentMetadata",
                        "PosesGrid" or "DocksGrid" or "IdleGrid" or "SelectionGrid" or "LocomotionGrid" or
                        "TransitionsGrid" or "ActionGrid" or "PortholeGrid" or "UnknownGrid" => table.Name[..^4],
                        _ => null,
                    };
                    CampaignHeader(content, key == null ? (string)group.Header : CampaignText(key));
                    CampaignTable(table);
                }
            }
        }

        private void CampaignToolbar(Grid grid)
        {
            var bar = grid.Children.OfType<ToolBar>().Single();
            foreach (var button in bar.Items.OfType<Button>())
            {
                var (key, help) = Path(button, ButtonBase.CommandProperty) switch
                {
                    "OpenCommand" => ("Open", CampaignText("OpenADifferentCampaignAnimationSet")),
                    "SaveClickedCommand" => ("Save", null),
                    "SaveAsClickedCommand" => ("SaveAs", null),
                    "UndoCommand" => ("Undo", CampaignText("Undo") + " (Ctrl+Z)"),
                    "RedoCommand" => ("Redo", CampaignText("Redo") + " (Ctrl+Y)"),
                    "GenerateFromBattleSetCommand" => ("GenerateFromBattleAnimationSet", null),
                    "FreezeAnimRootInAnimationCommand" => ("FreezeAnimRoot", CampaignText("FreezeHelp")),
                    _ => (null, null),
                };
                if (key == null) continue;
                if (button.Content is TextBlock label)
                    _edits.Set(label, TextBlock.TextProperty, CampaignText(key));
                else
                    _edits.Set(button, FrameworkElement.ToolTipProperty, help ?? CampaignText(key));
                if (help != null && button.Content is TextBlock)
                    _edits.Set(button, FrameworkElement.ToolTipProperty, help);
            }
            ToolBand(bar);
            var readout = bar.Items.OfType<StackPanel>().Single();
            var band = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            band.ColumnDefinitions.Add(new ColumnDefinition());
            band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            band.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            band.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _edits.Add(grid, band, 0);
            _edits.Move(grid, band, bar, 0);
            _edits.RemoveItem(bar, readout);
            _edits.Add(band, readout, 1);
            _edits.Set(readout, FrameworkElement.NameProperty, "AppearanceCampaignReadout");
            _edits.Set(readout, StackPanel.OrientationProperty, Orientation.Horizontal);
            _edits.Set(readout, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            _edits.Set(readout, FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));
            var values = new List<TextBlock>();
            foreach (var row in readout.Children.OfType<StackPanel>())
            {
                _edits.Set(row, FrameworkElement.MarginProperty, new Thickness(6, 0, 10, 0));
                var label = row.Children.OfType<TextBlock>().First();
                var value = row.Children.OfType<TextBlock>().Last();
                var skeleton = Path(value, TextBlock.TextProperty) == "Bin.SkeletonName";
                _edits.Set(label, TextBlock.TextProperty, CampaignText(skeleton ? "Skeleton" : "Reference") + "  ");
                _edits.Set(row, FrameworkElement.ToolTipProperty, CampaignText(skeleton
                    ? "FixedToTheSkeletonEveryAnimation" : "TheNameStoredInsideTheBin"));
                Muted(label);
                _edits.Set(value, TextBlock.FontWeightProperty, FontWeights.Normal);
                _edits.Set(value, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                _edits.Bind(value, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = value });
                var width = value.MaxWidth;
                _edits.OnRestore(() => value.MaxWidth = width);
                values.Add(value);
            }

            // Move the readout below the buttons before it can push commands into overflow.
            void Arrange(double width)
            {
                var stacked = width < 940;
                Grid.SetColumnSpan(bar, stacked ? 2 : 1);
                Grid.SetColumn(readout, stacked ? 0 : 1);
                Grid.SetColumnSpan(readout, stacked ? 2 : 1);
                Grid.SetRow(readout, stacked ? 1 : 0);
                foreach (var value in values)
                    value.MaxWidth = Math.Clamp((width - (stacked ? 180 : 800)) / 2, 55, 200);
            }
            void Resize(object sender, SizeChangedEventArgs e)
            {
                if (e.WidthChanged) Arrange(e.NewSize.Width);
            }
            Arrange(grid.ActualWidth);
            band.SizeChanged += Resize;
            _edits.OnRestore(() =>
            {
                band.SizeChanged -= Resize;
                bar.ClearValue(Grid.ColumnSpanProperty);
                readout.ClearValue(Grid.ColumnProperty);
                readout.ClearValue(Grid.ColumnSpanProperty);
                readout.ClearValue(Grid.RowProperty);
            });
        }

        private void CampaignHeader(DockPanel content, string title, ListBox? statuses = null)
        {
            var actions = content.Children.OfType<StackPanel>().Single();
            var table = content.Children.OfType<DataGrid>().SingleOrDefault();
            var header = new DockPanel
            {
                Name = "AppearanceCampaignHeader", Height = 34, Margin = new Thickness(10, 0, 6, 0),
            };
            DockPanel.SetDock(header, Dock.Top);
            _edits.Add(content, header, 0);
            _edits.Move(content, header, actions, 0);
            _edits.Set(actions, DockPanel.DockProperty, Dock.Right);
            _edits.Set(actions, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            _edits.Set(actions, FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
            foreach (var button in actions.Children.OfType<Button>())
            {
                // Moving the buttons can invalidate ElementName lookup across the
                // group template. Keep exactly the same target and selected row.
                if (table != null && BindingOperations.GetBinding(button, ButtonBase.CommandParameterProperty)
                    is { Path.Path: nameof(Selector.SelectedItem) } original && original.ElementName == table.Name)
                    _edits.Rebind(button, ButtonBase.CommandParameterProperty,
                        new Binding(nameof(Selector.SelectedItem)) { Source = table, Mode = BindingMode.OneWay });
                if (Path(button, ButtonBase.CommandProperty) is string command)
                    _edits.Set(button, ContentControl.ContentProperty, CampaignText(
                        command.StartsWith("Remove", StringComparison.Ordinal) ? "Remove" : "Add"));
                _edits.Set(button, FrameworkElement.WidthProperty, double.NaN);
                _edits.Set(button, FrameworkElement.MinWidthProperty, 46d);
                _edits.Set(button, FrameworkElement.MinHeightProperty, 24d);
                _edits.Set(button, Control.PaddingProperty, new Thickness(8, 2, 8, 2));
                _edits.Set(button, Control.FontWeightProperty, FontWeights.Normal);
            }
            var heading = new TextBlock
            {
                Text = Caption(title), FontWeight = FontWeights.Normal, FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            if (statuses == null)
                header.Children.Add(heading);
            else
            {
                var count = new TextBlock
                {
                    Name = "AppearanceCampaignCount", VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeights.Normal, Margin = new Thickness(6, 0, 0, 0),
                };
                count.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
                count.SetBinding(TextBlock.TextProperty, new Binding("Items.Count") { Source = statuses });
                var caption = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
                DockPanel.SetDock(count, Dock.Right);
                caption.Children.Add(count);
                caption.Children.Add(heading);
                header.Children.Add(caption);
            }
        }

        private void CampaignTable(DataGrid table)
        {
            Table(table, campaign: true);
            _edits.Set(table, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            _edits.Set(table, DataGrid.ColumnHeaderHeightProperty, 28d);
            _edits.Set(table, Control.FontWeightProperty, FontWeights.Normal);
            var headers = new Style(typeof(DataGridColumnHeader),
                table.ColumnHeaderStyle ?? table.TryFindResource(typeof(DataGridColumnHeader)) as Style);
            headers.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
            headers.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 0, 8, 0)));
            headers.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            _edits.OverrideResourceValue(table, DataGrid.ColumnHeaderStyleProperty, headers);

            foreach (var column in table.Columns)
            {
                var field = column switch
                {
                    DataGridBoundColumn { Binding: Binding binding } => binding.Path?.Path,
                    DataGridTemplateColumn template when template.CellTemplate?.LoadContent() is TextBlock label =>
                        Path(label, TextBlock.TextProperty),
                    _ => null,
                };
                var key = field switch
                {
                    "MetaFile" => "Meta",
                    "DistanceTraveled" => "Distance",
                    "DistanceMinTravled" => "MinDistance",
                    "Animation" or "Type" or "AnimationMeta" or "SoundMeta" or "BlendTime" or "PoseId" or
                    "Dock" or "Meta" or "Weight" or "ModelScale" or "TransitionTo" or "ActionType" or "Value" => field,
                    _ => null,
                };
                if (key == "Type" && column.Header is TextBlock title)
                {
                    _edits.Set(title, TextBlock.TextProperty, CampaignText(key));
                    _edits.Set(title, FrameworkElement.ToolTipProperty, CampaignText("TypeColumnTooltip"));
                }
                else if (key != null && column.Header is string)
                    _edits.Set(column, DataGridColumn.HeaderProperty, CampaignText(key));

                // Leave the editable template, full path, validation and update trigger intact.
                if (column is DataGridTemplateColumn && field is "Animation" or "AnimationMeta" or "Meta" or "MetaFile" or "SoundMeta")
                {
                    _edits.Set(column, DataGridTemplateColumn.CellTemplateProperty, theme.DocumentDataTemplate("CampaignPath." + field));
                    _edits.Set(column, DataGridColumn.MinWidthProperty, 116d);
                }
                else
                    _edits.Set(column, DataGridColumn.MinWidthProperty, column.Width.IsStar ? 98d : 76d);
            }
        }

        private sealed class CampaignScrollInset : IValueConverter
        {
            internal static readonly CampaignScrollInset Instance = new();
            public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                value is Visibility.Visible ? new Thickness(0, 0, 13, 0) : new Thickness(0);
            public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
                Binding.DoNothing;
        }
    }
}
