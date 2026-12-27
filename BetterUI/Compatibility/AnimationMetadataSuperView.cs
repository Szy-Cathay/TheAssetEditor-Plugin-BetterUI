using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace Editors.Appearance.Compatibility;

internal sealed partial class AnimationMetadataStyles
{
    private void DescribeTag(TextBlock title, TextBlock description)
    {
        edits.Bind(title, TextBlock.TextProperty, new Binding("SelectedTag.DisplayName"));
        edits.Set(title, TextBlock.FontWeightProperty, FontWeights.Normal);
        edits.Set(title, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        edits.Bind(title, FrameworkElement.ToolTipProperty, new Binding("SelectedTag.DisplayName"));
        var style = new Style(typeof(TextBlock), description.Style);
        foreach (var value in new[] { null, "", "Missing" })
        {
            var empty = new DataTrigger { Binding = new Binding("SelectedTag.Description"), Value = value };
            empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            style.Triggers.Add(empty);
        }
        edits.Set(description, FrameworkElement.StyleProperty, style);
        edits.Set(description, TextBlock.FontWeightProperty, FontWeights.Normal);
        edits.Set(description, FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 0));
        edits.Set(description, FrameworkElement.MaxHeightProperty, 36d);
        edits.Set(description, TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        edits.Bind(description, FrameworkElement.ToolTipProperty, new Binding("SelectedTag.Description"));
        edits.Resource(description, TextBlock.ForegroundProperty, "Appearance.Muted");
    }

    private void FieldCaption(LayoutEdits layout, Label label)
    {
        var translated = new Binding("FieldName") { Converter = FieldLabel.Instance, ConverterParameter = superView, Mode = BindingMode.OneWay };
        if (label.Content is TextBlock caption)
            layout.Rebind(caption, TextBlock.TextProperty, translated);
        else
            layout.Rebind(label, ContentControl.ContentProperty, translated);
        layout.Bind(label, FrameworkElement.ToolTipProperty, new Binding("FieldName"));
    }

    private sealed class FieldLabel : IValueConverter
    {
        public static readonly FieldLabel Instance = new();
        private static readonly HashSet<string> Known =
        [
            "Version", "StartTime", "EndTime", "Filter", "Id",
            "VfxName", "EffectType", "Tracking", "TerrainMutable", "DistanceCulled",
            "ScalesWithParent", "Position", "Orientation", "NodeIndex", "Scale",
            "BlendInTime", "BlendOutTime", "BoneId", "BoneIndex", "ModelName",
            "AnimationName", "Weight", "Value", "Animation", "ReferenceAnimation",
            "AttachMethod", "Additive", "Stretch", "TorsoWeight", "NeckWeight",
            "LeftArmWeight", "RightArmWeight", "LegsWeight", "GenericWeight", "WeaponPose",
            "HandPoseId",
        ];

        private static readonly HashSet<string> Standalone =
        [
            "AngleForCone", "AnimationSpeedScale", "AnimationString", "AoeShape", "BlendMethod",
            "BonePosition", "CaString", "DesiredAlpha", "Direction", "EffectEndTime",
            "EffectStartTime", "EndPosition", "EndValue", "ExcludeStripped", "FacePoseId",
            "FbxString", "GenericBoneDepth", "GenericBoneIndex", "GroupSound", "ImpactMassInKg",
            "ImpactSpeed", "MaxTargetSize", "MetaData", "OverrideProp", "ParameterName",
            "PathToAnotherAnim", "PrimaryPersistent", "PropBoneId", "Rotation", "SoundEvent",
            "SourceNode", "Speed", "StartPosition", "StartValue", "StrengthAtEnd",
            "TargetNode", "VfxString", "WidthForCorridor",
        ];

        public object Convert(object value, Type type, object parameter, CultureInfo culture)
        {
            var key = (value as string ?? "").Replace(" ", "");
            if (parameter is false && (key == "Version" || Standalone.Contains(key)))
                return AnimationEditorStyles.Loc("Metadata" + key);
            return Known.Contains(key) ? AnimationEditorStyles.Loc("Super" + key) : value;
        }

        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => Binding.DoNothing;
    }

    // Check the decoded property type, never guess from a string such as "True".
    // Unknown AE versions simply retain their normal text field.
    private static PropertyInfo? Property(object? attribute) =>
        attribute?.GetType().GetField("_property", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.GetValue(attribute) as PropertyInfo;

    private Grid BooleanField(LayoutEdits layout, DockPanel row, TextBox original, Style field)
    {
        var slot = new Grid { Name = "AppearanceSuperBoolean" };
        layout.Add(row, slot, row.Children.Count);
        layout.Move(row, slot, original, 0);
        var check = new CheckBox
        {
            Template = theme.Template("CheckChrome"), FocusVisualStyle = theme.KeyboardFocusVisual,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            MinHeight = 24, FontWeight = FontWeights.Normal,
        };
        // Retain the original editor for invalid values. Always use AE's own
        // ValueAsString setter for validation, modification tracking and preview.
        var valid = new DataTrigger { Binding = new Binding("IsValid"), Value = true };
        valid.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        field.Triggers.Add(valid);
        check.SetBinding(UIElement.VisibilityProperty, new Binding("IsValid") { Converter = new BooleanToVisibilityConverter() });
        var style = new Style(typeof(CheckBox));
        var readOnly = new DataTrigger { Binding = new Binding("IsReadOnly"), Value = true };
        readOnly.Setters.Add(new Setter(UIElement.IsEnabledProperty, false));
        style.Triggers.Add(readOnly);
        check.Style = style;
        check.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,
            new Binding("FieldName") { Converter = FieldLabel.Instance, ConverterParameter = superView });
        check.SetBinding(ToggleButton.IsCheckedProperty, new Binding("ValueAsString")
        {
            Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, Converter = BooleanValue.Instance,
        });
        slot.Children.Add(check);
        return slot;
    }

    private sealed class BooleanValue : IValueConverter
    {
        public static readonly BooleanValue Instance = new();
        public object Convert(object value, Type type, object parameter, CultureInfo culture) =>
            bool.TryParse(value as string, out var flag) ? flag : false;

        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) =>
            value is bool flag ? flag.ToString() : Binding.DoNothing;
    }
}
