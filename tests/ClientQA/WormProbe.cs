using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ClientQA;

public sealed partial class WorldProbe
{
    private readonly bool wormTest = Environment.GetEnvironmentVariable("IEO_EATER_TEST") == "1";
    private Vector2 wormAnchor;
    private int wormTicks, bodies, unfocused, idleFrames, wormFrames;
    private bool bookVerified;
    private const int IdleStart = 360, IdleEnd = 960, WormStart = 1200, WormEnd = 2100;

    private bool CheckFinalEntry()
    {
        const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var assembly = ModLoader.GetMod("BossChecklist").Code;
        var tracker = assembly.GetType("BossChecklist.BossChecklist", true)!
            .GetField("bossTracker", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var entries = (IList)tracker.GetType().GetField("SortedEntries", members)!.GetValue(tracker)!;
        var last = entries[entries.Count - 1]!;
        var ids = (System.Collections.Generic.List<int>)last.GetType().GetField("npcIDs", members)!.GetValue(last)!;
        var final = ModContent.Find<ModNPC>("NoxusBoss/NamelessDeityBoss").Type;
        var core = ModContent.Find<ModItem>("IEoRP/PantheonEclipseCore").Type;
        var recipe = Main.recipe.Take(Recipe.numRecipes).Single(r => !r.Disabled && r.createItem.type == core);
        bool vanilla = recipe.requiredItem is [{ type: ItemID.LunarBar, stack: 20 }] &&
            recipe.requiredTile.Contains(TileID.LunarCraftingStation);
        var keeper = ModContent.Find<ModNPC>("IEoRP/PantheonBoss").Type;
        var npcField = last.GetType().GetField("npcIDs", members)!;
        int moon = -1, pantheon = -1;
        for (int i = 0; i < entries.Count; i++) {
            if (npcField.GetValue(entries[i]) is not System.Collections.Generic.List<int> types) continue;
            if (types.Contains(NPCID.MoonLordCore)) moon = i;
            if (types.Contains(keeper)) pantheon = i;
        }
        Log($"BossChecklist entries={entries.Count} last={last.GetType().GetProperty("Key", members)!.GetValue(last)} npc={final} moon={moon} keeper={pantheon} vanillaRecipe={vanilla}");
        return ids.Contains(final) && vanilla && moon >= 0 && pantheon > moon;
    }

    private void RecordWormFrame()
    {
        if (soulTest ? !measuringSoul : ticks is not (>= IdleStart and < IdleEnd or >= WormStart and < WormEnd)) return;
        if (!Main.hasFocus) unfocused++;
        if ((!Main.hasFocus && !unattended) || Main.gamePaused) {
            timestamp = 0;
            return;
        }
        long now = Stopwatch.GetTimestamp();
        if (timestamp != 0 && count < timings.Length) {
            timings[count++] = Stopwatch.GetElapsedTime(timestamp, now).TotalMilliseconds;
            drawTime += now - drawStarted;
            if (renderedThisTick) partialFrames++;
        }
        renderedThisTick = true;
        timestamp = now;
    }

    private void CheckSegmentBuffs()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic;
        var mod = ModLoader.GetMod("CalamityEntropy");
        var type = mod.Code.GetType("CalamityEntropy.Content.Buffs.DotBuff", true)!;
        var damage = type.GetProperty("DamageEnemiesPerSec", flags | BindingFlags.Instance)!;
        var list = (IList)type.GetField("Instances", flags | BindingFlags.Static)!.GetValue(null)!;
        var dot = list.Cast<ModBuff>().First(b => (int)damage.GetValue(b)! > 0);
        int expected = (int)damage.GetValue(dot)!;
        var instance = mod.GetContent<GlobalNPC>().Single(g => g.Name == "EDamageOverTimeNPC");
        var npc = new NPC();
        int value = 0;
        instance.UpdateLifeRegen(npc, ref value);
        if (value != 0 || npc.lifeRegen != 0) throw new InvalidOperationException("Empty DOT changed");
        npc.buffType[0] = dot.Type;
        npc.buffTime[0] = 60;
        instance.UpdateLifeRegen(npc, ref value);
        if (value != expected || npc.lifeRegen != -2 * expected)
            throw new InvalidOperationException("DOT damage changed");
        Log($"DOT check {dot.Name} empty=0 active={value} regen={npc.lifeRegen}");
    }

