using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Grid;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.WpfWindow;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Xna.Framework;

namespace Test.Appearance.Renderer;

internal sealed partial class RenderRun
{
    private static BaseComponent? SmoothGrid(WpfGame game) => game.Components.OfType<BaseComponent>()
        .SingleOrDefault(c => c.GetType().FullName == "Editors.Appearance.Compatibility.GroundGrid");

    private static void VerifyViewportGrids(IEnumerable<FrameworkElement> nodes, bool enabled, string? name = null)
    {
        foreach (var game in nodes.OfType<WpfGame>().Where(g => g.IsLoaded))
        {
            CheckBoneRendererScope(game, enabled && game.GetComponent<SceneManager>() != null &&
                game.GetComponent<RenderEngineComponent>() != null);
            var native = game.GetComponent<GridComponent>();
            var smooth = SmoothGrid(game);
            if (native == null || !enabled)
            {
                if (smooth != null || native is { Visible: false })
                    throw new InvalidOperationException("Unexpected plugin grid or native grid was not restored.");
            }
            else if (native.Visible || smooth is not { Isinitialized: true, Visible: true })
                throw new InvalidOperationException("Expected exactly one active ground shader in the 3D viewport.");

            if (name != null && game.IsVisible)
                Console.WriteLine($"VIEWPORT {name} grid={native != null} smooth={smooth != null} show={native?.ShowGrid}");
        }
    }

    private void VerifyStandaloneGrid()
    {
        using var scope = _services.CreateScope();
        var game = (WpfGame)scope.ServiceProvider.GetRequiredService<IWpfGame>();
        scope.ServiceProvider.GetRequiredService<IComponentInserter>().Execute();
        var native = game.GetComponent<GridComponent>();
        var color = new Vector3(0.14f, 0.44f, 0.32f);
        native.ShowGrid = false;
        native.GridColur = color;
        var window = new Window { Content = game };
        try
        {
            CaptureSurface.ShowOffscreen(window, 800, 520);
            VerifyViewportGrids([game], true, "Standalone");
            SetEnabled(false);
            VerifyViewportGrids([game], false);
            SetEnabled(true);
            VerifyViewportGrids([game], true);
            if (native.ShowGrid || native.GridColur != color)
                throw new InvalidOperationException("The preview's grid settings changed when toggling BetterUI.");
            native.ShowGrid = true;
            CaptureSurface.Pump();
            CheckScenePanels(window, "Standalone");
            CaptureSurface.Save(window, [game], Path.Combine(output, "ground", "standalone.png"));
            CheckPreviewSkeleton(game);
        }
        finally
        {
            window.Close();
            CaptureSurface.Pump();
        }
        if (SmoothGrid(game) != null || BoneRenderer(game) != null || !native.Visible)
            throw new InvalidOperationException("Closing the preview did not detach its renderers.");
    }

