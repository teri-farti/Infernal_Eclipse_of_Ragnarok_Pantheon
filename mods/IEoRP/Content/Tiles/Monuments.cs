using Terraria.ObjectData;
using Terraria.DataStructures;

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

}

public sealed class TrophyTile : Monument { }
public sealed class RelicTile : Monument
{
    private static Texture2D? ColoredSheet =>
        CrossModRefs.Relic?.Invoke() is Texture2D { Width: >= 64, Height: >= 118 } sheet ? sheet : null;

    public override void DrawEffects(int i, int j, SpriteBatch batch, ref TileDrawInfo drawData)
    {
        // Returning false in PreDraw skips this hook, including the floating crest.
        if (ColoredSheet is { } sheet) drawData.drawTexture = sheet;
        if (drawData.tileFrameX == 0 && drawData.tileFrameY == 0)
            Main.instance.TilesRenderer.AddSpecialLegacyPoint(i, j);
    }

    public override void SpecialDraw(int i, int j, SpriteBatch batch)
    {
        var tile = Main.tile[i, j];
        if (!tile.HasTile || tile.TileType != Type || !Terraria.GameContent.Drawing.TileDrawing.IsVisible(tile)) return;
        // The lower strip of each pedestal sheet holds a seamless 64x46 floating crest.
        var variant = ColoredSheet;
        Texture2D sheet = variant ?? TextureAssets.Tile[Type].Value;
        var frame = new Rectangle(0, 72, 64, 46);
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        float time = Main.GlobalTimeWrappedHourly * 1.8f + i * .31f;
        float pulse = MathF.Sin(time);
        Vector2 center = new Vector2(i * 16 + 24, j * 16 + 22 + MathF.Round(2 * pulse)) + offset - Main.screenPosition;
        Color glow = variant != null ? new Color(65, 209, 255, 0) : new Color(255, 145, 32, 0);
        Vector2 origin = frame.Size() * .5f;
        for (int n = 0; n < 6; n++) {
            Vector2 ray = (n * MathHelper.TwoPi / 6).ToRotationVector2();
            batch.Draw(sheet, center + ray * (2.5f + pulse), frame, glow * .17f, 0, origin, 1, 0, 0);
        }
        batch.Draw(sheet, center, frame, Color.Lerp(Lighting.GetColor(i + 1, j + 1), Color.White, .78f),
            0, origin, 1, 0, 0);
        var pixel = new Rectangle(0, 0, 1, 1);
        for (int n = 0; n < 3; n++) {
            float angle = time + n * MathHelper.TwoPi / 3;
            Vector2 star = center + new Vector2(26 * MathF.Cos(angle), 14 * MathF.Sin(angle));
            Color glint = glow * (.7f + .3f * MathF.Cos(angle * 3));
            batch.Draw(TextureAssets.MagicPixel.Value, star - new Vector2(3, 1), pixel, glint, 0,
                Vector2.Zero, new Vector2(6, 2), 0, 0);
            batch.Draw(TextureAssets.MagicPixel.Value, star - new Vector2(1, 3), pixel, glint, 0,
                Vector2.Zero, new Vector2(2, 6), 0, 0);
        }
    }
}
