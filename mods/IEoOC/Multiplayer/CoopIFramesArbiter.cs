namespace IEoOC.Multiplayer;

internal static class CoopIFramesArbiter
{
    private static readonly Dictionary<(int Owner, int Type), uint[]> Rows = new();
    internal static void Clear() => Rows.Clear();
    internal static void Disconnect(int peer)
    {
        foreach (var key in Rows.Keys.Where(k => k.Owner == peer).ToArray()) Rows.Remove(key);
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
            p.usesLocalNPCImmunity || !p.usesIDStaticNPCImmunity || (uint)p.owner >= Main.maxPlayers) {
            orig(p);
            return;
        }
        var config = CompatibilityConfig.Current;
        bool summon = p.minion || p.sentry || p.CountsAsClass(DamageClass.Summon) ||
            ProjectileID.Sets.MinionShot[p.type] || ProjectileID.Sets.SentryShot[p.type];
        if (!(summon ? config.SplitSummonCooldowns : config.SplitOtherCooldowns)) { orig(p); return; }

        int type = p.type;
        var previous = Projectile.perIDStaticNPCImmunity[type];
        if (!Rows.TryGetValue((p.owner, type), out var row))
            Rows[(p.owner, type)] = row = new uint[previous.Length];
        Projectile.perIDStaticNPCImmunity[type] = row;
        try { orig(p); }
        finally { Projectile.perIDStaticNPCImmunity[type] = previous; }
    }
}
