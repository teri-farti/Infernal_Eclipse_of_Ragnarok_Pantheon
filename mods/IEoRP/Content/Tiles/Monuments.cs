using Terraria.ObjectData;

namespace IEoRP.Content.Tiles;

public abstract class Monument : ModTile
{
    public override string Texture => "IEoRP/Assets/Tiles/" + Name;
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
        if (Main.dedServ || this is not RelicTile || !ModLoader.TryGetMod("IEoL", out var light) ||
            light.Call("ColoredRelic") is not Texture2D texture) return true;
        var tile = Main.tile[i, j];
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        batch.Draw(texture, new Vector2(i, j) * 16 - Main.screenPosition + offset,
            new Rectangle(tile.TileFrameX % 54, tile.TileFrameY % 72, 16, 16), Lighting.GetColor(i, j));
        return false;
    }
}

public sealed class TrophyTile : Monument { }
public sealed class RelicTile : Monument { }