    private void VerifyGroundGrid(string theme, bool mesh)
    {
        var game = CaptureSurface.Elements(VisibleView("KitbasherView")).OfType<WpfGame>().Single();
        var native = game.GetComponent<GridComponent>();
        var grid = SmoothGrid(game);
        if (native.Visible || grid is not { Visible: true, Isinitialized: true })
            throw new InvalidOperationException("The Kitbash ground shader was not loaded or both grids are visible.");
        if (theme != "dark" || Environment.GetEnvironmentVariable("BETTERUI_QA_GRID") != "1")
            return;

        // Freeze simulation and draw both paths into the very same target with
        // the same camera. No WPF layout, window presentation or live user input.
        var camera = game.GetComponent<ArcBallCamera>();
        var state = camera.CaptureNavigationState();
        var engine = game.GetComponent<RenderEngineComponent>();
        var draw = typeof(WpfGame).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<GameTime>>(game);
        var time = new GameTime();
        var target = CaptureSurface.SceneTarget(game);
        var previous = game.GraphicsDevice.GetRenderTargets();
        var enabled = native.ShowGrid;
        var color = native.GridColur;
        var folder = Path.Combine(output, "ground");
        Directory.CreateDirectory(folder);
        try
        {
            game.GraphicsDevice.SetRenderTarget(target);
            var label = mesh ? "mesh" : "empty";
            native.ShowGrid = true;
            Select(false);
            Frame();
            Save(label + "-original");
            var original = Pixels();
            Select(true);
            Frame();
            Save(label + "-smooth");
            var smooth = Pixels();
            native.ShowGrid = false;
            Frame();
            if (mesh) Save("mesh-off");
            var clear = Pixels();
            Frame();
            var repeat = Pixels();
            native.ShowGrid = true;
            var interior = 0;
            var sceneNoise = 0;
            var gridDelta = 0;
            var originalDelta = 0;
            var changed = 0;
            for (var i = 0; i < clear.Length; i++)
            {
                if (smooth[i] != clear[i]) changed++;
                // Exclude the model silhouette and the thin, antialiased selection wireframe.
                if (clear[i].A != 255 || i < target.Width || i >= clear.Length - target.Width ||
                    i % target.Width == 0 || i % target.Width == target.Width - 1) continue;
                if (clear[i - 1].A != 255 || clear[i + 1].A != 255 ||
                    clear[i - target.Width].A != 255 || clear[i + target.Width].A != 255) continue;
                interior++;
                sceneNoise = Math.Max(sceneNoise, Difference(clear[i], repeat[i]));
                gridDelta = Math.Max(gridDelta, Difference(clear[i], smooth[i]));
                originalDelta = Math.Max(originalDelta, Difference(clear[i], original[i]));
            }
            Console.WriteLine($"GRID {label} {target.Width}x{target.Height}: {changed} changed, {interior} opaque interior pixels, max RGB delta off/off {sceneNoise}, off/native {originalDelta}, off/smooth {gridDelta}.");
            if (original.SequenceEqual(smooth))
                throw new InvalidOperationException("Both ground shaders produced identical pixels.");
            if (changed == 0 || mesh && interior == 0 || !mesh && clear.Any(pixel => pixel.A > 0))
                throw new InvalidOperationException("Grid visibility or geometry sample is invalid.");
            if (gridDelta > Math.Max(sceneNoise, originalDelta) + 2)
                throw new InvalidOperationException("Grid pixels visible inside the opaque mesh.");

            if (!mesh)
            {
                if (smooth.Any(c => c.R > c.A + 1 || c.G > c.A + 1 || c.B > c.A + 1) ||
                    !smooth.Any(c => c.R > c.B + 50) || !smooth.Any(c => c.B > c.R + 50))
                    throw new InvalidOperationException("Non-premultiplied grid edges or a missing ground axis.");
                native.GridColur = new Vector3(0.1f, 0.9f, 0.2f);
                Frame();
                if (!Pixels().Any(c => c.G > c.R + 15 && c.G > c.B + 15))
                    throw new InvalidOperationException("Custom grid color was ignored.");
                native.GridColur = color;
                camera.Pitch = -0.09f;
                camera.Zoom = 38;
                CapturePair("grazing");
                camera.CurrentProjectionType = ProjectionType.Orthographic;
                camera.Pitch = -1.56f;
                camera.OrthoSize = 42;
                CapturePair("ortho");
                camera.TryApplyNavigationState(state);
            }

            // Alternate order to reduce clock and warm-up bias. One forced
            // readback per batch fences GPU work; this is not interactive FPS.
            var sample = new Color[1];
            var timing = new List<string> { "shader,msPerFrame" };
            for (var pair = 0; pair <= 8; pair++)
                for (var pass = 0; pass < 2; pass++)
                {
                    var enhanced = (pair + pass) % 2 != 0;
                    Select(enhanced);
                    Frame();
                    Fence();
                    var start = Stopwatch.GetTimestamp();
                    for (var i = 0; i < 24; i++) Frame();
                    Fence();
                    var ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 24;
                    if (pair > 0) timing.Add(FormattableString.Invariant($"{(enhanced ? "smooth" : "original")},{ms:F5}"));
                }
            File.WriteAllLines(Path.Combine(folder, label + ".csv"), timing);
            if (native.Visible == grid.Visible) throw new InvalidOperationException("Unexpected grid fallback.");
            void Fence() => engine.LastFrame!.GetData(0, new Rectangle(0, 0, 1, 1), sample, 0, 1);
        }
        finally
        {
            camera.TryApplyNavigationState(state);
            native.ShowGrid = enabled;
            native.GridColur = color;
            Select(true);
            game.GraphicsDevice.SetRenderTargets(previous);
            CaptureSurface.Pump();
        }

        void Frame()
        {
            engine.Update(time);
            draw(time);
        }
        static int Difference(Color a, Color b) =>
            Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
        void Select(bool enhanced)
        {
            grid.Visible = enhanced;
            native.Visible = !enhanced;
        }
        Color[] Pixels()
        {
            var pixels = new Color[target.Width * target.Height];
            engine.LastFrame!.GetData(pixels);
            return pixels;
        }
        void CapturePair(string name)
        {
            Select(false);
            Frame();
            Save(name + "-original");
            Select(true);
            Frame();
            Save(name + "-smooth");
        }
        void Save(string name)
        {
            // Read the resolved viewport before WPF composition can schedule another frame.
            game.GraphicsDevice.SetRenderTarget(engine.LastFrame);
            var pixels = new uint[target.Width * target.Height];
            target.GetData(pixels);
            game.GraphicsDevice.SetRenderTarget(target);
            var bitmap = BitmapSource.Create(target.Width, target.Height, 96, 96,
                System.Windows.Media.PixelFormats.Bgr32, null, pixels, target.Width * 4);
            CaptureSurface.WritePng(bitmap, Path.Combine(folder, name + ".png"));
        }
    }
}
