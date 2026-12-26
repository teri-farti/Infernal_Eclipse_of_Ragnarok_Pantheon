using Terraria.ObjectData;

namespace IEoRP.Content.Tiles;

public abstract class Monument : ModTile
{
    public override string Texture => $"Terraria/Images/Tiles_{TileID.MasterTrophyBase}";
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLavaDeath[Type] = false;
        bool wall = this is TrophyTile;
        TileObjectData.newTile.CopyFrom(wall ? TileObjectData.Style3x3Wall : TileObjectData.Style3x4);
        TileObjectData.addTile(Type);
        AddMapEntry(Color.Orange, Lang.GetItemName(wall ? ItemType<PantheonTrophy>() : ItemType<PantheonRelic>()));
    }

    public override bool PreDraw(int i, int j, SpriteBatch batch)
    {
        var tile = Main.tile[i, j];
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 p = new Vector2(i, j) * 16 - Main.screenPosition + offset;
        int x = tile.TileFrameX / 18, y = tile.TileFrameY / 18;
        var color = Lighting.GetColor(i, j);
        if (x == 1 && y == 1) {
            int type = this is TrophyTile ? ItemType<PantheonTrophy>() : ItemType<PantheonRelic>();
            Main.instance.LoadItem(type);
            batch.Draw(TextureAssets.Item[type].Value,
                new Rectangle((int)p.X - 12, (int)p.Y - 12, 40, 40), color);
        }
        if (this is RelicTile && y == 3)
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)p.X, (int)p.Y + 4, 16, 12), Color.Goldenrod);
        return false;
    }
}

public sealed class TrophyTile : Monument { }
public sealed class RelicTile : Monument { }
