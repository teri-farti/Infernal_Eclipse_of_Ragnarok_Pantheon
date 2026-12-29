using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ClientQA;

public sealed partial class WorldProbe
{
    private readonly bool soulTest = Environment.GetEnvironmentVariable("IEO_SOUL_TEST") == "1";
    private bool measuringSoul;
    private int soulType, godType, godBody, godTail, godTicks, maxShots;
    private long allocatedAt;
    private int focusType, peakFocus, initialBossLife, spikeType, peakSpikes, noteType, peakNotes;

    private void SoulSample(string name, bool start)
    {
        measuringSoul = start;
        if (start) {
            count = partialFrames = updateCount = unfocused = 0;
            timestamp = drawTime = updateTime = 0;
            Log($"Begin {name} tick={ticks}");
            allocatedAt = GC.GetAllocatedBytesForCurrentThread();
        }
        else {
            long bytes = GC.GetAllocatedBytesForCurrentThread() - allocatedAt;
            if (count > 0) Report(name);
            Log($"{name} unfocused={unfocused} allocated={bytes / Math.Max(1, count)}B/frame");
        }
    }

    private void SoulTick(Player player)
    {
        if (ticks == 1) {
            soulType = ModContent.Find<ModItem>("FargowiltasSouls/EternitySoul").Type;
            godType = ModContent.Find<ModNPC>("CalamityMod/DevourerofGodsHead").Type;
            godBody = ModContent.Find<ModNPC>("CalamityMod/DevourerofGodsBody").Type;
            godTail = ModContent.Find<ModNPC>("CalamityMod/DevourerofGodsTail").Type;
            focusType = ModContent.Find<ModProjectile>("ThoriumMod/InfernoLordsFocusPro").Type;
            spikeType = ModContent.Find<ModProjectile>("CalamityMod/JewelSpike").Type;
            noteType = ModContent.Find<ModProjectile>("ThoriumMod/MixtapeNote2").Type;
            var parameters = Main.instance.GraphicsDevice.PresentationParameters;
            Log($"DoG id={godType} soul={soulType} zoom={Main.GameZoomTarget} buffer={parameters.BackBufferWidth}x{parameters.BackBufferHeight}");
        }
        if (ticks == 280) pendingFrame = "spawn";
        if (ticks == 420) SoulSample("Spawn", true);
        if (ticks == 1020) {
            idleFrames = count;
            SoulSample("Spawn", false);
            player.armor[3].SetDefaults(soulType);
        }
        if (ticks < 1020) return;
        player.immune = player.immuneNoBlink = true;
        player.immuneTime = 60;
        player.hurtCooldowns[ImmunityCooldownID.Bosses] = 60;
        player.statLife = player.statLifeMax2;
        if (ticks == 1320) {
            Log($"Equipped={player.armor[3].ModItem?.FullName} defense={player.statDefense} life={player.statLifeMax2}");
            SoulSample("Spawn+Soul", true);
        }
        if (ticks == 1740) {
            SoulSample("Spawn+Soul", false);
            wormAnchor = player.Center - new Vector2(0, 960);
            bossSlot = NPC.NewNPC(player.GetSource_Misc("SoulQA"), (int)wormAnchor.X + 280,
                (int)wormAnchor.Y - 230, godType, Target: player.whoAmI);
        }
        if (ticks < 1740) return;
        player.Center = wormAnchor + new Vector2(240 * MathF.Sin(ticks * .025f), 55 * MathF.Cos(ticks * .018f));
        player.velocity = Vector2.Zero;
        player.fallStart = (int)player.position.Y / 16;
        if (ticks == 1980) pendingFrame = "dog";
        if (ticks == 2100) {
            initialBossLife = Main.npc[bossSlot].life;
            SoulSample("DoG+Soul", true);
        }
        if (ticks is >= 2100 and < 3300) {
            if (Main.npc[bossSlot].active && Main.npc[bossSlot].type == godType &&
                player.armor[3].type == soulType && !player.dead) godTicks++;
            int shots = 0, focus = 0, spikes = 0, notes = 0;
            foreach (var p in Main.ActiveProjectiles) {
                if (p.friendly) shots++;
                if (p.owner != player.whoAmI) continue;
                if (p.type == focusType) focus++;
                if (p.type == spikeType) spikes++;
                if (p.type == noteType) notes++;
            }
            maxShots = Math.Max(maxShots, shots);
            peakFocus = Math.Max(peakFocus, focus);
            peakNotes = Math.Max(peakNotes, notes);
            peakSpikes = Math.Max(peakSpikes, spikes);
            if (ticks % 120 == 0) {
                int segments = 0;
                foreach (var n in Main.ActiveNPCs)
                    if (n.type == godType || n.type == godBody || n.type == godTail) segments++;
                bodies = Math.Max(bodies, segments);
                string top = string.Join(" ", Main.projectile.Where(p => p.active && p.friendly)
                    .GroupBy(p => p.ModProjectile?.Name ?? p.type.ToString()).OrderByDescending(g => g.Count())
                    .Take(8).Select(g => $"{g.Key}={g.Count()}"));
                Log($"At {ticks} head={Main.npc[bossSlot].life} segments={segments} allies={shots} {top}");
            }
        }
        if (ticks == 3300) {
            wormFrames = count;
            SoulSample("DoG+Soul", false);
            Log($"DoG active={godTicks}/1200 peakSegments={bodies} peakFriendly={maxShots} peakFocus={peakFocus} life={initialBossLife}->{Main.npc[bossSlot].life}");
            Log($"Owner peakNotes={peakNotes} peakSpikes={peakSpikes}");
            pendingFrame = "dog-end";
        }
        if (ticks != 3320) return;
        Log(bookVerified && ModLoader.Mods.Length == 90 && godTicks == 1200 && bodies > 10 &&
            idleFrames > 120 && wormFrames > 240 ? "PASS" : "FAIL");
        Main.instance.Exit();
    }
}
