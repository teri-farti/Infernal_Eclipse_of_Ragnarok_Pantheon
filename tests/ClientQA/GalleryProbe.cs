using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Terraria.UI;

namespace ClientQA;

// Only the isolated WorldProbe profile subscribes to Frame. Never run this in the player's save.
public sealed partial class WorldProbe
{
    private readonly bool gallery = Environment.GetEnvironmentVariable("IEO_GALLERY") == "1";
    private readonly bool checkKeeper = Environment.GetEnvironmentVariable("IEO_PANTHEON_QA") == "1";
    private int capturedPhases;
    private bool sawLens;
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
    private string[]? diagnostics;
    private long sampleStart;
    private int sampleFrames;
    private double galleryFps;

    private void CountGalleryFrame()
    {
        long now = Stopwatch.GetTimestamp();
        if (sampleStart == 0) sampleStart = now;
        else {
            sampleFrames++;
            double elapsed = Stopwatch.GetElapsedTime(sampleStart, now).TotalSeconds;
            if (elapsed < 1) return;
            galleryFps = sampleFrames / elapsed;
            sampleStart = now;
            sampleFrames = 0;
        }
    }

    private void GalleryTick()
    {
        var player = Main.LocalPlayer;
        var pack = ModLoader.GetMod("IEoRP");
        var engine = ModLoader.GetMod("IEoOC");
        player.immune = player.immuneNoBlink = true;
        player.immuneTime = 60;
        player.hurtCooldowns[ImmunityCooldownID.Bosses] = 60;
        player.statLife = player.statLifeMax2;
        if (Environment.GetEnvironmentVariable("IEO_REWARDS_QA") == "1") {
            RewardTick(player, pack);
            return;
        }
        if (ticks == 1) {
            if (!CheckFinalEntry()) throw new InvalidDataException("Pantheon progression or recipe");
            var variant = pack.Find<ModItem>("Infernum_IEoRP_PantheonRelic");
            if (variant.Item.createTile < TileID.Count || variant.Item.createTile == pack.Find<ModItem>("PantheonRelic").Item.createTile)
                throw new InvalidDataException("Missing fiery pedestal");
            Log($"Infernum relic {variant.Name}, tile={variant.Item.createTile}");
            player.inventory[0] = new Item(pack.Find<ModItem>("EclipseScepter").Type);
            player.selectedItem = 0;
            Main.mapStyle = 0;
            Main.time = 15000;
            Main.dayTime = true;
        }
        if (ticks is 240 or 300 or 360) {
            var codex = pack.Code.GetType("IEoRP.UI.PantheonCodexUI", true)!;
            codex.GetField("open", Hidden)!.SetValue(null, ticks < 360);
            codex.GetField("tab", Hidden)!.SetValue(null, ticks == 300 ? 1 : 0);
        }
        if (ticks == 270) pendingFrame = "checklist";
        if (ticks == 330) pendingFrame = "converter";
        if (ticks is 390 or 690) {
            var profiler = engine.Code.GetType("IEoOC.Optimization.MiniProfilerSystem", true)!;
            profiler.GetMethod(ticks == 390 ? "Start" : "Stop", Hidden)!.Invoke(null, null);
        }
        if (ticks == 590) {
            // Exercise the real tooltip pipeline with an extra additive bonus for this tick.
            var weapon = new Item(pack.Find<ModItem>("EclipseScepter").Type);
            player.GetDamage(DamageClass.Generic) += .42f;
            var lines = new List<TooltipLine>();
            engine.GetContent<GlobalItem>().Single(i => i.Name == "SoftCapTooltipPreview").ModifyTooltips(weapon, lines);
            diagnostics = [weapon.Name, lines.Single(i => i.Name == "SoftCap").Text, "/ieooc worldaudit",
                .. ((string)engine.Call("WorldAudit")).Split('\n').Skip(1).Take(5)
                    .Select(row => string.Join(" ", row.Split(' ').Take(3)))];
        }
        if (ticks == 650) {
            var hud = engine.Code.GetType("IEoOC.Diagnostics.MiniProfilerHUD", true)!;
            string timing = (string)hud.GetField("Timing", Hidden)!.GetValue(null)!;
            Log($"Profiler {timing} focus={Main.hasFocus}");
            if (timing.Length > 0) pendingFrame = "ui_ieooc_perf_tools";
        }
        if (ticks == 690) diagnostics = null;
        if (checkKeeper && ticks == 680) {
            var item = player.HeldItem;
            if (item.shoot != pack.Find<ModProjectile>("SolarCrescent").Type)
                throw new InvalidDataException("Scepter shot");
            Projectile.NewProjectile(player.GetSource_Misc("ScepterQA"), player.Center,
                new Vector2(12, -3), item.shoot, item.damage, item.knockBack, player.whoAmI);
        }
        if (checkKeeper && ticks == 704) pendingFrame = "scepter";
        if (ticks >= 380) {
            // Keep the arena in view above the surface in the disposable world.
            player.Center = new Vector2(Main.spawnTileX * 16, Main.spawnTileY * 16 - 580);
            player.velocity = Vector2.Zero;
        }
        if (ticks == 720) {
            const string encounter = "PantheonBoss";
            bossSlot = NPC.NewNPC(player.GetSource_Misc("Gallery"), (int)player.Center.X,
                (int)player.Center.Y - 220, pack.Find<ModNPC>(encounter).Type, Target: player.whoAmI);
            Log(encounter);
        }
        if (ticks < 720) return;
        if (checkKeeper) Main.playerInventory = false;
        var npc = Main.npc[bossSlot];
        if (checkKeeper && ticks == 1015) {
            if (npc.BossBar != null || npc.GetBossHeadTextureIndex() < 0)
                throw new InvalidDataException("Common boss bar unavailable");
            Log($"Common boss bar head={npc.GetBossHeadTextureIndex()} viewport={Main.screenWidth}x{Main.screenHeight}");
        }
        if (checkKeeper && ticks is 945 or 1190 or 1430 or 1680 or 2630) {
            var stream = pack.Code.GetType("IEoRP.Common.Systems.BattleStream", true)!;
            bool playing = stream.GetProperty("Playing", Hidden)!.GetValue(null) is true;
            Log($"PCM phase={npc.ai[0]} playing={playing}");
            if (Terraria.Audio.SoundEngine.IsAudioSupported && !playing)
                throw new InvalidDataException("Battle PCM voice unavailable");
        }
        if (ticks == 1090) npc.life = npc.lifeMax * 3 / 4;
        if (ticks == 1320) npc.life = npc.lifeMax / 2;
        if (ticks == 1560) npc.life = npc.lifeMax / 4;
        if (ticks == 1820) npc.life = npc.lifeMax / 20;
        if (ticks is 1590 or 1680 or 1760 or 3250) {
            var scene = pack.Code.GetType("IEoRP.Common.Systems.EclipseScene", true)!;
            bool reduced = scene.GetField("Reduced", Hidden)!.GetValue(null) is true;
            bool basicSky = scene.GetField("basicSky", Hidden)!.GetValue(null) is true;
            bool loaded = scene.GetField("filterLoaded", Hidden)!.GetValue(null) is true;
            bool bending = scene.GetField("bending", Hidden)!.GetValue(null) is true;
            bool active = loaded && Filters.Scene["IEoRP:DimensionSlash"].IsActive();
            if (ticks < 1820 && active && bending) sawLens = true;
            Log($"Gravity {ticks} loaded={loaded} reduced={reduced} bending={bending} active={active}");
            if (ticks == 3250 ? active || bending : loaded && !basicSky && (!active || !bending))
                throw new InvalidDataException("Gravity filter lifecycle");
        }
        if (ticks is 765 or 860 or 945 or 955 or 1015 or 1115 or 1190 or 1239 or 1260 or 1350 or 1430 or 1500 or 1590 or
            1609 or 1630 or 1680 or 1716 or 1760 or 1840 or 1910 or 2048 or 2220 or 2630 or 2890 or 3000 or 3025 or 3060 or
            3110 or 3138 or 3155 or 3179 or 3197) {
            if (!npc.active) throw new InvalidDataException("Missing gallery boss");
            capturedPhases |= 1 << (int)npc.ai[0];
            pendingFrame = $"{npc.ModNPC.Name}-{ticks}";
            Log($"{pendingFrame} phase={npc.ai[0]} fps={galleryFps:F1} focus={Main.hasFocus}");
        }
        if (ticks == 3080) {
            if (npc.dontTakeDamage) throw new InvalidDataException("Shield still up");
            npc.life = 0;
            npc.checkDead();
            if (!npc.active || !npc.dontTakeDamage || npc.life != 1)
                throw new InvalidDataException("Missing collapse");
        }
        if (ticks == 3260) {
            if (npc.active && npc.ModNPC?.Name == "PantheonBoss") throw new InvalidDataException("Keeper stuck after collapse");
            if (checkKeeper) {
                bool complete = capturedPhases == 0b111110 && sawLens && ModLoader.Mods.Length == 90 &&
                    new[] { "scepter", "PantheonBoss-945", "PantheonBoss-1190", "PantheonBoss-1430",
                        "PantheonBoss-1680", "PantheonBoss-2630", "PantheonBoss-3060",
                        "PantheonBoss-3138", "PantheonBoss-3179" }
                    .All(name => File.Exists(Path.Combine(folder, name + ".png")));
                Log(complete ? "PASS" : "FAIL missing encounter phase, capture or refraction");
            }
            else Log(File.Exists(Path.Combine(folder, "ui_ieooc_perf_tools.png")) ? "PASS" : "FAIL keep the game focused for profiler capture");
            Main.instance.Exit();
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // Keep chat and third-party music notifications off the encounter.
        if (!gallery || !started || ticks < 720) return;
        layers.RemoveAll(l => l.Name == "Vanilla: Player Chat" ||
            (!l.Name.StartsWith("Vanilla:") && !l.Name.StartsWith("IEoRP:")));
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (!gallery || !started || Main.gameMenu) return;
        if (ticks >= 720 && galleryFps > 0)
            Utils.DrawBorderString(spriteBatch, $"{galleryFps:F1} FPS", new Vector2(Main.screenWidth - 142, Main.screenHeight - 55), Color.White);
        if (diagnostics == null) return;
        // Put output normally seen in separate interfaces beside the live profiler.
        int x = Main.screenWidth - 428, y = Main.screenHeight - 256;
        Utils.DrawInvBG(spriteBatch, new Rectangle(x, y, 410, 238), new Color(23, 18, 38, 232));
        for (int i = 0; i < diagnostics.Length; ++i)
            Utils.DrawBorderString(spriteBatch, diagnostics[i], new Vector2(x + 16, y + 13 + i * 26),
                i is 0 or 2 ? Color.Gold : Color.White, .88f);
    }
}
