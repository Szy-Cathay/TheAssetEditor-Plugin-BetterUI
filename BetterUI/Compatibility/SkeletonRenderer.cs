using GameWorld.Core.Components;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.Components.Selection;
using GameWorld.Core.Rendering;
using GameWorld.Core.SceneNodes;
using GameWorld.Core.WpfWindow;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Serilog;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

// One instance per 3D viewport. Leave the scene graph, update loop and all
// input/gizmo components in place. Only the draw submission is decorated.
internal sealed class SkeletonRenderer(WpfGame game, SceneManager scene, RenderEngineComponent engine)
    : BaseComponent, IRenderItem, IRenderQueue, IDisposable
{
    // Keep selection distinct from the RGB axes and independent of UI accent colors.
    private static readonly Color SelectionColor = new(255, 240, 0);
    private const float EdgePadding = 2f; // one pixel of outline plus antialiasing

    private readonly record struct Joint(Vector3 Position, int Parent, float Scale, bool Selected);
    private readonly List<Joint> _joints = [];
    private readonly SelectionManager? _selection = game.GetComponent<SelectionManager>();
    private readonly HashSet<int> _selectedBones = [];
    private bool _handledScene;
    private bool _handledSelection;
    private bool _selectionInScene;
    private bool _failed;
    private VertexPositionColorTexture[] _vertices = [];
    private Vector4[] _clip = [];
    private int _count;
    private VertexPositionColor[] _axes = new VertexPositionColor[6];
    private int _axisCount;
    private BasicEffect? _axisEffect;
    private Effect? _effect;

    internal static void Attach(WpfGame game, LayoutEdits edits)
    {
        if (game.GetComponent<SceneManager>() is not { Visible: true } scene ||
            game.GetComponent<RenderEngineComponent>() is not { } engine ||
            game.GetComponent<SkeletonRenderer>() != null)
            return;

        var renderer = new SkeletonRenderer(game, scene, engine) { Enabled = false };
        renderer.DrawOrder = Math.Min(scene.DrawOrder, renderer._selection?.DrawOrder ?? scene.DrawOrder) - 1;
        var end = new EndSubmission(renderer) { Enabled = false, DrawOrder = engine.DrawOrder };
        edits.OnRestore(() =>
        {
            game.RemoveComponent(end);
            game.RemoveComponent(renderer);
            renderer.Dispose();
        });
        game.AddComponent(renderer);
        game.AddComponent(end);
    }

    private void LoadEffects()
    {
        try
        {
            using var stream = typeof(SkeletonRenderer).Assembly.GetManifestResourceStream("BetterUI.Skeleton.mgfxo")
                ?? throw new InvalidOperationException("Missing embedded skeleton shader.");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            _effect = new Effect(game.GraphicsDevice, bytes);
            _axisEffect = new BasicEffect(game.GraphicsDevice) { VertexColorEnabled = true };
        }
        catch (Exception error)
        {
            FallBack(error);
        }
    }

    // AE submits the scene and selection at order 0. Restore their draw flags before
    // the next update, including captures that skip all line and grid render items.
    private sealed class EndSubmission(SkeletonRenderer owner) : BaseComponent
    {
        public override void Draw(GameTime time) => owner.RestoreDrawFlags();
    }

    private void RestoreDrawFlags()
    {
        if (_handledScene) scene.Visible = true;
        if (_handledSelection) _selection!.Visible = true;
        _handledScene = _handledSelection = false;
    }

    private static bool HasSkeleton(ISceneNode node) =>
        node.IsVisible && (node is SkeletonNode { Skeleton.BoneCount: > 0 } || node.Children.Exists(HasSkeleton));

    public override void Draw(GameTime time)
    {
        if (_failed)
            return;

        var drawScene = scene.Visible && HasSkeleton(scene.RootNode);
        var selected = _selection is { Visible: true } ? _selection.GetState<BoneSelectionState>() : null;
        var mesh = selected?.RenderObject as Rmv2MeshNode;
        var selectedSkeleton = selected?.Skeleton;
        var frame = selectedSkeleton != null && selected is { SelectedBones.Count: > 0 }
            ? mesh?.AnimationPlayer?.GetCurrentAnimationFrame() : null;
        if (!drawScene && frame == null)
            return;

        if (_effect == null)
            LoadEffects();
        if (_effect == null)
            return;

        _joints.Clear();
        _axisCount = 0;
        _selectedBones.Clear();
        _selectionInScene = false;
        if (frame != null)
            _selectedBones.UnionWith(selected!.SelectedBones);
        if (drawScene)
        {
            Submit(scene.RootNode, Matrix.Identity, selected);
            _handledScene = true;
            scene.Visible = false;
        }

        // Keyframe selection draws red wire cubes separately from SkeletonNode.
        // With the skeleton hidden AE still shows just those selected markers.
        if (frame != null)
        {
            if (!_selectionInScene && selectedSkeleton is { } skeleton)
            {
                foreach (var index in _selectedBones)
                {
                    if ((uint)index >= skeleton.BoneCount || index >= frame.BoneTransforms.Count)
                        continue;
                    var matrix = frame.GetSkeletonAnimatedWorld(skeleton, index) * mesh!.RenderMatrix;
                    _joints.Add(new Joint(matrix.Translation, -1, 1.5f, true));
                }
            }
            _handledSelection = true;
            _selection!.Visible = false;
        }
        if (_joints.Count != 0)
            engine.AddRenderItem(RenderBuckedId.Grid, this);
    }

    // Match SceneManager's parent matrix and visibility rules. The normal queue
    // merges all lines, so route only SkeletonNode through our queue before that.
    private void Submit(ISceneNode parent, Matrix world, BoneSelectionState? selection)
    {
        if (!parent.IsVisible)
            return;
        foreach (var child in parent.Children)
        {
            if (!child.IsVisible)
                continue;
            if (child is SkeletonNode { Skeleton: { } skeleton } node)
            {
                var keyframeSelection = ReferenceEquals(selection?.Skeleton, skeleton);
                _selectionInScene |= keyframeSelection;
                var start = _joints.Count;
                var transform = Matrix.CreateScale(node.ScaleMult) * world;
                for (var index = 0; index < skeleton.BoneCount; ++index)
                {
                    var position = Vector3.Transform(skeleton.GetAnimatedWorldTranform(index).Translation, transform);
                    var ancestor = skeleton.GetParentBoneIndex(index);
                    var selected = node.SelectedBoneIndex == index || (keyframeSelection && _selectedBones.Contains(index));
                    var scale = node.SkeletonScale * (selected ? node.SelectedBoneScaleMult : 1);
                    _joints.Add(new Joint(position, ancestor < 0 ? -1 : start + ancestor, scale, selected));
                }
                node.Render(this, world);
            }
            else if (child is IDrawableItem drawable)
                drawable.Render(engine, world);
            Submit(child, world * child.ModelMatrix, selection);
        }
    }

    // AE still constructs the selected bone's oriented X/Y/Z axes. Discard
    // only its wire cubes and black parent segments, never another node's lines.
    void IRenderQueue.AddRenderLines(VertexPositionColor[] lines)
    {
        if (lines.Length == 24 || (lines.Length == 2 && lines[0].Color == Color.Black && lines[1].Color == Color.Black))
            return;
        // Paint AE's axis vertices after the dots, otherwise an axis pointing
        // nearly towards the camera can disappear into the selected joint.
        if (_axisCount + lines.Length > _axes.Length)
            Array.Resize(ref _axes, Math.Max(_axes.Length * 2, _axisCount + lines.Length));
        lines.CopyTo(_axes, _axisCount);
        _axisCount += lines.Length;
    }

    void IRenderQueue.AddRenderItem(RenderBuckedId id, IRenderItem item) => engine.AddRenderItem(id, item);

    void IRenderItem.Draw(GraphicsDevice device, CommonShaderParameters parameters, RenderingTechnique technique)
    {
        // The grid bucket respects DrawLines and runs after opaque geometry.
        if (technique != RenderingTechnique.Normal || _effect == null)
            return;

        var previous = (device.BlendState, device.DepthStencilState, device.RasterizerState);
        try
        {
            BuildBatch(parameters, device.Viewport);
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullNone;
            if (_count > 0)
            {
                _effect.CurrentTechnique.Passes[0].Apply();
                device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _count / 3);
            }
            if (_axisCount > 0 && _axisEffect != null)
            {
                _axisEffect.View = parameters.View;
                _axisEffect.Projection = parameters.Projection;
                _axisEffect.CurrentTechnique.Passes[0].Apply();
                device.DrawUserPrimitives(PrimitiveType.LineList, _axes, 0, _axisCount / 2);
            }
        }
        catch (Exception error)
        {
            FallBack(error);
        }
        finally
        {
            (device.BlendState, device.DepthStencilState, device.RasterizerState) = previous;
        }
    }

    private void BuildBatch(CommonShaderParameters parameters, Viewport viewport)
    {
        var size = new Vector2(viewport.Width, viewport.Height) * 0.5f;
        var projection = parameters.View * parameters.Projection;
        if (_clip.Length < _joints.Count)
        {
            _clip = new Vector4[Math.Max(128, _joints.Count * 2)];
            _vertices = new VertexPositionColorTexture[_clip.Length * 12];
        }
        _count = 0;
        for (var i = 0; i < _joints.Count; i++)
            _clip[i] = Vector4.Transform(_joints[i].Position, projection);

        // Selected segments last, then solid joints. All still depth-test against the model.
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < _joints.Count; i++)
            {
                var joint = _joints[i];
                if (joint.Selected != (pass == 1) || joint.Parent < 0)
                    continue;
                Link(_clip[i], _clip[joint.Parent], size, joint.Selected ? SelectionColor : Color.Black,
                    joint.Selected ? 1.25f : 0.875f);
            }
        }

        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < _joints.Count; i++)
            {
                var joint = _joints[i];
                var point = _clip[i];
                if (joint.Selected != (pass == 1) || point.Z < 0 || point.Z > point.W || point.W < 1e-6f)
                    continue;
                var radius = Math.Clamp(0.016f * size.Y * Math.Abs(parameters.Projection.M22) / point.W, 2.1f, 3.5f);
                radius = Math.Clamp(radius * joint.Scale, 1.5f, 7f);
                var center = Ndc(point);
                var edge = radius + EdgePadding;
                var dx = new Vector3(edge / size.X, 0, 0);
                var dy = new Vector3(0, edge / size.Y, 0);
                Quad(center - dx, center + dx, dy, edge, edge, Ink(joint.Selected ? SelectionColor : Color.Black, radius));
            }
        }
    }

    private void Link(Vector4 a, Vector4 b, Vector2 size, Color color, float radius)
    {
        // Clip against the near plane before dividing by w to avoid inverted
        // or screen-spanning strokes when the camera travels through a joint.
        if (a.Z < 0 && b.Z < 0)
            return;
        if (a.Z < 0)
            a = Vector4.Lerp(a, b, a.Z / (a.Z - b.Z));
        else if (b.Z < 0)
            b = Vector4.Lerp(b, a, b.Z / (b.Z - a.Z));
        if (a.W < 1e-6f || b.W < 1e-6f)
            return;

        var start = Ndc(a);
        var end = Ndc(b);
        var delta = new Vector2(end.X - start.X, end.Y - start.Y) * size;
        var length = delta.Length();
        if (length < 0.01f)
            return;
        var edge = radius + EdgePadding;
        var offset = new Vector2(-delta.Y, delta.X) * (edge / length) / size;
        Quad(start, end, new Vector3(offset, 0), 0, edge, Ink(color, radius));
    }

    private static Vector3 Ndc(Vector4 point) => new Vector3(point.X, point.Y, point.Z) / point.W;

    private static Color Ink(Color color, float radius)
    {
        color.A = (byte)MathF.Round(radius * 16);
        return color;
    }

    private void Quad(Vector3 from, Vector3 to, Vector3 normal, float x, float y, Color color)
    {
        _vertices[_count++] = new(from - normal, color, new Vector2(-x, -y));
        _vertices[_count++] = new(from + normal, color, new Vector2(-x, y));
        _vertices[_count++] = new(to + normal, color, new Vector2(x, y));
        _vertices[_count] = _vertices[_count - 3];
        _vertices[_count + 1] = _vertices[_count - 1];
        _vertices[_count + 2] = new(to - normal, color, new Vector2(x, -y));
        _count += 3;
    }

    private void FallBack(Exception error)
    {
        _failed = true;
        Dispose();
        Logging.Create<SkeletonRenderer>().Here().Warning(error, "Restoring native skeleton rendering");
    }

    public void Dispose()
    {
        RestoreDrawFlags();
        _axisEffect?.Dispose();
        _axisEffect = null;
        _effect?.Dispose();
        _effect = null;
        _joints.Clear();
    }
}
