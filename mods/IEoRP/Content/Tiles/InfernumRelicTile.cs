using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ObjectData;
using ReLogic.Content;

namespace IEoRP.Content.Tiles;

[Autoload(false)]
public sealed class InfernumRelicTile(string key) : ModTile
{
    internal int ItemType { get; set; }
    private Asset<Texture2D>? glow;
    public override string Name => "Infernum_" + key + "RelicTile";
    public override string Texture => "InfernumMode/Content/Tiles/Relics/Pedestal";

    public override void Load()
    {
        if (!Main.dedServ) glow = Request<Texture2D>(Texture + "Glow");
    }

    // The original inventory icons include a base. Its height varies by sprite.
    internal Rectangle FigureFrame(Texture2D sprite)
    {
        int trim = key switch {
            "IEoRP_Pantheon" => 22,
            "CalamityEntropy_Acropolis" or "CalamityEntropy_Apsychos" or
                "CalamityEntropy_Luminaris" or "CalamityEntropy_Prophet" => 16,
            _ => 12
        };
        return new Rectangle(0, 0, sprite.Width, Math.Max(1, sprite.Height - trim));
    }

    internal void DrawPedestal(SpriteBatch batch, Vector2 topCenter, float scale, bool inventory, int row)
    {
        // The three 16px tiles in each row are separated by 2px padding.
        for (int x = 0; x < 3; x++) {
            var source = new Rectangle(x * 18, row + 54, 16, 16);
            Vector2 point = topCenter + new Vector2((x * 16 - 24) * scale, 0);
            if (inventory)
                batch.Draw(TextureAssets.Tile[Type].Value, point, source, Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            if (glow is { IsLoaded: true })
                batch.Draw(glow.Value, point, source, Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLavaDeath[Type] = false;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
        TileObjectData.newTile.LavaDeath = false;
        TileObjectData.newTile.DrawYOffset = 2;
        TileObjectData.newTile.StyleHorizontal = false;
        TileObjectData.newTile.Direction = TileObjectDirection.PlaceLeft;
        TileObjectData.newAlternate.CopyFrom(TileObjectData.newTile);
        TileObjectData.newAlternate.Direction = TileObjectDirection.PlaceRight;
        TileObjectData.addAlternate(1);
        TileObjectData.addTile(Type);
        RegisterItemDrop(ItemType);
        AddMapEntry(Color.OrangeRed, ItemLoader.GetItem(ItemType).DisplayName);
    }

    public override void DrawEffects(int i, int j, SpriteBatch batch, ref TileDrawInfo drawData)
    {
        if (drawData.tileFrameX == 0 && drawData.tileFrameY % 72 == 0)
            Main.instance.TilesRenderer.AddSpecialLegacyPoint(i, j);
    }

    public override void SpecialDraw(int i, int j, SpriteBatch batch)
    {
        Tile tile = Main.tile[i, j];
        if (!tile.HasTile || tile.TileType != Type) return;
        Main.instance.LoadItem(ItemType);
        Texture2D sprite = TextureAssets.Item[ItemType].Value;
        var frame = FigureFrame(sprite);
        float scale = Math.Min(1f, Math.Min(48f / frame.Width, 44f / frame.Height));
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 center = new Vector2(i * 16 + 24, j * 16 + 50) + offset - Main.screenPosition;
        DrawPedestal(batch, center, 1f, false, tile.TileFrameY % 144);
        center.Y += 3f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2f + i) - 26f;
        var flip = tile.TileFrameY >= 72 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        InfernumRelicItem.DrawFigure(batch, sprite, center, frame, frame.Size() * .5f, scale, flip);
    }
}
