using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace Editors.Appearance.Compatibility;

internal sealed partial class Batch3AEditorStyles
{
    private sealed partial class EditorLayout
    {
        private static string ScriptLabel(string key) => Loc("Appearance.MusicDat." + key);

        private void MusicDatLayout(Grid grid)
        {
            var toolbar = grid.Children.OfType<DockPanel>().Single();
            var open = toolbar.Children.OfType<Button>().Single();
            _edits.Set(open, FrameworkElement.ToolTipProperty, ScriptLabel("Open"));
            DockToolBand(grid, toolbar, divider: false);
            var body = grid.Children.OfType<Grid>().Single();
            _edits.Set(body, FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 0));
            var left = body.Children.OfType<Grid>().Single();
            var code = body.Children.OfType<DockPanel>().Single();
            var right = Card(body, code, "AppearanceMusicDatCode");
            var leftEdge = _edits.Gate(body, left);
            _edits.Set(left, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(code, FrameworkElement.MarginProperty, new Thickness(0));
            _edits.Set(body.ColumnDefinitions[0], ColumnDefinition.WidthProperty, new GridLength(376));
            _edits.Set(body.ColumnDefinitions[0], ColumnDefinition.MinWidthProperty, 240d);
            Split(body, left, code, leftEdge, right);

            var functions = left.Children.OfType<DockPanel>().Single();
            var tabs = left.Children.OfType<TabControl>().Single();
            var top = Card(left, functions, "AppearanceMusicDatFunctions");
            var bottom = Card(left, tabs, "AppearanceMusicDatTables");
            _edits.Set(tabs, FrameworkElement.MarginProperty, new Thickness(0));
            Split(left, functions, tabs, top, bottom, rows: true);
            var title = functions.Children.OfType<TextBlock>().Single();
            FormatHeading(title, inspector: true);
            _edits.Set(title, TextBlock.TextProperty, ScriptLabel("Functions"));
            var selected = code.Children.OfType<TextBlock>().Single();
            FormatHeading(selected, inspector: true);
            _edits.Rebind(selected, TextBlock.TextProperty, new Binding("SelectedFunction.Name")
            {
                StringFormat = ScriptLabel("Selected"), FallbackValue = "", Mode = BindingMode.OneWay,
            });
            _edits.Bind(selected, FrameworkElement.ToolTipProperty, new Binding("SelectedFunction.Name"));

            StyleMusicContent(body);
            var list = functions.Children.OfType<DataGrid>().Single();
            MusicDatTable(list, "Functions");
            foreach (var tab in tabs.Items.OfType<TabItem>())
            {
                var table = (DataGrid)tab.Content;
                var source = Path(table, ItemsControl.ItemsSourceProperty)!;
                _edits.Set(tab, HeaderedContentControl.HeaderProperty, ScriptLabel(source));
                MusicDatTable(table, source);
            }
            foreach (var tab in code.Children.OfType<TabControl>().Single().Items.OfType<TabItem>())
                MusicDatPage(tab);
            MusicDatStatus(grid, body, toolbar.Children.OfType<TextBlock>().Single(), list);
        }

        private void MusicDatStatus(Grid grid, Grid body, TextBlock status, DataGrid functions)
        {
            var hint = new TextBlock
            {
                Name = "AppearanceMusicDatEmpty", Text = ScriptLabel("Empty"),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16),
                FontWeight = FontWeights.Normal, IsHitTestVisible = false,
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            Grid.SetRow(hint, Grid.GetRow(body));
            _edits.Add(grid, hint, grid.Children.Count);
            // An opened script can have zero functions. Only the initial view has no status.
            _edits.Bind(body, UIElement.VisibilityProperty, ScriptDisplay("StatusText",
                value => value is "" ? Visibility.Collapsed : Visibility.Visible));
            hint.SetBinding(UIElement.VisibilityProperty, ScriptDisplay("StatusText",
                value => value is "" ? Visibility.Visible : Visibility.Collapsed));
            _edits.SubstituteBinding(status, TextBlock.TextProperty, "");
            _edits.Bind(status, UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = body });
            _edits.Bind(status, FrameworkElement.ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = status });

            // The host's raw word count includes operands. Use the same decoded
            // rows as the function list, including the decoded part of a partial
            // function. Coalesce the Clear/Add sequence when another file loads.
            var rows = (INotifyCollectionChanged)functions.Items;
            DispatcherOperation? pending = null;
            rows.CollectionChanged += Changed;
            _edits.OnRestore(() =>
            {
                rows.CollectionChanged -= Changed;
                pending?.Abort();
            });
            Update();

            void Changed(object? sender, NotifyCollectionChangedEventArgs args) =>
                pending ??= functions.Dispatcher.InvokeAsync(Update, DispatcherPriority.DataBind);

