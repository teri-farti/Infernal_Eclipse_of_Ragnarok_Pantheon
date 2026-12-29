namespace IEoRP.Common.Systems;

// Names are the ordinary relics and the NPCs which actually award them in Core and FullLight.
// Never use numeric mod IDs or load order as part of a saved item's name.
public sealed class InfernumRelics : ModSystem
{
    private readonly Dictionary<int, int> drops = new();
    internal int PantheonVariant { get; private set; }

    public override void OnModLoad()
    {
        if (!ModLoader.TryGetMod("InfernumMode", out var infernum)) return;
        int rarity = infernum.Find<ModRarity>("InfernumRedRarity").Type;

        void Register(string key, int source, string texture, string nameKey, params int[] bosses)
        {
            var tile = new Content.Tiles.InfernumRelicTile(key);
            Mod.AddContent(tile);
            var item = new InfernumRelicItem(key, texture, nameKey, tile.Type, rarity);
            Mod.AddContent(item);
            tile.ItemType = item.Type;
            foreach (int npc in bosses) drops.Add(npc, item.Type);
            if (source == ItemType<PantheonRelic>()) PantheonVariant = item.Type;
        }

        void Vanilla(int item, int npc, string boss)
        {
            if (infernum.TryFind<ModItem>(boss + "Relic", out _)) return;
            string name = ItemID.Search.GetName(item);
            Register("Terraria_" + boss, item, "Terraria/Images/Item_" + item, "ItemName." + name, npc);
        }

        Vanilla(ItemID.MourningWoodMasterTrophy, NPCID.MourningWood, "MourningWood");
        Vanilla(ItemID.PumpkingMasterTrophy, NPCID.Pumpking, "Pumpking");
        Vanilla(ItemID.EverscreamMasterTrophy, NPCID.Everscream, "Everscream");
        Vanilla(ItemID.IceQueenMasterTrophy, NPCID.IceQueen, "IceQueen");
        Vanilla(ItemID.SantankMasterTrophy, NPCID.SantaNK1, "SantaNK1");
        Vanilla(ItemID.UFOMasterTrophy, NPCID.MartianSaucerCore, "MartianSaucer");
        Vanilla(ItemID.FlyingDutchmanMasterTrophy, NPCID.PirateShip, "FlyingDutchman");

        void Add(string owner, string relic, string boss, string? alternate = null,
            string? existing = null, string? npcMod = null)
        {
            if (!TryFind<ModItem>(owner, relic + "Relic", out var source) ||
                !TryFind<ModNPC>(npcMod ?? owner, boss, out var npc)) return;

            // Some compatibility packs only register their relics with specific settings.
            // In particular, Fargo's variants exist in the API assembly but are normally disabled.
            string variant = (existing ?? relic) + "Relic";
            if (infernum.TryFind<ModItem>(variant, out _) ||
                TryFind<ModItem>(owner, relic + "InfernumRelic", out _) ||
                TryFind<ModItem>("InfernalEclipseAPI", variant, out var api) && api != source ||
                TryFind<ModItem>("RagnarokOfRedemptionAPI", variant, out _) ||
                TryFind<ModItem>("HomewardRagnarok", variant, out _)) return;

            int[] bosses = alternate != null && TryFind<ModNPC>(owner, alternate, out var other)
                ? [npc.Type, other.Type] : [npc.Type];
            Register(owner + "_" + relic, source.Type, source.Texture, source.DisplayName.Key, bosses);
        }

        Add("IEoRP", "Pantheon", "PantheonBoss");
        Add("CalamityMod", "GreatSandShark", "GreatSandShark");
        Add("ContinentOfJourney", "WeatherReporter", "WeatherReport");
        Add("InfernalEclipseAPI", "Hypnos", "HypnosBoss", npcMod: "HypnosMod");

        Add("EbonianMod", "X", "ArchmageX");
        Add("EbonianMod", "Cecitior", "Cecitior");
        Add("EbonianMod", "Garbage", "HotGarbage");
        Add("EbonianMod", "Terrortoma", "Terrortoma");

        Add("CalamityEntropy", "Acropolis", "AcropolisMachine");
        Add("CalamityEntropy", "Apsychos", "Apsychos");
        Add("CalamityEntropy", "Cruiser", "CruiserHead");
        Add("CalamityEntropy", "Luminaris", "Luminaris");
        Add("CalamityEntropy", "NihilityTwin", "NihilityActeriophage");
        Add("CalamityEntropy", "Prophet", "TheProphet");
        Add("CalamityEntropy", "VoidDestroyer", "VoidDestroyer");

        Add("Redemption", "Noza", "Noza");
        Add("Redemption", "ObsidianWatcher", "ObsidianWatcher");
        Add("Redemption", "Fool", "FoolBoss", "FoolBoss_P2");
        Add("Redemption", "OmegaSlayer", "OS");
        Add("Redemption", "Warden", "Warden", "Warden_Echo");
        Add("Redemption", "Alrok", "EmeraldKnight", "EmeraldKnight_Spirit");
        Add("Redemption", "AncientAutomaton", "AncientAutomaton");
        Add("Redemption", "VV", "VoidVentriloquist");
        Add("Redemption", "Eymen", "Eymen", "Eymen_Spirit");

        const string souls = "FargowiltasSouls";
        Add(souls, "Abom", "AbomBoss", existing: "Abominationn");
        Add(souls, "Baron", "BanishedBaron", existing: "BanishedBaron");
        Add(souls, "Eridanus", "CosmosChampion");
        Add(souls, "DeathChampion", "ShadowChampion");
        Add(souls, "TimberChampion", "TimberChampion", "TimberChampionHead");
        Add(souls, "Devi", "DeviBoss", existing: "Deviantt");
        Add(souls, "Mutant", "MutantBoss");
        foreach (string name in new[] { "EarthChampion", "LifeChampion", "NatureChampion", "SpiritChampion",
            "TerraChampion", "WillChampion", "CursedCoffin", "DragonSnatcher", "Escarghost", "Lifelight",
            "TrojanSquirrel", "Tyrantlion" })
            Add(souls, name, name);

        Mod.Logger.Info($"Infernum relics: {drops.Values.Distinct().Count()} variants, {drops.Count} NPCs");
    }

    internal bool TryGetDrop(int npc, out int item) => drops.TryGetValue(npc, out item);
}

public sealed class InfernumRelicDrops : GlobalNPC
{
    public override bool IsLoadingEnabled(Mod mod) => ModLoader.HasMod("InfernumMode");

    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        if (GetInstance<InfernumRelics>().TryGetDrop(npc.type, out int item))
            npcLoot.Add(ItemDropRule.ByCondition(new ActiveInfernum(), item));
    }

    private sealed class ActiveInfernum : IItemDropRuleCondition
    {
        public bool CanDrop(DropAttemptInfo info) => !info.IsInSimulation &&
            ModLoader.GetMod("InfernumMode").Call("GetInfernumActive") is true;

        public bool CanShowItemDropInUI() => true;
        public string GetConditionDescription() => CrossModRefs.Text("InfernumRelicCondition");
    }
}
