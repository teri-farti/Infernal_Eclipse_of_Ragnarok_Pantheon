using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;
using Terraria.GameContent;

namespace IEoOC.Compatibility.CrashFixes;

// SOTS draws dirt in PreDraw and leaves the peanuts to a second draw. A
// texture-sorted batch can reverse those layers. Cache one sheet per pair
// of live assets so that a resource pack change also updates the dirt.
internal sealed class PeanutGround
{
    private delegate bool Original(ModTile tile, int i, int j, SpriteBatch batch);
    private delegate bool DrawHook(Original orig, ModTile tile, int i, int j, SpriteBatch batch);
    private delegate void DrawMask(int i, int j, int type, Texture2D texture, Color color,
        Vector2 offset, bool overrideTileFrame);

    private readonly DrawMask draw;
    private Texture2D? dirt, peanuts, sheet;

    private PeanutGround(Mod sots)
    {
        draw = sots.Code.GetType("SOTS.SOTSTile", true)!
            .GetMethod("DrawSlopedGlowMask", [typeof(int), typeof(int), typeof(int), typeof(Texture2D),
                typeof(Color), typeof(Vector2), typeof(bool)])!.CreateDelegate<DrawMask>();
    }

    internal static Action Install(Mod sots)
    {
        var target = sots.Code.GetType("SOTS.Items.PeanutOreTile", true)!
            .GetMethod(nameof(ModTile.PreDraw), [typeof(int), typeof(int), typeof(SpriteBatch)])!;
        var renderer = new PeanutGround(sots);
        var hook = new Hook(target, (DrawHook)renderer.Draw);
        return () => {
            hook.Dispose();
            if (renderer.sheet is { } texture) Main.QueueMainThreadAction(texture.Dispose);
        };
    }

    private bool Draw(Original orig, ModTile tile, int i, int j, SpriteBatch batch)
    {
        var ground = TextureAssets.Tile[TileID.Dirt].Value;
        var ore = TextureAssets.Tile[tile.Type].Value;
        if (ground != dirt || ore != peanuts || sheet?.IsDisposed == true)
            Compose(ground, ore);
        if (sheet == null) return orig(tile, i, j, batch);

        var camera = Main.Camera.UnscaledPosition;
        var offset = Main.screenPosition - new Vector2((int)camera.X, (int)camera.Y);
        var color = Lighting.GetColor(i, j, Terraria.WorldGen.paintColor(Main.tile[i, j].TileColor));
        draw(i, j, tile.Type, sheet, color, offset, false);
        return false;
    }

    private void Compose(Texture2D ground, Texture2D ore)
    {
        dirt = ground;
        peanuts = ore;
        sheet?.Dispose();
        sheet = null;
        if (ground.Format != SurfaceFormat.Color || ore.Format != SurfaceFormat.Color ||
            ground.Width < ore.Width || ground.Height < ore.Height) return;

        var pixels = new Color[ore.Width * ore.Height];
        var basePixels = new Color[pixels.Length];
        ground.GetData(0, new Rectangle(0, 0, ore.Width, ore.Height), basePixels, 0, pixels.Length);
        ore.GetData(pixels);
        for (int k = 0; k < pixels.Length; ++k) {
            // Both inputs use premultiplied alpha.
            Color top = pixels[k];
            pixels[k] = new Color(top.ToVector4() + basePixels[k].ToVector4() * (1f - top.A / 255f));
        }
        sheet = new Texture2D(ground.GraphicsDevice, ore.Width, ore.Height);
        sheet.SetData(pixels);
    }
}
