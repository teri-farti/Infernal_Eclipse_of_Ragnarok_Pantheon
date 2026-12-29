namespace IEoRP.Core;

internal static class CrossModRefs
{
    internal sealed record Source(string Mod, string Boss, string Trophy, int Seal)
    {
        internal string Owner => Mod == "WoTM" ? "CalamityMod" : Mod;
        internal int BossType => TryFind<ModNPC>(Owner, Boss, out var npc) ? npc.Type : -1;
        internal int TrophyType => TryFind<ModItem>(Owner, Trophy, out var item) ? item.Type : -1;
    }

    internal static Mod Engine => engine ??= ModLoader.GetMod("IEoOC");
    private static Mod? engine;
    internal static Func<object>? Relic;
    internal static readonly bool ExternalBar = ModLoader.HasMod("BetterBossBarPlus");
    internal static readonly List<Source> Active = new();
    private static Source[]? definitions;
    internal static Source[] Sources => definitions ??= [
            new("CalamityMod", "SupremeCalamitas", "SupremeCalamitasTrophy", ItemType<CalamitasSeal>()),
            new("InfernumMode", "BereftVassal", "BereftVassalTrophy", ItemType<VassalSeal>()),
            new("WoTM", "AresBody", "AresTrophy", ItemType<ExoSeal>()),
            new("ThoriumMod", "DreamEater", "ThePrimordialsTrophy", ItemType<PrimordialSeal>()),
            new("FargowiltasSouls", "MutantBoss", "MutantTrophy", ItemType<MutantSeal>()),
            new("SOTS", "Lux", "LuxTrophy", ItemType<LuxSeal>()),
            new("Redemption", "Nebuleus2", "NebuleusTrophy", ItemType<NebuleusSeal>()),
            new("ContinentOfJourney", "TheSon", "TheSonTrophy", ItemType<SonSeal>()),
            new("EbonianMod", "Cecitior", "CecitiorTrophy", ItemType<CecitiorSeal>()),
            new("Consolaria", "Ocram", "OcramTrophy", ItemType<OcramSeal>()),
            new("Clamity", "PyrogenBoss", "PyrogenTrophy", ItemType<PyrogenSeal>()),
            new("CalamityEntropy", "VoidDestroyer", "VoidDestroyerTrophy", ItemType<VoidSeal>()),
            new("NoxusBoss", "NamelessDeityBoss", "NamelessDeityTrophy", ItemType<DeitySeal>())
        ];
    internal static void Clear()
    {
        Active.Clear();
        definitions = null;
        engine = null;
        Relic = null;
    }

    internal static void Resolve(Mod mod)
    {
        if (!Main.dedServ && ModLoader.TryGetMod("IEoL", out var light))
            Relic = light.Call("RelicReader") as Func<object>;
        Active.Clear();
        foreach (var s in Sources.Where(s => ModLoader.HasMod(s.Mod))) {
            if (s.BossType < 0) mod.Logger.Warn($"Missing {s.Owner}/{s.Boss}. Seal source unavailable.");
            if (s.TrophyType < 0) mod.Logger.Warn($"Missing {s.Owner}/{s.Trophy}. Using the seal.");
            Active.Add(s);
        }
    }

    internal static string Text(string key, params object[] args) => Language.GetTextValue("Mods.IEoRP." + key, args);
}
