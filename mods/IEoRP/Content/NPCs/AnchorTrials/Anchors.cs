using Terraria.ModLoader.IO;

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

    internal readonly List<TagCompound> History = new();

    internal static void Stop(bool won = false, bool silent = false)
    {
        if (slot < 0) return;
        int slotBeforeStop = slot;
        slot = -1;
        if (Main.dedServ || elapsed == 0 || !Main.LocalPlayer.active) return;
        if (!silent && PantheonAudio.Nearby(Main.npc[slotBeforeStop], Main.LocalPlayer))
            PantheonAudio.Play(won ? PantheonAudio.Victory : PantheonAudio.Failure);
        if (won) remaining = 0;
        var history = Main.LocalPlayer.GetModPlayer<AnchorTelemetry>().History;
        history.Insert(0, new TagCompound {
            ["tier"] = tier, ["wave"] = wave, ["won"] = won, ["ticks"] = elapsed, ["dps"] = (int)Read().Dps,
            ["hits"] = hits, ["deaths"] = deaths, ["profile"] = profile
        });
        if (history.Count > 30) history.RemoveAt(history.Count - 1);
    }

    public override void SaveData(TagCompound tag) => tag["trials"] = History;
    public override void LoadData(TagCompound tag)
    {
        History.Clear();
        History.AddRange(tag.GetList<TagCompound>("trials").Take(30));
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || slot < 0) return;
        var n = Main.npc[slot];
        if (!n.active || n.ModNPC is not CinderAnchor and not TideAnchor and not AstralAnchor)
            Stop(n.life <= 0);
    }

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
