namespace IEoRP.Content.Items;

public sealed class PantheonCodex : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/PantheonCodex";
    public override void SetDefaults()
    {
        Item.width = Item.height = 34;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 24;
        Item.rare = ItemRarityID.Blue;
    }
    public override bool? UseItem(Player player)
    {
        if (!Main.dedServ && player.whoAmI == Main.myPlayer) {
            PantheonAudio.Play(PantheonAudio.Codex);
            UI.PantheonCodexUI.Toggle(itemUse: true);
        }
        return true;
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Book)
        .AddIngredient(ItemID.FallenStar, 3).AddTile(TileID.WorkBenches).Register();
}
