using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.Rendering;
using GameWorld.Core.Rendering.RenderItems;
using GameWorld.Core.WpfWindow;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Serilog;
using Shared.CoreLog;
using Color = Microsoft.Xna.Framework.Color;
using Matrix = Microsoft.Xna.Framework.Matrix;
using Panel = System.Windows.Controls.Panel;

namespace Editors.Appearance.Compatibility;

// AE calculates the offsets in the same Draw call that queues its three
// wire circles and captions. Keep that call, including the original offsets.
internal sealed class RetargetMarkers(WpfGame game, Grid sidebar, BaseComponent original, RenderEngineComponent engine,
    List<VertexPositionColor> lines, List<IRenderItem> fonts) : BaseComponent, IRenderItem, IDisposable
{
    private const int CircleVertices = 42;
    private static readonly Color[] NativeColors = [Color.Red, Color.Green, Color.Blue];
    private static readonly Color[] Colors = [new(246, 123, 113), new(82, 203, 151), new(115, 169, 255)];
    private static readonly string[] Roles = ["Source", "Generated", "Target"];

    internal static Border Dot(string role)
    {
        var color = Colors[Array.IndexOf(Roles, role)];
        return new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(color.R, color.G, color.B)),
            Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 6, 0),
        };
    }
    private readonly VertexPositionColorTexture[] _quads = new VertexPositionColorTexture[18];
    private readonly Vector3[] _centers = new Vector3[3];
    private readonly Border[] _labels = new Border[3];
    private readonly Canvas _canvas = new() { Name = "AppearanceRetargetMarkers", IsHitTestVisible = false, ClipToBounds = true };
    private float _radius;
    private Effect? _effect;
    private bool _active;
    private LabelPass? _labelPass;

    internal static void Attach(Grid grid, WpfGame game, Grid sidebar, LayoutEdits edits)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var type = typeof(RenderEngineComponent);
        var original = game.Components.OfType<BaseComponent>().FirstOrDefault(c => c.GetType().FullName ==
            "Editors.AnimatioReTarget.Editor.Settings.AnimationReTargetRenderingComponent");
        if (original is not { Visible: true } || game.GetComponent<RenderEngineComponent>() is not { } engine ||
            type.GetField("_renderLines", flags)?.GetValue(engine) is not List<VertexPositionColor> lines ||
            type.GetField("_renderItems", flags)?.GetValue(engine) is not Dictionary<RenderBuckedId, List<IRenderItem>> items ||
            !items.TryGetValue(RenderBuckedId.Font, out var fonts))
            return;

        var renderer = new RetargetMarkers(game, sidebar, original, engine, lines, fonts)
        {
            Enabled = false, DrawOrder = original.DrawOrder - 2,
        };
        var canvas = renderer._canvas;
        Grid.SetRow(canvas, 2);
        Grid.SetRowSpan(canvas, grid.RowDefinitions.Count - 2);
        Grid.SetColumnSpan(canvas, grid.ColumnDefinitions.Count);
        Panel.SetZIndex(canvas, -1);
        // Above the viewport, under the existing floating panels.
        edits.Add(grid, canvas, grid.Children.Count);
        for (var i = 0; i < Roles.Length; i++)
        {
            var dot = Dot(Roles[i]);
            var label = new TextBlock
            {
                Text = AnimationEditorStyles.Loc("Retarget" + Roles[i]), FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "Appearance.Text");
            var tag = renderer._labels[i] = new Border
            {
                Name = "AppearanceRetarget" + Roles[i], CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 3, 8, 3), Visibility = Visibility.Hidden,
                BorderThickness = new Thickness(1),
                Child = new DockPanel { Children = { dot, label } },
            };
            tag.SetResourceReference(Border.BackgroundProperty, "Appearance.Surface.Panel");
            tag.SetResourceReference(Border.BorderBrushProperty, "Appearance.Border");
            canvas.Children.Add(tag);
        }
        edits.OnRestore(() =>
        {
            game.RemoveComponent(renderer);
            renderer.Dispose();
        });
        game.AddComponent(renderer);
    }

    protected override void LoadContent()
    {
        try
        {
            using var stream = typeof(GroundGrid).Assembly.GetManifestResourceStream("BetterUI.GroundGrid.mgfxo")!;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            _effect = new Effect(game.GraphicsDevice, bytes);
            _effect.CurrentTechnique = _effect.Techniques["Retarget"];
            _active = true;
            original.Visible = false;
        }
        catch (Exception error) { FallBack(error); }
    }

    public override void Draw(GameTime time)
    {
        if (!_active) return;
        var start = lines.Count;
        var firstFont = fonts.Count;
        original.Draw(time);

        // Only replace what this invocation appended, never other tools' lines
        // or captions. A host with a different layout keeps its native guides.
        if (lines.Count - start != 3 * CircleVertices || fonts.Count - firstFont != 3 ||
            !ReadCircles(start, firstFont))
        {
            FallBack(new InvalidOperationException("Unexpected retarget markers."));
            return;
        }
        lines.RemoveRange(start, 3 * CircleVertices);
        fonts.RemoveRange(firstFont, 3);
        engine.AddRenderItem(RenderBuckedId.Grid, this);
        engine.AddRenderItem(RenderBuckedId.Font, _labelPass ??= new LabelPass(this));
    }

    private bool ReadCircles(int start, int firstFont)
    {
        for (var i = 0; i < 3; i++)
        {
            var index = start + i * CircleVertices;
            if (fonts[firstFont + i] is not WorldTextRenderItem || lines[index].Color != NativeColors[i])
                return false;
            // The first vertex and the one ten segments later are opposite.
            var a = lines[index].Position;
            var b = lines[index + 20].Position;
            var center = _centers[i] = (a + b) * 0.5f;
            _radius = Vector3.Distance(a, b) * 0.5f;
            if (!float.IsFinite(_radius) || _radius <= 0) return false;
            var slot = i * 6;
            var tint = Colors[i];
            const float edge = 1.20f;
            var r = edge * _radius;
            _quads[slot] = new(center + new Vector3(-r, 0, -r), tint, new(-edge, -edge));
            _quads[slot + 1] = new(center + new Vector3(r, 0, -r), tint, new(edge, -edge));
            _quads[slot + 2] = new(center + new Vector3(-r, 0, r), tint, new(-edge, edge));
            _quads[slot + 3] = _quads[slot + 2];
            _quads[slot + 4] = _quads[slot + 1];
            _quads[slot + 5] = new(center + new Vector3(r, 0, r), tint, new(edge, edge));
        }
        return true;
    }

    void IRenderItem.Draw(GraphicsDevice device, CommonShaderParameters parameters, RenderingTechnique technique)
    {
        if (technique != RenderingTechnique.Normal || _effect == null) return;
        var previous = (device.BlendState, device.DepthStencilState, device.RasterizerState);
        try
        {
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.Parameters["View"].SetValue(parameters.View);
            _effect.Parameters["Projection"].SetValue(parameters.Projection);
            _effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, _quads, 0, 6);
        }
        catch (Exception error) { FallBack(error); }
        finally { (device.BlendState, device.DepthStencilState, device.RasterizerState) = previous; }
    }

    // Project after the camera updates. Reuse the WPF labels;
    // unlike AE's bitmap font these also support Chinese without a font atlas.
    private sealed class LabelPass(RetargetMarkers owner) : IRenderItem
    {
        public void Draw(GraphicsDevice device, CommonShaderParameters parameters, RenderingTechnique technique) =>
            owner.PositionLabels(parameters.View * parameters.Projection);
    }

    private void PositionLabels(Matrix projection)
    {
        if (!_active) return;
        var w = _canvas.ActualWidth;
        var h = _canvas.ActualHeight;
        // Keep a partially obscured model's label on the visible side of the
        // panel. Do not move the camera or change AE's input coordinates.
        var right = sidebar.IsVisible ? w - sidebar.ActualWidth - sidebar.Margin.Right - 8 : w - 6;
        Span<Rect> placed = stackalloc Rect[3];
        for (var i = 0; i < 3; i++)
        {
            var tag = _labels[i];
            var point = Vector4.Transform(_centers[i], projection);
            if (point.W <= 0 || point.Z < 0 || point.Z > point.W || Math.Abs(point.X) > point.W || Math.Abs(point.Y) > point.W)
            {
                tag.Visibility = Visibility.Hidden;
                continue;
            }
            var x = (1 + point.X / point.W) * w / 2;
            var bottom = -point.Y / point.W;
            for (var step = 0; step < 16; step++)
            {
                var angle = step * MathF.Tau / 16;
                var edge = _centers[i] + new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) * _radius;
                var clip = Vector4.Transform(edge, projection);
                if (clip.W > 0) bottom = Math.Max(bottom, -clip.Y / clip.W);
            }
            var rect = new Rect(Math.Clamp(x - tag.ActualWidth / 2, 4, Math.Max(4, right - tag.ActualWidth)),
                Math.Min((1 + bottom) * h / 2 + 6, h - tag.ActualHeight - 4), tag.ActualWidth, tag.ActualHeight);
            for (var previous = i - 1; previous >= 0; previous--)
            {
                if (!placed[previous].IntersectsWith(rect)) continue;
                rect.Y = placed[previous].Y - rect.Height - 3;
                previous = i;
            }
            if (rect.Y < 0)
            {
                tag.Visibility = Visibility.Hidden;
                continue;
            }
            placed[i] = rect;
            tag.Visibility = Visibility.Visible;
            var left = Math.Round(rect.X);
            var top = Math.Round(rect.Y);
            if (Canvas.GetLeft(tag) != left) Canvas.SetLeft(tag, left);
            if (Canvas.GetTop(tag) != top) Canvas.SetTop(tag, top);
        }
    }

    private void FallBack(Exception error)
    {
        Dispose();
        Logging.Create<RetargetMarkers>().Here().Warning(error, "Restoring native retarget markers");
    }

    public void Dispose()
    {
        if (_active) original.Visible = true;
        _active = false;
        _canvas.Visibility = Visibility.Hidden;
        _effect?.Dispose();
        _effect = null;
    }
}
