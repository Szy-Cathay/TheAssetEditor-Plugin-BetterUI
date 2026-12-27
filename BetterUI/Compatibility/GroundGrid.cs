using GameWorld.Core.Components;
using GameWorld.Core.Components.Grid;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.Rendering;
using GameWorld.Core.WpfWindow;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Serilog;
using Shared.CoreLog;

namespace Editors.Appearance.Compatibility;

// Keep the camera, grid settings and effect local to one viewport, even when
// multiple editors share the same graphics device.
internal sealed class GroundGrid(WpfGame game, ArcBallCamera camera, GridComponent original,
    RenderEngineComponent engine) : BaseComponent, IRenderItem, IDisposable
{
    private Effect? _effect;
    private GridRenderItem? _item;

    protected override void LoadContent()
    {
        // The view can be attached before WpfGame has initialized its device.
        try
        {
            using var stream = typeof(GroundGrid).Assembly.GetManifestResourceStream("BetterUI.GroundGrid.mgfxo")
                ?? throw new InvalidOperationException("Missing embedded ground grid shader.");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            _effect = new Effect(game.GraphicsDevice, bytes);
            _item = new GridRenderItem(_effect);
            original.Visible = false;
        }
        catch (Exception error)
        {
            FallBack(error);
        }
    }

    public override void Draw(GameTime time)
    {
        if (!original.ShowGrid || _item == null)
            return;
        _item.Update(camera, original.GridColur);
        engine.AddRenderItem(RenderBuckedId.Grid, this);
    }

    void IRenderItem.Draw(GraphicsDevice device, CommonShaderParameters parameters, RenderingTechnique technique)
    {
        // Guide lines shouldn't contribute to bloom. Keep the host's depth test.
        if (technique != RenderingTechnique.Normal || _item == null)
            return;
        var previous = device.BlendState;
        try
        {
            device.BlendState = BlendState.AlphaBlend;
            _item.Draw(device, parameters, technique);
        }
        catch (Exception error)
        {
            FallBack(error);
        }
        finally
        {
            device.BlendState = previous;
        }
    }

    private void FallBack(Exception error)
    {
        Dispose();
        Logging.Create<GroundGrid>().Here().Warning(error, "Restoring the native ground grid");
    }

    public void Dispose()
    {
        if (_item != null)
            original.Visible = true;
        _item = null;
        _effect?.Dispose();
        _effect = null;
    }
}