    private void WormTick()
    {
        var player = Main.LocalPlayer;
        if (Environment.GetEnvironmentVariable("IEO_COMBINED_TEST") == "1" && ticks is 1 or 1350) {
            var cal = ModLoader.GetMod("CalamityMod").Code;
            var system = cal.GetType("CalamityMod.Systems.DifficultyModeSystem", true)!;
            var list = (IList)system.GetField("Difficulties")!.GetValue(null)!;
            var mode = list.Cast<object>().Single(d => d.GetType().Name == "PantheonDifficulty");
            var target = ticks == 1 ? mode : list[0];
            cal.GetType("CalamityMod.UI.ModeIndicator.ModeIndicatorUI", true)!
                .GetMethod("SwitchToDifficulty")!.Invoke(null, [target, true]);
            var rules = ModLoader.GetMod("IEoRP").Code.GetType("IEoRP.Common.Systems.PantheonRules", true)!;
            if (system.GetProperty("GetCurrentDifficulty")!.GetValue(null) != mode ||
                !(bool)rules.GetProperty("Complete", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!)
                throw new InvalidOperationException("Combined mode inactive at tick " + ticks);
            Log(ticks == 1 ? "Pantheon active" : "Pantheon combat lock OK");
        }
        if (ticks == 1) {
            bookVerified = CheckFinalEntry();
            CheckSegmentBuffs();
            string[] requested = ["ColoredFargoRelics", "RagnarokOfRedemptionAPI", "HomewardRagnarok",
                "homejourfarg", "FargosSoulsModDLCRecreated", "WHummusMultiModBalancing",
                "CalamityCrossmodVulnerabilities", "InfernalEclipseAPI"];
            foreach (var mod in requested) Log($"Loaded {mod} {ModLoader.GetMod(mod).Version}");
            var config = ModLoader.GetMod("HighFPSSupport").Code.GetType("HighFPSSupport.Config", true)!;
            foreach (var name in new[] { "BackgroundTileOptimization", "BlackTileOptimization",
                         "BlackTileGPUOptimization", "LightingPhase3Optimization", "SolidTileOptimization" })
                Log($"{name}={config.GetProperty(name)!.GetValue(null)}");
            Log($"Viewport={Main.screenWidth}x{Main.screenHeight} quality={Main.qaStyle} background={Main.BackgroundEnabled}");
        }
        if (soulTest) {
            SoulTick(player);
            return;
        }
        if (ticks == 225) pendingFrame = "entry";
        if (ticks is IdleStart or WormStart) {
            count = partialFrames = updateCount = unfocused = 0;
            timestamp = drawTime = updateTime = 0;
        }
        if (ticks == IdleEnd) {
            idleFrames = count;
            if (count > 0) Report("Surface idle");
            Log($"Idle unfocused={unfocused}");
            // Temporary Corruption in the disposable test copy. Use real biome checks.
            int x = Main.spawnTileX + 330, y = Main.spawnTileY;
            wormAnchor = new Vector2(x, y) * 16;
            for (int i = x - 72; i <= x + 72; i++)
                for (int j = y - 28; j <= y + 34; j++) {
                    var tile = Main.tile[i, j];
                    tile.ClearEverything();
                    if (j < y + 3) continue;
                    tile.TileType = TileID.Ebonstone;
                    tile.HasTile = true;
                }
        }
        if (ticks < IdleEnd) return;
        player.Center = wormAnchor + new Vector2(192 * MathF.Sin(ticks * .025f), -35);
        player.velocity = Vector2.Zero;
        player.immune = player.immuneNoBlink = true;
        player.immuneTime = 60;
        player.hurtCooldowns[ImmunityCooldownID.Bosses] = 60;
        player.statLife = player.statLifeMax2;
        if (ticks == 1090) {
            bossSlot = NPC.NewNPC(player.GetSource_Misc("EaterQA"), (int)wormAnchor.X + 430,
                (int)wormAnchor.Y + 192, NPCID.EaterofWorldsHead, Target: player.whoAmI);
            Log($"Eater of Worlds slot={bossSlot} corruption={player.ZoneCorrupt}");
        }
        if (ticks == 1180) pendingFrame = "eater";
        if (ticks is >= WormStart and < WormEnd) {
            int active = 0;
            foreach (var n in Main.ActiveNPCs)
                if (n.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail) active++;
            if (active > 10 && player.ZoneCorrupt) wormTicks++;
            bodies = Math.Max(bodies, active);
        }
        if (ticks == WormEnd) {
            wormFrames = count;
            if (count > 0) Report("Eater of Worlds");
            Log($"Eater active={wormTicks}/{WormEnd - WormStart} segments={bodies} unfocused={unfocused}");
            pendingFrame = "eater-end";
        }
        if (ticks != WormEnd + 15) return;
        Log(bookVerified && ModLoader.Mods.Length == 90 && wormTicks == WormEnd - WormStart &&
            idleFrames > 120 && wormFrames > 240 ? "PASS" : "FAIL");
        Main.instance.Exit();
    }
}
