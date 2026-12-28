namespace IEoOC.Multiplayer;

internal static class CoopIFramesArbiter
{
    private static readonly Dictionary<(int Owner, int Type), uint[]> Rows = new();
    internal static readonly bool Infernum = ModLoader.HasMod("InfernumMode");
    private static uint checkedTick;
    private static bool checkedBoss, scripted;
    internal static void Clear() { Rows.Clear(); checkedBoss = false; }
    internal static void Invalidate() => checkedBoss = false;
    internal static void Disconnect(int peer)
    {
        foreach (var key in Rows.Keys) if (key.Owner == peer) Rows.Remove(key);
    }

    internal static Action Install()
    {
        On_Projectile.Damage += Damage;
        return () => On_Projectile.Damage -= Damage;
    }

    private static void Damage(On_Projectile.orig_Damage orig, Projectile p)
    {
        // Vanilla npc.immune[owner] and local immunity already separate players.
        // Keep same-owner, same-type sharing and the original penetration rules.
        if (Main.netMode == NetmodeID.SinglePlayer || !p.friendly || p.hostile ||
            p.usesLocalNPCImmunity || !p.active || !p.usesIDStaticNPCImmunity || (uint)p.owner >= Main.maxPlayers ||
            !Main.player[p.owner].active || (uint)p.type >= Projectile.perIDStaticNPCImmunity.Length) {
            orig(p);
            return;
        }
        var config = CompatibilityConfig.Current;
        bool summon = p.minion || p.sentry || p.CountsAsClass(DamageClass.Summon) ||
            ProjectileID.Sets.MinionShot[p.type] || ProjectileID.Sets.SentryShot[p.type];
        if (!(summon ? config.SplitSummonCooldowns : config.SplitOtherCooldowns)) { orig(p); return; }

        // Scripted immunity must stay in the original shared table.
        if (ScriptedImmunity()) { orig(p); return; }
        int type = p.type;
        var previous = Projectile.perIDStaticNPCImmunity[type];
        if (!Rows.TryGetValue((p.owner, type), out var row) || row.Length != previous.Length)
            Rows[(p.owner, type)] = row = new uint[previous.Length];
        Projectile.perIDStaticNPCImmunity[type] = row;
        try { orig(p); }
        finally { Projectile.perIDStaticNPCImmunity[type] = previous; }
    }

    private static bool ScriptedImmunity()
    {
        if (checkedBoss && checkedTick == Main.GameUpdateCount) return scripted;
        checkedTick = Main.GameUpdateCount;
        checkedBoss = true;
        foreach (var npc in Main.ActiveNPCs)
            if (npc.boss && (npc.ModNPC?.Mod.Name is "NoxusBoss" or "InfernumMode" or "FargowiltasSouls" ||
                Infernum && npc.ModNPC?.Mod.Name is null or "CalamityMod")) return scripted = true;
        return scripted = false;
    }
}
