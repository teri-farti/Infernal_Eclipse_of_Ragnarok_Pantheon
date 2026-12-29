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
        if (CrossModRefs.Active.Any(s => s.BossType < 0)) return;
        var recipe = CreateRecipe().AddIngredient(ItemID.LunarBar, 20);
        // Nameless Deity closes the log. Its seal remains a collectible.
        foreach (var source in CrossModRefs.Active)
            if (source.Mod != "NoxusBoss") recipe.AddIngredient(source.Seal);
        recipe.AddTile(TileID.LunarCraftingStation).Register();
    }
}

public sealed class CinderKey : EncounterKey
{
    protected override byte Tier => 1;
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.HellstoneBar, 10).AddTile(TileID.Anvils).Register();
}

public sealed class TideKey : EncounterKey
{
    protected override byte Tier => 2;
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.ChlorophyteBar, 10).AddTile(TileID.MythrilAnvil).Register();
}

public sealed class AstralKey : EncounterKey
{
    protected override byte Tier => 3;
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.FragmentStardust, 5).AddTile(TileID.LunarCraftingStation).Register();
}