            void Update()
            {
                pending = null;
                var count = functions.Items.Count;
                var instructions = 0;
                var incomplete = 0;
                if (count > 0)
                {
                    // MusicDatEditor is an optional plugin. Do not reference its assembly.
                    var properties = TypeDescriptor.GetProperties(functions.Items[0]);
                    var length = properties["InstructionCount"];
                    var exact = properties["DecodedExactly"];
                    foreach (var row in functions.Items)
                    {
                        if (length?.GetValue(row) is not int size || exact?.GetValue(row) is not bool complete)
                        {
                            status.Text = string.Format(ScriptLabel("FunctionsOnly"), count);
                            return;
                        }
                        instructions += size;
                        if (!complete) incomplete++;
                    }
                }
                status.Text = string.Format(ScriptLabel("Stats"), count, instructions) +
                    (incomplete == 0 ? "" : "  ·  " + string.Format(ScriptLabel("Partial"), incomplete));
            }
        }

        private void MusicDatPage(TabItem tab)
        {
            var panel = (DockPanel)tab.Content;
            var instructions = panel.Children.OfType<DataGrid>().SingleOrDefault();
            var key = instructions == null ? "Pseudocode" : "Instructions";
            _edits.Set(tab, HeaderedContentControl.HeaderProperty, ScriptLabel(key));
            _edits.Set(panel, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            var native = panel.Children.OfType<TextBlock>().Single();
            var explanation = new TextBlock
            {
                Text = ScriptLabel(key + "Help"), FontWeight = FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(17, 3, 6, 4),
            };
            explanation.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Muted");
            var help = new Expander
            {
                Name = "AppearanceMusicDatHelp", Header = ScriptLabel("ReadOnly"),
                Template = theme.DialogTemplate("MusicDisclosure"), Content = explanation,
                Margin = new Thickness(0, 0, 0, 5), FontWeight = FontWeights.Normal,
            };
            DockPanel.SetDock(help, Dock.Top);
            _edits.Replace(panel, native, help);
            if (instructions != null)
                MusicDatTable(instructions, key);
            else
            {
                var text = panel.Children.OfType<TextBox>().Single();
                _edits.Set(text, TextBlock.LineHeightProperty, 18d);
                _edits.Set(text, Control.FontWeightProperty, FontWeights.Normal);
            }
        }

        private void MusicDatTable(DataGrid table, string source)
        {
            if (source == "StringConstants")
                EditorContextMenus.MusicSymbols(table, _edits);
            _edits.Set(table, DataGrid.HeadersVisibilityProperty, DataGridHeadersVisibility.Column);
            if (source != "Instructions")
                _edits.Set(table, FrameworkElement.MarginProperty, new Thickness(6, 0, 6, 6));
            if (source is "Functions" or "StringConstants")
                _edits.Set(table, FrameworkElement.ToolTipProperty, ScriptLabel(source + "Hint"));
            foreach (var column in table.Columns.OfType<DataGridTextColumn>())
            {
                if (column.Binding is not Binding binding) continue;
                var property = binding.Path.Path;
                var heading = property switch
                {
                    "Index" => "#",
                    "Name" when source == "StringConstants" => "#",
                    "DisplayName" => ScriptLabel("Name"),
                    "Value" when source == "StringConstants" => ScriptLabel("Text"),
                    "Value" when source == "Intrinsics" => ScriptLabel("Arguments"),
                    "Value" => ScriptLabel("Initial"),
                    _ => ScriptLabel(property),
                };
                _edits.Set(column, DataGridColumn.HeaderProperty, heading);
                var width = property switch
                {
                    "InstructionCount" or "Address" => 68,
                    "Mnemonic" => 152,
                    "Value" when source == "Intrinsics" => 88,
                    "Value" when source is "Variables" or "Triggers" => 68,
                    _ => 0,
                };
                if (width > 0)
                    _edits.Set(column, DataGridColumn.WidthProperty, new DataGridLength(width));
                if (source == "Intrinsics" && property == "Value")
                    DisplayColumn(column, ScriptDisplay(property, value =>
                        value is string args && args.EndsWith(" args", StringComparison.Ordinal)
                            ? string.Format(ScriptLabel("ArgCount"), args[..^5]) : value));

                var cell = new Style(typeof(TextBlock), column.ElementStyle);
                cell.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Normal));
                cell.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
                if (property is not ("Index" or "InstructionCount" or "Address"))
                    cell.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,
                        new Binding(nameof(TextBlock.Text)) { RelativeSource = RelativeSource.Self }));
                if (property == "DisplayName")
                {
                    var row = new Style(typeof(DataGridCell), column.CellStyle);
                    var entry = new DataTrigger { Binding = new Binding("IsKnownEntryPoint"), Value = true };
                    entry.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
                    row.Triggers.Add(entry);
                    _edits.Set(column, DataGridColumn.CellStyleProperty, row);
                    foreach (var (flag, key) in new[] { ("IsKnownEntryPoint", "FunctionsHint"), ("IsLikelyUnreachable", "Unreachable") })
                    {
                        var trigger = new DataTrigger { Binding = new Binding(flag), Value = true };
                        var note = ScriptLabel(key);
                        trigger.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,
                            ScriptDisplay("Name", name => name + Environment.NewLine + note)));
                        cell.Triggers.Add(trigger);
                    }
                }
                _edits.OverrideResourceValue(column, DataGridBoundColumn.ElementStyleProperty, cell);
            }
        }

        private static Binding ScriptDisplay(string path, Func<object, object> format) =>
            new(path) { Mode = BindingMode.OneWay, Converter = new ScriptValue(format) };

        private sealed class ScriptValue(Func<object, object> format) : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => format(value);
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }
    }
}
