namespace IEoRP.Content.NPCs;

public sealed class CinderAnchor : Encounter { protected override int Tier => 1; }
public sealed class TideAnchor : Encounter { protected override int Tier => 2; }
public sealed class AstralAnchor : Encounter { protected override int Tier => 3; }

public sealed class AnchorTelemetry : ModPlayer
{
    private static int slot = -1, tier, wave, elapsed, hits, deaths, initial, remaining;
    private static string profile = "";
    internal static void Clear()
    {
        slot = -1;
        tier = wave = elapsed = hits = deaths = initial = remaining = 0;
        profile = "";
    }

    internal static void Tick(NPC n, int trial, int phase)
    {
        if (slot != n.whoAmI || n.ai[1] == 0 && phase == 1) {
            Clear();
            slot = n.whoAmI;
            initial = n.lifeMax;
            tier = trial;
            profile = (string)CrossModRefs.Engine.Call("Profile");
        }
        remaining = n.life;
        elapsed++;
        wave = phase;
    }

    internal static void Stop() => slot = -1;
    public override void OnHurt(Player.HurtInfo info)
    {
        if (slot >= 0 && Player.whoAmI == Main.myPlayer) hits++;
    }

    public override void Kill(double damage, int hitDirection, bool pvp, Terraria.DataStructures.PlayerDeathReason damageSource)
    {
        if (slot >= 0 && Player.whoAmI == Main.myPlayer) deaths++;
    }

    internal static (int Tier, int Wave, double Dps, int Hits, int Deaths, int Ticks, string Profile, bool Active) Read()
        => (tier, wave, Math.Max(0, initial - remaining) * 60d / Math.Max(1, elapsed), hits, deaths, elapsed, profile, slot >= 0);
}
