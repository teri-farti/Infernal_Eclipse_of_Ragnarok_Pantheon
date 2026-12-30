namespace IEoRP.Content.Items;

public sealed class KeeperRewards : ModSystem
{
    // Both drop tables and all exchanges are built from the same loaded items.
    private static int[] Weapons => [ItemType<EclipseScepter>(),
        .. GetContent<KeeperWeapon>().Select(weapon => weapon.Type)];
    private static int[] Armor => [ItemType<ZenithVisor>(), ItemType<ZenithPlate>(), ItemType<ZenithTreads>()];

    internal static IEnumerable<IItemDropRule> Rolls()
    {
        yield return ItemDropRule.Common(ItemType<SoulOfTheInfernalPantheon>());
        yield return ItemDropRule.OneFromOptionsNotScalingWithLuck(1, Weapons);
        yield return ItemDropRule.OneFromOptionsNotScalingWithLuck(1, Armor);
    }

    private readonly Dictionary<int, int> exchanges = new();

    public override void AddRecipeGroups()
    {
        exchanges.Clear();
        AddPool(Weapons, "OtherWeapon");
        AddPool(Armor, "OtherArmor");
    }

    private void AddPool(int[] pool, string label)
    {
        foreach (int result in pool) {
            int[] others = pool.Where(id => id != result).ToArray();
            var group = new RecipeGroup(() => Language.GetTextValue("Mods.IEoRP." + label), others);
            exchanges[result] = RecipeGroup.RegisterGroup("IEoRP:ExchangeFor" + ItemLoader.GetItem(result).Name, group);
        }
    }

    public override void AddRecipes()
    {
        foreach (var (result, group) in exchanges)
            Recipe.Create(result).AddRecipeGroup(group).AddTile(TileID.LunarCraftingStation)
                .DisableDecraft().Register();
    }
}

public abstract class ZenithArmor : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    protected abstract int Defense { get; }
    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 24;
        Item.defense = Defense;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 35);
    }
}

[AutoloadEquip(EquipType.Head)]
public sealed class ZenithVisor : ZenithArmor
{
    protected override int Defense => 24;
    public override void SetStaticDefaults() => ArmorIDs.Head.Sets.DrawHead[Item.headSlot] = false;

    public override void UpdateEquip(Player player)
    {
        player.GetCritChance(DamageClass.Generic) += 12;
        player.statManaMax2 += 80;
    }

    public override bool IsArmorSet(Item head, Item body, Item legs) =>
        body.type == ItemType<ZenithPlate>() && legs.type == ItemType<ZenithTreads>();

    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = Language.GetTextValue("Mods.IEoRP.Items.ZenithVisor.SetBonus");
        player.maxMinions += 2;
        if (player.statLife * 2 <= player.statLifeMax2) {
            player.endurance += .12f;
            player.lifeRegen += 8;
        }
        else player.GetDamage(DamageClass.Generic) += .15f;
    }
}

[AutoloadEquip(EquipType.Body)]
public sealed class ZenithPlate : ZenithArmor
{
    protected override int Defense => 36;
    public override void SetStaticDefaults() => ArmorIDs.Body.Sets.HidesTopSkin[Item.bodySlot] = true;
    public override void UpdateEquip(Player player)
    {
        player.statLifeMax2 += 60;
        player.GetDamage(DamageClass.Generic) += .14f;
    }
}

[AutoloadEquip(EquipType.Legs)]
public sealed class ZenithTreads : ZenithArmor
{
    protected override int Defense => 22;
    public override void SetStaticDefaults() => ArmorIDs.Legs.Sets.HidesBottomSkin[Item.legSlot] = true;
    public override void UpdateEquip(Player player)
    {
        player.moveSpeed += .22f;
        player.GetDamage(DamageClass.Generic) += .10f;
    }
}
