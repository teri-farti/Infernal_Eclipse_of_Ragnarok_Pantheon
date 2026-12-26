using Microsoft.Xna.Framework.Graphics;

namespace IEoOC.Compatibility.WorldGen;

// Keep vanilla storage, opening, networking and drops. Only replace the visible
// wood chest tiles bearing the guard's name, including worlds created on EN hosts.
[Autoload(Side = ModSide.Client)]
public sealed class SafetyChestVisual : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch batch)
    {
        if (Main.dedServ || type != TileID.Containers) return true;
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameX >= 36 || tile.IsTileInvisible) return true;
        int x = tile.TileFrameX / 18, y = tile.TileFrameY / 18;
        int id = Chest.FindChest(i - x, j - y);
        if (id < 0 || Main.chest[id] is not { } chest ||
            chest.name is not ("Pantheon Safety Chest" or "Сундук Сохранности Пантеона")) return true;
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        batch.Draw(ModContent.Request<Texture2D>("IEoOC/Assets/SafetyChest").Value,
            new Vector2(i, j) * 16 - Main.screenPosition + offset,
            new Rectangle(16 * x, 32 * Math.Clamp(chest.frame, 0, 2) + 16 * y, 16, 16), Lighting.GetColor(i, j));
        return false;
    }
}
