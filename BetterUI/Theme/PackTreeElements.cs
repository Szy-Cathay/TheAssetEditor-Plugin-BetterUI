using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Shared.EmbeddedResources;
using Shared.GameFormats.Bmd;
using Shared.Ui.BaseDialogs.PackFileTree;
using Shared.Ui.BaseDialogs.PackFileTree.ValueConverters;

namespace Editors.Appearance.Theme;

// WPF dispatches tooltip events directly to the header, not to its parent tree.
public sealed class PackHeader : Border
{
    protected override void OnToolTipOpening(ToolTipEventArgs e)
    {
        base.OnToolTipOpening(e);
        if (DataContext is not TreeNode node || e.Handled)
            return;
        var path = node.NodeType == NodeType.Root ? node.Name : node.GetFullPath();
        var text = new TextBlock { Text = path, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 };
        var owner = TemplatedParent as ItemsControl;
        while (owner is TreeViewItem)
            owner = ItemsControl.ItemsControlFromItemContainer(owner);
        var preview = (owner?.DataContext as PackFileBrowserViewModel)?.GetTooltip(node);
        if (preview == null)
        {
            ToolTip = text;
            return;
        }
        text.Margin = new Thickness(0, 0, 0, 6);
        ToolTip = new StackPanel { Children = { text, new ContentPresenter { Content = preview } } };
    }

    protected override void OnToolTipClosing(ToolTipEventArgs e)
    {
        base.OnToolTipClosing(e);
        if (ToolTip is StackPanel { Children: [_, ContentPresenter presenter] })
            presenter.Content = null;
        ToolTip = string.Empty;
    }
}

// Keep the host's registered file icons and the special excluded-file marker.
public sealed class PackFileIcon : IValueConverter
{
    private readonly PackFileToImageValueConverter _native = new();

    public object? Convert(object value, Type type, object parameter, CultureInfo culture)
    {
        if (value is not TreeNode { NodeType: NodeType.File })
            return null;
        var icon = _native.Convert(value, type, parameter, culture);
        return ReferenceEquals(icon, IconLibrary.FileIcon) ? null : icon;
    }

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
}

internal enum PackFileKind { Other, Model, Texture, Animation, Skeleton, Material, Audio, Scene, Code }

public sealed class PackFileKindConverter : IValueConverter
{
    public object Convert(object value, Type type, object parameter, CultureInfo culture) =>
        value is TreeNode { NodeType: NodeType.File } node ? Classify(node) : PackFileKind.Other;

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;

    // Only inspect the visible node and its ancestors. Opening the asset would be expensive on game packs.
    internal static PackFileKind Classify(TreeNode node)
    {
        var name = node.Name;
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        bool InFolder(string folder)
        {
            for (var parent = node.Parent; parent is { NodeType: NodeType.Directory }; parent = parent.Parent)
                if (parent.Name.Equals(folder, ignoreCase))
                    return true;
            return false;
        }

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".rigid_model_v2" or ".wsmodel" or ".variantmeshdefinition" or ".gltf" or ".glb" or ".fbx" or ".obj" => PackFileKind.Model,
            ".dds" or ".png" or ".jpg" or ".jpeg" or ".tga" or ".bmp" or ".tif" or ".tiff" or ".webp" => PackFileKind.Texture,
            ".anim" when InFolder("skeletons") || InFolder("tech") => PackFileKind.Skeleton,
            ".bone_inv_trans_mats" => PackFileKind.Skeleton,
            ".meta" when name.EndsWith(".snd.meta", ignoreCase) => PackFileKind.Audio,
            ".anim" or ".animpack" or ".meta" or ".anim_fragment" or ".anim_fragment_battle" => PackFileKind.Animation,
            ".material" => PackFileKind.Material,
            ".wem" or ".bnk" or ".wav" or ".ogg" or ".mp3" or ".flac" or ".mproj" => PackFileKind.Audio,
            ".dat" when name.Equals("battle_music.dat", ignoreCase) || name.Equals("campaign_music.dat", ignoreCase) => PackFileKind.Audio,
            ".csc" or ".bmd" => PackFileKind.Scene,
            ".bin" when BmdFileNames.IsBmd(name) => PackFileKind.Scene,
            ".bin" when InFolder("animations") && InFolder("database") => PackFileKind.Animation,
            ".xml" when name.EndsWith(".anm.meta.xml", ignoreCase) => PackFileKind.Animation,
            ".xml" when name.EndsWith(".bnk.xml", ignoreCase) => PackFileKind.Audio,
            ".xml" when name.EndsWith(".bmd.xml", ignoreCase) => PackFileKind.Scene,
            ".xml" or ".json" or ".lua" => PackFileKind.Code,
            _ => PackFileKind.Other,
        };
    }
}

// The header stays full width. Only its contents are indented.
public sealed class PackGuides : FrameworkElement
{
    private const int Step = 16;
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(nameof(LineBrush),
        typeof(Brush), typeof(PackGuides), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? LineBrush
    {
        get => (Brush?)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public PackGuides() => DataContextChanged += (_, _) => InvalidateMeasure();

    protected override Size MeasureOverride(Size availableSize)
    {
        var depth = 0;
        for (var parent = (DataContext as TreeNode)?.Parent; parent != null; parent = parent.Parent)
            depth++;
        return new Size(depth * Step, 0);
    }

    protected override void OnRender(DrawingContext context)
    {
        for (var x = Step / 2; x < ActualWidth; x += Step)
            context.DrawRectangle(LineBrush, null, new Rect(x, -1, 1, ActualHeight + 2));
    }
}

// Let WPF measure the real font (including fallback glyphs and DPI rounding).
// Only shortened names need to be split into grapheme clusters.
public sealed class PackName : Decorator
{
    public static readonly DependencyProperty FileNameProperty = DependencyProperty.Register(nameof(FileName),
        typeof(string), typeof(PackName), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure));

    public string FileName
    {
        get => (string)GetValue(FileNameProperty);
        set => SetValue(FileNameProperty, value);
    }

    public PackName() => Child = new TextBlock { TextWrapping = TextWrapping.NoWrap };

    protected override Size MeasureOverride(Size constraint)
    {
        var label = (TextBlock)Child;
        var full = FileName ?? string.Empty;
        var unconstrained = new Size(double.PositiveInfinity, constraint.Height);
        bool Fits(string value)
        {
            label.Text = value;
            label.Measure(unconstrained);
            return label.DesiredSize.Width <= constraint.Width;
        }

        if (!Fits(full) && full.Length > 0)
        {
            var indices = StringInfo.ParseCombiningCharacters(full);
            var dot = full.LastIndexOf('.');
            var extension = dot > 0 ? indices.Length - Array.BinarySearch(indices, dot) : 0;
            var low = 0;
            var high = indices.Length - 1;
            string Shorten(int count)
            {
                if (count == 0)
                    return "…";
                var tail = Math.Min(count, extension + Math.Max(0, count - extension) / 3);
                if (tail == 0)
                    return full[..indices[count]] + "…";
                return full[..indices[count - tail]] + "…" + full[indices[^tail]..];
            }
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                if (Fits(Shorten(mid))) low = mid;
                else high = mid - 1;
            }
            Fits(Shorten(low));
        }
        return new Size(Math.Min(label.DesiredSize.Width, constraint.Width), label.DesiredSize.Height);
    }
}
