using System.IO;
using System.Reflection;
using System.Windows.Controls;
using GameWorld.Core.Animation;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Grid;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.Components.Selection;
using GameWorld.Core.SceneNodes;
using GameWorld.Core.WpfWindow;
using Microsoft.Xna.Framework;
using Shared.GameFormats.Animation;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private GameSkeleton SampleSkeleton() => new(AnimationFile.Create(_fixtures.SkeletonSample), new AnimationPlayer());

    private void CheckPreviewSkeleton(WpfGame game)
    {
        var root = game.GetComponent<SceneManager>().RootNode;
        var node = root.AddObject(new SkeletonNode(null));
        CaptureSurface.Pump();
        node.Skeleton = SampleSkeleton();
        var camera = game.GetComponent<ArcBallCamera>();
        camera.LookAt = new Vector3(0, 1.1f, 0);
        camera.Zoom = 5.5f;
        CaptureSurface.Pump();
        CheckSharedSkeleton(game, "Standalone");
        root.RemoveObject(node);
        CaptureSurface.Pump();
        CheckBoneRendererScope(game, true);
    }

    private void CheckSharedSkeleton(UserControl host, string id) =>
        CheckSharedSkeleton(CaptureSurface.Elements(host).OfType<WpfGame>().Single(), id);

    // Freeze one pose in the isolated host. Compare actual scene pixels, not just component registration.
    private void CheckSharedSkeleton(WpfGame game, string id)
    {
        CheckBoneRendererScope(game, true);
        var scene = game.GetComponent<SceneManager>();
        var selection = game.GetComponent<SelectionManager>();
        var engine = game.GetComponent<RenderEngineComponent>();
        var grid = game.GetComponent<GridComponent>();
        var skeletons = scene.GetEnumeratorConditional(n => n is SkeletonNode).OfType<SkeletonNode>().ToArray();
        var meshes = scene.GetEnumeratorConditional(n => n is Rmv2MeshNode).OfType<Rmv2MeshNode>().ToArray();
        var restore = skeletons.Select(n => (n, n.Skeleton, n.IsVisible, n.SelectedBoneIndex, n.ShowSelectedBoneAxes)).ToArray();
        var visible = meshes.Select(m => m.IsVisible).ToArray();
        var gridVisible = grid.ShowGrid;
        var draw = typeof(WpfGame).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<GameTime>>(game);
        var time = new GameTime();
        var previous = game.GraphicsDevice.GetRenderTargets();
        var folder = Path.Combine(output, "bones");
        Directory.CreateDirectory(folder);
        var state = selection?.GetState<BoneSelectionState>();
        var initial = state?.SelectedBones;
        try
        {
            if (id == "Kitbash" && skeletons.Length > 0)
                skeletons[0].Skeleton ??= SampleSkeleton();
            var loaded = skeletons.Where(n => n.Skeleton?.BoneCount > 0).ToArray();
            if (loaded.Length < (id == "AnimationRetarget_Editor" ? 2 : 1))
                throw new InvalidOperationException(id + " did not load the test skeletons.");
            game.GraphicsDevice.SetRenderTarget(CaptureSurface.SceneTarget(game));
            grid.ShowGrid = false;
            foreach (var m in meshes) m.IsVisible = false;
            foreach (var n in loaded)
            {
                n.IsVisible = true;
                n.SelectedBoneIndex = null;
                n.ShowSelectedBoneAxes = false;
            }
            if (state != null) state.SelectedBones = [];
            var node = loaded.FirstOrDefault(n => n.Skeleton == state?.Skeleton) ?? loaded[0];
            var index = node.Skeleton!.BoneNames.IndexOf("spine_1");
            var plain = Pixels();
            node.SelectedBoneIndex = index;
            var selected = Pixels(id);
            node.IsVisible = false;
            var hidden = Pixels();
            Console.WriteLine($"BONES {id} count={loaded.Length} black={plain.Count(p => p == Color.Black)} yellow={selected.Count(Yellow)} hidden={hidden.Count(Yellow)}");
            if (index < 0 || plain.Count(p => p == Color.Black) < 100 || selected.Count(Yellow) < 10 ||
                plain.Any(Yellow) || hidden.Any(Yellow) || (loaded.Length > 1 && !hidden.Contains(Color.Black)))
                throw new InvalidOperationException(id + " skeleton highlight, visibility or isolation failed.");

            if (id == "AnimationKeyFrame_Editor")
            {
                if (state == null || state.Skeleton != node.Skeleton)
                    throw new InvalidOperationException("No native keyframe bone selection.");
                node.SelectedBoneIndex = null;
                node.IsVisible = true;
                state.SelectedBones = [index, 0];
                var multi = Pixels("Keyframe-multi");
                node.IsVisible = false;
                var markers = Pixels("Keyframe-hidden");
                if (multi.Count(Yellow) <= selected.Count(Yellow) || multi.Contains(Color.Red) ||
                    markers.Count(Yellow) < 10 || markers.Contains(Color.Red) || !state.SelectedBones.SequenceEqual([index, 0]))
                    throw new InvalidOperationException("Keyframe multi-selection was lost or native cubes were drawn twice.");
            }
        }
        finally
        {
            game.GraphicsDevice.SetRenderTargets(previous);
            if (state != null) state.SelectedBones = initial!;
            foreach (var (n, skeleton, show, index, axes) in restore)
                (n.Skeleton, n.IsVisible, n.SelectedBoneIndex, n.ShowSelectedBoneAxes) = (skeleton, show, index, axes);
            for (var i = 0; i < meshes.Length; ++i) meshes[i].IsVisible = visible[i];
            grid.ShowGrid = gridVisible;
        }

        static bool Yellow(Color p) => p.R > 220 && p.G > 205 && p.B < 10;
        Color[] Pixels(string? name = null)
        {
            engine.Update(time);
            draw(time);
            if (!scene.Visible || selection is { Visible: false })
                throw new InvalidOperationException(id + " draw flags were not restored.");
            return ReadBoneFrame(game, engine, name == null ? null : Path.Combine(folder, name + ".png"));
        }
    }
}
