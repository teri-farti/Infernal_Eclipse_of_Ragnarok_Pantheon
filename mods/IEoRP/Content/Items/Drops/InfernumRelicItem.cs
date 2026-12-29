namespace IEoRP.Content.Items;

[Autoload(false)]
public sealed class InfernumRelicItem(string key, string texture, string nameKey, int tile, int rarity) : ModItem
{
    protected override bool CloneNewInstances => true;
    public override string Name => "Infernum_" + key + "Relic";
    public override string Texture => texture;
    public override LocalizedText DisplayName =>
        Language.GetOrRegister("Mods.IEoRP.InfernumRelicName").WithFormatArgs(Language.GetOrRegister(nameKey));
    public override LocalizedText Tooltip => Language.GetOrRegister("Mods.IEoRP.InfernumRelicCondition");

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(tile);
        Item.width = 30;
        Item.height = 44;
        Item.maxStack = 999;
        Item.rare = rarity;
        Item.value = Item.buyPrice(gold: 5);
    }

    public override Color? GetAlpha(Color lightColor) => new Color(255, 116, 72);

    public override bool PreDrawInInventory(SpriteBatch batch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        var sprite = TextureAssets.Item[Type].Value;
        var pedestal = (Tiles.InfernumRelicTile)TileLoader.GetTile(tile);
        var figure = pedestal.FigureFrame(sprite);
        float baseScale = Math.Min(frame.Width / 48f, .8f) * scale;
        float baseTop = frame.Height * scale * .5f - 16f * baseScale;
        float figureScale = Math.Min(scale, (baseTop + frame.Height * scale * .5f - 2f * scale) / figure.Height);
        pedestal.DrawPedestal(batch, position + Vector2.UnitY * baseTop, baseScale, true, 0);
        DrawFigure(batch, sprite, position - Vector2.UnitY * (8f * baseScale + scale),
            figure, figure.Size() * .5f, figureScale, SpriteEffects.None);
        return false;
    }

    internal static void DrawFigure(SpriteBatch batch, Texture2D sprite, Vector2 center, Rectangle frame,
        Vector2 origin, float scale, SpriteEffects flip)
    {
        float pulse = MathF.Sin(Main.GlobalTimeWrappedHourly * 3f) * .5f + .5f;
        var halo = new Color(255, 47, 10, 0) * (.28f + .16f * pulse);
        for (int i = 0; i < 6; i++) {
            Vector2 offset = (MathHelper.TwoPi * i / 6).ToRotationVector2() * (2f + pulse);
            batch.Draw(sprite, center + offset, frame, halo, 0f, origin, scale, flip, 0);
        }
        var color = Color.Lerp(new Color(255, 80, 55), new Color(255, 165, 110), pulse);
        batch.Draw(sprite, center, frame, color, 0f, origin, scale, flip, 0);
    }
}
