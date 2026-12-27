namespace IEoOC.Multiplayer;

internal static class ClientSideSyncGuard
{
    private static readonly HashSet<string> Candidates = [
        "IEoRu", "IEoL", "CalamityRuTranslate", "NoxusBossRu", "Lights", "RealisticSky",
        "TerrariaAmbience", "TerrariaAmbienceAPI", "BetterBossBarPlus", "PrettyRarities",
        "FixHotbarRarity", "WeaponOutLite", "ColoredCalRelics", "ColoredFargoRelics", "ColouredModsRelics"
    ];

    // Never renumber a Both/NoSync mod or bypass tML parity checks.
    internal static bool Filter(Mod mod) => mod.Side == ModSide.Client && Candidates.Contains(mod.Name);
    internal static bool Allowed(Mod mod) => (Filter(mod) || mod.Side == ModSide.NoSync && Candidates.Contains(mod.Name)) && mod.NetID < 0;
    internal static void Audit()
    {
        foreach (Mod mod in ModLoader.Mods.Where(m => Candidates.Contains(m.Name)))
            DiagnosticsLogger.Write($"Guard {mod.Name} side={mod.Side} NetID={mod.NetID} isolated={Allowed(mod)}");
    }
}
