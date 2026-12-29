namespace IEoRP.Content.Items;

public sealed class PantheonBag : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    public override void SetStaticDefaults() => ItemID.Sets.BossBag[Type] = true;
    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = Item.CommonMaxStack;
        Item.expert = true;
        Item.consumable = true;
        Item.rare = ItemRarityID.Expert;
    }
    public override bool CanRightClick() => true;
    public override void ModifyItemLoot(ItemLoot loot)
    {
        loot.Add(ItemDropRule.Common(ItemType<SoulOfTheInfernalPantheon>()));
        loot.Add(ItemDropRule.Common(ItemType<EclipseScepter>()));
        loot.Add(ItemDropRule.CoinsBasedOnNPCValue(NPCType<PantheonBoss>()));
    }
}

public sealed class PantheonRelic : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(TileType<Tiles.RelicTile>());
        Item.master = true;
        Item.rare = ItemRarityID.Master;
    }
}

public sealed class PantheonTrophy : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(TileType<Tiles.TrophyTile>());
        Item.rare = ItemRarityID.Blue;
    }
}

public sealed class SoulOfTheInfernalPantheon : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    public override void SetDefaults()
    {
        Item.accessory = true;
        Item.width = Item.height = 30;
        Item.rare = ItemRarityID.Red;
        Item.defense = 18;
        Item.value = Item.sellPrice(platinum: 1);
    }
    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetDamage(DamageClass.Generic) += .2f;
        player.GetCritChance(DamageClass.Generic) += 10;
        player.statLifeMax2 += 80;
        player.maxMinions += 2;
    }
}

public sealed class EclipseScepter : ModItem
{
    public override string Texture => "IEoRP/Assets/Items/" + Name;
    public override void SetDefaults()
    {
        Item.DefaultToMagicWeapon(ProjectileType<SolarCrescent>(), 6, 18f, true);
        Item.staff[Type] = true;
        Item.width = Item.height = 64;
        Item.noMelee = true;
        if (!Main.dedServ && Terraria.Audio.SoundEngine.IsAudioSupported) Item.UseSound = PantheonAudio.Pulse;
        Item.damage = 1800;
        Item.knockBack = 5f;
        Item.mana = 8;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(platinum: 1);
    }
}
