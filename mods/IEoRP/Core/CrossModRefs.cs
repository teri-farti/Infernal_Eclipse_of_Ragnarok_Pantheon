namespace IEoRP.Core;

internal static class CrossModRefs
{
    internal sealed record Source(string Mod, string Boss, string Trophy, int Seal)
    {
        internal string Owner => Mod == "WoTM" ? "CalamityMod" : Mod;
        internal int BossType => TryFind<ModNPC>(Owner, Boss, out var npc) ? npc.Type : -1;
        internal int TrophyType => TryFind<ModItem>(Owner, Trophy, out var item) ? item.Type : -1;
    }

    internal static Mod Engine => ModLoader.GetMod("IEoOC");
    internal static readonly List<Source> Active = new();
    private static Source[]? definitions;
    internal static Source[] Sources => definitions ??= [
            new("CalamityMod", "SupremeCalamitas", "SupremeCalamitasTrophy", ItemType<CalamitasSeal>()),
            new("InfernumMode", "BereftVassal", "BereftVassalTrophy", ItemType<VassalSeal>()),
            new("NoxusBoss", "NamelessDeityBoss", "NamelessDeityTrophy", ItemType<DeitySeal>()),
            new("WoTM", "AresBody", "AresTrophy", ItemType<ExoSeal>()),
            new("ThoriumMod", "DreamEater", "ThePrimordialsTrophy", ItemType<PrimordialSeal>()),
            new("FargowiltasSouls", "MutantBoss", "MutantTrophy", ItemType<MutantSeal>()),
            new("SOTS", "Lux", "LuxTrophy", ItemType<LuxSeal>()),
            new("Redemption", "Nebuleus2", "NebuleusTrophy", ItemType<NebuleusSeal>()),
            new("ContinentOfJourney", "TheSon", "TheSonTrophy", ItemType<SonSeal>()),
            new("EbonianMod", "Cecitior", "CecitiorTrophy", ItemType<CecitiorSeal>()),
            new("Consolaria", "Ocram", "OcramTrophy", ItemType<OcramSeal>()),
            new("Clamity", "PyrogenBoss", "PyrogenTrophy", ItemType<PyrogenSeal>()),
            new("CalamityEntropy", "VoidDestroyer", "VoidDestroyerTrophy", ItemType<VoidSeal>())
        ];
    internal static void Clear()
    {
        Active.Clear();
        definitions = null;
    }

    internal static void Resolve(Mod mod)
    {
        Active.Clear();
        foreach (var s in Sources.Where(s => ModLoader.HasMod(s.Mod))) {
            if (s.BossType < 0) mod.Logger.Warn($"Missing {s.Owner}/{s.Boss}. Summon recipe disabled.");
            if (s.TrophyType < 0) mod.Logger.Warn($"Missing {s.Owner}/{s.Trophy}. Using the seal.");
            Active.Add(s);
        }
    }

    internal static string Text(string key, params object[] args) => Language.GetTextValue("Mods.IEoRP." + key, args);
}
