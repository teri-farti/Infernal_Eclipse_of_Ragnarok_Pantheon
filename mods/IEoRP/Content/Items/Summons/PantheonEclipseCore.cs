namespace IEoRP.Content.Items;

public abstract class EncounterKey : ModItem
{
    protected abstract byte Tier { get; }
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    public override void SetDefaults()
    {
        Item.width = Item.height = 30;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 35;
        Item.rare = ItemRarityID.Red;
        Item.consumable = false;
    }

    public override bool CanUseItem(Player player) => PantheonProgressionSystem.Available(Tier);
    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer) return true;
        if (Main.netMode == NetmodeID.MultiplayerClient) {
            var p = Mod.GetPacket();
            p.Write(Tier);
            p.Send();
        }
        else PantheonProgressionSystem.Request(player, Tier);
        return true;
    }
}

public sealed class PantheonEclipseCore : EncounterKey
{
    protected override byte Tier => 0;
    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient(ItemID.LunarBar, 20)
            .AddTile(TileID.LunarCraftingStation).Register();
    }
}
