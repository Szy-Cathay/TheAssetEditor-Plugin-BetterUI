using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using Editors.Shared.Core.Common.BaseControl;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Grid;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xna.Framework;
using Shared.Core.Settings;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static BaseComponent? BoneRenderer(WpfGame game) => game.Components.OfType<BaseComponent>()
        .SingleOrDefault(c => c.GetType().FullName == "Editors.Appearance.Compatibility.SkeletonRenderer");

    private static void CheckBoneRendererScope(UserControl host, bool expected)
    {
        CheckBoneRendererScope(CaptureSurface.Elements(host).OfType<WpfGame>().Single(), expected);
    }

    private static void CheckBoneRendererScope(WpfGame game, bool expected)
    {
        var renderer = BoneRenderer(game);
        if (game.GetComponent<SceneManager>() is { Visible: false } ||
            (expected ? renderer is not { Isinitialized: true, Visible: true } : renderer != null))
            throw new InvalidOperationException("Skeleton renderer active in wrong editor or native drawing not restored.");
    }

    // Use the actual AE selection, camera and mesh. Only the in-memory fixture is changed.
    private void CheckSkeletonDrawing(UserControl host, EditorHostBase model)
    {
        CheckBoneRendererScope(host, true);
        var game = CaptureSurface.Elements(host).OfType<WpfGame>().Single();
        var renderer = BoneRenderer(game)!;
        var scene = game.GetComponent<SceneManager>();
        var data = model.SceneObjects[0].Data;
        var node = data.SkeletonSceneNode;
        var tree = Named<Border>(host, "AppearanceSkeletonTree");
        var bone = CaptureSurface.Elements(tree).OfType<TreeViewItem>().First(t =>
            t.DataContext.GetType().GetProperty("BoneIndex")?.GetValue(t.DataContext) is int index &&
            data.Skeleton.BoneNames[index] == "spine_1");
        bone.SetCurrentValue(TreeViewItem.IsSelectedProperty, true);
        CaptureSurface.Pump();
        if (node.SelectedBoneIndex is not int selected || data.Skeleton.BoneNames[selected] != "spine_1")
            throw new InvalidOperationException("Native tree did not select the test bone.");
        var tools = CaptureSurface.Elements(Named<Expander>(host, "AppearanceSelectedBone")).OfType<RadioButton>().ToArray();
        foreach (var (index, property) in new[] { (1, "IsMoveTool"), (2, "IsRotateTool"), (0, "IsSelectTool") })
        {
            tools[index].SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            CaptureSurface.Pump();
            if (model.GetType().GetProperty(property)?.GetValue(model) is not true || node.SelectedBoneIndex != selected)
                throw new InvalidOperationException("Lost tool or bone selection in " + property);
        }
        _fixtures.LoadSkeletonReference(model);
        data.ShowMesh.Value = true;
        CaptureSurface.Pump();
        var mesh = data.ModelNode;
        var grid = game.GetComponent<GridComponent>();
        var engine = game.GetComponent<RenderEngineComponent>();
        var camera = game.GetComponent<ArcBallCamera>();
        var state = camera.CaptureNavigationState();
        var draw = typeof(WpfGame).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<GameTime>>(game);
        var time = new GameTime();
        var target = CaptureSurface.SceneTarget(game);
        var previous = game.GraphicsDevice.GetRenderTargets();
        var restore = (grid.ShowGrid, node.ShowSelectedBoneAxes, mesh.IsVisible, node.IsVisible);
        var folder = Path.Combine(output, "bones");
        Directory.CreateDirectory(folder);
        try
        {
            game.GraphicsDevice.SetRenderTarget(target);
            mesh.IsVisible = false;
            grid.ShowGrid = false;
            node.ShowSelectedBoneAxes = false;
            node.IsVisible = false;
            var clear = Pixels();
            node.IsVisible = true;
            Select(false);
            var native = Pixels("native");
            Select(true);
            var smooth = Pixels("selected");
            var black = smooth.Count(p => p == Color.Black);
            var edge = smooth.Count(p => p.A is > 10 and < 245);
            var yellow = smooth.Count(Highlighted);
            Console.WriteLine($"BONES {target.Width}x{target.Height} black={black} edge={edge} yellow={yellow}");
            if (clear.Any(p => p.A != 0) || !native.Contains(Color.Black) || black < 100 || edge < 100 || yellow < 30)
                throw new InvalidOperationException("Hidden bones, black skeleton, AA or selection contrast failed.");

            node.SelectedBoneIndex = null;
            var unselected = Pixels("unselected");
            if (!unselected.Contains(Color.Black) || unselected.Any(p => p.R != 0 || p.G != 0 || p.B != 0))
                throw new InvalidOperationException("Unselected links and joints must be black.");
            node.SelectedBoneIndex = data.Skeleton.GetParentBoneIndex(selected);
            var parent = Pixels("parent");
            node.SelectedBoneIndex = selected;
            if (!parent.Any(Highlighted) || !smooth.Where((p, i) => Highlighted(p) && !Highlighted(parent[i])).Any())
                throw new InvalidOperationException("Highlight did not follow the selected bone.");

            mesh.IsVisible = true;
            node.IsVisible = false;
            var meshOnly = Pixels("model");
            node.IsVisible = true;
            var combined = Pixels("combined");
            var occluded = 0;
            for (var i = 0; i < combined.Length; i++)
                if (meshOnly[i].A == 255 && smooth[i].A > 100 && combined[i] == meshOnly[i])
                    occluded++;
            Console.WriteLine($"BONES hidden behind opaque mesh={occluded}");
            if (occluded < 30)
                throw new InvalidOperationException("No depth occlusion measured.");
            mesh.IsVisible = false;

            node.ShowSelectedBoneAxes = true;
            Select(false);
            var before = Pixels("native-axes");
            Select(true);
            var axes = Pixels("axes");
            foreach (var samplePixels in new[] { before, axes })
                Console.WriteLine($"BONES X={samplePixels.Max(p => p.R - p.G)} Y={samplePixels.Max(p => p.G - p.R)} Z={samplePixels.Max(p => p.B - p.G)}");
            if (axes.Count(Highlighted) < 12)
                throw new InvalidOperationException("Selected bone disappeared behind its axes.");
            foreach (var color in new[] { Color.Red, Color.Lime, Color.Blue })
                if (!axes.Contains(color) || smooth.Contains(color))
                    throw new InvalidOperationException("Missing or unexpected selected bone axis " + color);
            camera.Zoom = 2.9f;
            Pixels("close");
            camera.Zoom = 14;
            Pixels("far");
            camera.TryApplyNavigationState(state);
            var sample = new Color[1];
            var timing = new List<string> { "shader,msPerFrame" };
            for (var trial = 0; trial < 7; trial++)
                for (var pass = 0; pass < 2; pass++)
                {
                    var smoothPass = (trial + pass) % 2 == 1;
                    Select(smoothPass);
                    Frame();
                    Fence();
                    var start = Stopwatch.GetTimestamp();
                    for (var i = 0; i < 12; i++) Frame();
                    Fence();
                    var ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 12;
                    if (trial > 0) timing.Add(FormattableString.Invariant($"{(smoothPass ? "smooth" : "native")},{ms:F5}"));
                }
            File.WriteAllLines(Path.Combine(folder, "timing.csv"), timing);
            void Fence() => engine.LastFrame!.GetData(0, new Rectangle(0, 0, 1, 1), sample, 0, 1);
        }
        finally
        {
            (grid.ShowGrid, node.ShowSelectedBoneAxes, mesh.IsVisible, node.IsVisible) = restore;
            camera.TryApplyNavigationState(state);
            Select(true);
            game.GraphicsDevice.SetRenderTargets(previous);
            CaptureSurface.Pump();
        }

        // Reapply each accent to the same live viewport in the isolated test host.
        var settings = _services.GetRequiredService<ApplicationSettingsService>().GetPluginSettings("better-ui", _settingsType);
        var accent = _settingsType.GetProperty("Accent")!;
        var initial = accent.GetValue(settings);
        try
        {
            grid.ShowGrid = mesh.IsVisible = node.ShowSelectedBoneAxes = false;
            foreach (var name in new[] { "Amber", "Coral", "Teal", "Violet", "Blue" })
            {
                accent.SetValue(settings, Enum.Parse(accent.PropertyType, name));
                ApplyTheme();
                game.GraphicsDevice.SetRenderTarget(target);
                var pixels = Pixels(name);
                game.GraphicsDevice.SetRenderTargets(previous);
                if (!pixels.Contains(Color.Black) || pixels.Count(Highlighted) < 30 || node.SelectedBoneIndex != selected)
                    throw new InvalidOperationException("Missing joint or selection after changing accent to " + name);
            }
        }
        finally
        {
            game.GraphicsDevice.SetRenderTargets(previous);
            (grid.ShowGrid, node.ShowSelectedBoneAxes, mesh.IsVisible, node.IsVisible) = restore;
            accent.SetValue(settings, initial);
            ApplyTheme();
        }

        static bool Highlighted(Color p) => p.R > 220 && p.G > 205 && p.B < 10;

        void ApplyTheme()
        {
            _theme.GetType().GetMethod("Apply")!.Invoke(_theme, [settings]);
            CaptureSurface.Pump();
            DemandActiveTheme();
            CheckBoneRendererScope(host, true);
        }
        void Select(bool enhanced)
        {
            renderer.Visible = enhanced;
            if (!scene.Visible)
                throw new InvalidOperationException("Scene submission did not restore the native draw flag.");
        }
        void Frame()
        {
            engine.Update(time);
            draw(time);
        }
        Color[] Pixels(string? name = null)
        {
            Frame();
            return ReadBoneFrame(game, engine, name == null ? null : Path.Combine(folder, name + ".png"));
        }
    }

    private static Color[] ReadBoneFrame(WpfGame game, RenderEngineComponent engine, string? file)
    {
        var target = CaptureSurface.SceneTarget(game);
        var pixels = new Color[target.Width * target.Height];
        engine.LastFrame!.GetData(pixels);
        if (file != null)
        {
            game.GraphicsDevice.SetRenderTarget(engine.LastFrame);
            var surface = new uint[pixels.Length];
            target.GetData(surface);
            game.GraphicsDevice.SetRenderTarget(target);
            var bitmap = BitmapSource.Create(target.Width, target.Height, 96, 96,
                System.Windows.Media.PixelFormats.Bgr32, null, surface, target.Width * 4);
            CaptureSurface.WritePng(bitmap, file);
        }
        return pixels;
    }
}
