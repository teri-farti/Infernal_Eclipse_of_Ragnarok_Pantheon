using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Runtime;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace ClientQA;

public sealed partial class WorldProbe : ModSystem
{
    private readonly string folder = Environment.GetEnvironmentVariable("IEO_SOLO_SAVE") ?? "";
    private int frames, ticks;
    private bool started;
    private bool profiling, sampled, profileFinished;
    private const int FinalPhaseStart = 1500, CollapseStart = 2100, FightEnd = CollapseStart + 1202;
    private const int ProfileStart = FightEnd + 60, End = ProfileStart + 300;
    private readonly double[] timings = new double[8192];
    private long timestamp;
    private long drawStarted, updateStarted, drawTime, updateTime;
    private int partialFrames, updateCount;
    private bool renderedThisTick;
    private int count, bossSlot = -1;
    private GCLatencyMode latency;
    private bool sawCombatGc, restored, bossPresent = true;
    private int renderFrames;
    private void Log(string message) => File.AppendAllText(Path.Combine(folder, "solo.txt"), message + "\n");

    private ILHook? backgroundHook;
    private readonly bool unattended = Environment.GetEnvironmentVariable("IEO_UNATTENDED") == "1";

    public override void PostSetupContent()
    {
        if (Main.dedServ || folder.Length == 0 || Path.GetFullPath(Main.SavePath) != Path.GetFullPath(folder)) return;
        if (typeof(Mod).Assembly.GetType("Terraria.ModLoader.Logging")?
                .GetProperty("LogPath", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is string log)
            File.WriteAllText(Path.Combine(folder, "client-log.txt"), Path.GetFileName(log));
        // Only in the isolated QA profile. Skip the single-player focus-pause
        // branch, leaving hasFocus, input, frame timing and the OS window alone.
        if (unattended) {
            var update = typeof(Main).GetMethod("DoUpdate", BindingFlags.NonPublic | BindingFlags.Instance)!;
            backgroundHook = new ILHook(update, il => {
                var c = new ILCursor(il);
                c.GotoNext(MoveType.After, i => i.MatchStsfld<Main>("hasFocus"),
                    i => i.MatchLdsfld<Main>("hasFocus"));
                c.Emit(OpCodes.Pop);
                c.Emit(OpCodes.Ldc_I4_1);
            });
        }
        Main.OnPreDraw += BeginFrame;
        Main.OnPostDraw += Frame;
    }

    public override void Unload()
    {
        backgroundHook?.Dispose();
        backgroundHook = null;
        Main.OnPreDraw -= BeginFrame;
        Main.OnPostDraw -= Frame;
    }

    private void BeginFrame(GameTime time) => drawStarted = Stopwatch.GetTimestamp();

    public override void PreUpdateEntities() => updateStarted = Stopwatch.GetTimestamp();

    private int capturedAt;

    // Opt-in evidence run. Exclude readback intervals from frame timings.
    private void CaptureEncounter()
    {
        if (ticks == capturedAt || ticks is not (240 or 915 or 1140 or 1515 or 1690 or 1935 or
            CollapseStart or 2335 or 2800 or 3190 or FightEnd) ||
            Environment.GetEnvironmentVariable("IEO_CAPTURE_FIGHT") != "1") return;
        capturedAt = ticks;
        SaveFrame($"encounter-{ticks}");
        timestamp = 0;
    }

    private void SaveFrame(string name)
    {
        var g = Main.instance.GraphicsDevice;
        var targets = g.GetRenderTargets();
        var target = targets.Length > 0 ? targets[0].RenderTarget as RenderTarget2D : null;
        int w = target?.Width ?? g.PresentationParameters.BackBufferWidth;
        int h = target?.Height ?? g.PresentationParameters.BackBufferHeight;
        var pixels = new Color[w * h];
        if (target != null) target.GetData(pixels);
        else g.GetBackBufferData(pixels);
        for (int i = 0; i < pixels.Length; i++) pixels[i].A = 255;
        using var img = new Texture2D(g, w, h);
        img.SetData(pixels);
        using var stream = File.Create(Path.Combine(folder, name + ".png"));
        img.SaveAsPng(stream, w, h);
    }

    private void Frame(GameTime time)
    {
        if (gallery && started) {
            if (!Main.gameMenu) CountGalleryFrame();
            if (!Main.gameMenu && pendingFrame != null) {
                SaveFrame(pendingFrame);
                sampleStart = sampleFrames = 0;
                pendingFrame = null;
            }
            return;
        }
        if (started && (references || wormTest)) {
            if (wormTest && !Main.gameMenu && ticks > 0) RecordWormFrame();
            if (!Main.gameMenu && pendingFrame != null) {
                SaveFrame(pendingFrame);
                pendingFrame = null;
            }
            return;
        }
        if (started && !Main.gameMenu && Main.hasFocus && !Main.gamePaused) {
            long now = Stopwatch.GetTimestamp();
            if (timestamp != 0 && count < timings.Length) {
                timings[count++] = Stopwatch.GetElapsedTime(timestamp, now).TotalMilliseconds;
                drawTime += now - drawStarted;
                if (renderedThisTick) partialFrames++;
            }
            renderedThisTick = true;
            timestamp = now;
            renderFrames++;
            CaptureEncounter();
        }
        else timestamp = 0;
        if (started && !Main.gameMenu && ticks >= ProfileStart && ticks < End && !profileFinished) {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var engine = ModLoader.GetMod("IEoOC");
            if (!profiling) {
                var profiler = engine.Code.GetType("IEoOC.Optimization.MiniProfilerSystem", true)!;
                profiler.GetMethod("Start", flags)!.Invoke(null, null);
                profiling = true;
            }
            else if (ticks >= ProfileStart + 240) {
                profileFinished = true;
                var profiler = engine.Code.GetType("IEoOC.Optimization.MiniProfilerSystem", true)!;
                var hud = engine.Code.GetType("IEoOC.Diagnostics.MiniProfilerHUD", true)!;
                string timing = (string)hud.GetField("Timing", flags)!.GetValue(null)!;
                Log(timing + " " + hud.GetField("Collections", flags)!.GetValue(null));
                var top = ((string, double, double, int)[])engine.Call("Profiler");
                foreach (string field in new[] { "Update", "DrawRows" }) {
                    var rows = ((string, double, double, int)[])hud.GetField(field, flags)!.GetValue(null)!;
                    Log(field + " " + string.Join(", ", rows.Select(row =>
                        $"{row.Item1} {(field == "Update" ? row.Item2 : row.Item3):F3}")));
                }
                profiler.GetMethod("Stop", flags)!.Invoke(null, null);
                sampled = timing.Length > 0 && top.Length == 5 && top.Any(r => r.Item2 > 0) && top.Any(r => r.Item3 > 0);
            }
            return;
        }
        if (started) return;
        Main.instance.Window.Title = "[QA / SoloQA] Automated test · Не играть";
        if (!Main.gameMenu || Main.menuMode != 0 || ++frames < 360) return;
        if (gallery) SaveFrame("menu_black_hole");
        started = true;
        var file = PlayerFileData.CreateAndSave(new Player { name = "SoloQA", statLifeMax = 500, statLife = 500 });
        Player.GetFileData(file.Path, false).SetAsActive();
        WorldFile.GetAllMetadata(Path.Combine(folder, "Worlds", "SoloQA.wld"), false).SetAsActive();
        Log($"Loading mods={ModLoader.Mods.Length}");
        Main.menuMode = 10;
        WorldGen.playWorld();
    }

    private void Report(string scene)
    {
        if (count < 1) throw new InvalidDataException("No frames in " + scene);
        Array.Sort(timings, 0, count);
        double mean = timings.Take(count).Average();
        int worst = (count + 99) / 100;
        double low = 1000 / timings.Skip(count - worst).Take(worst).Average();
        Log($"{scene} frames={count} avg={1000 / mean:F1} fps low={low:F1} frame={mean:F2} ms max={timings[count - 1]:F2} ms");
        double ms = 1000d / Stopwatch.Frequency;
        Log($"extraDraws={partialFrames} fixedStep={Main.instance.IsFixedTimeStep} entities={updateTime * ms / Math.Max(1, updateCount):F2} ms/tick draw={drawTime * ms / count:F2} ms/frame");
    }

    public override void PostUpdateEverything()
    {
        if (!started || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || !Main.LocalPlayer.active) return;
        renderedThisTick = false;
        if (updateStarted != 0) {
            updateTime += Stopwatch.GetTimestamp() - updateStarted;
            updateCount++;
        }
        ticks++;
        if (gallery) {
            GalleryTick();
            return;
        }
        if (ticks == 1) {
            var hf = ModLoader.GetMod("HighFPSSupport").Code.GetType("HighFPSSupport.Config", true)!;
            Log($"HighFPS limitEnabled={hf.GetProperty("LimitFPS")!.GetValue(null)} limit={hf.GetProperty("FPSLimit")!.GetValue(null)}");
            Log($"HighFPS interpolation={hf.GetProperty("MotionInterpolation")!.GetValue(null)} tickRate={hf.GetProperty("TickRate")!.GetValue(null)} frameSkip={Main.FrameSkipMode} present={Main.instance.GraphicsDevice.PresentationParameters.PresentationInterval}");
        }
        if (wormTest) {
            WormTick();
            return;
        }
        if (references) {
            ReferenceTick();
            return;
        }
        if (ticks is 240 or 780 or FinalPhaseStart) {
            count = partialFrames = updateCount = 0;
            timestamp = drawTime = updateTime = 0;
        }
        if (ticks >= 590 && ticks < FightEnd + 50) {
            Main.LocalPlayer.immune = true;
            Main.LocalPlayer.immuneTime = 30;
            Main.LocalPlayer.hurtCooldowns[ImmunityCooldownID.Bosses] = 30;
            Main.LocalPlayer.statLife = Main.LocalPlayer.statLifeMax2;
        }
        if (ticks == 600) {
            Report("Idle");
            latency = GCSettings.LatencyMode;
            var player = Main.LocalPlayer;
            bossSlot = NPC.NewNPC(player.GetSource_Misc("SoloQA"), (int)player.Center.X, (int)player.Center.Y - 350,
                ModLoader.GetMod("IEoRP").Find<ModNPC>("PantheonBoss").Type, Target: player.whoAmI);
        }
        if (ticks >= 600 && ticks <= FightEnd && (uint)bossSlot < Main.maxNPCs) {
            var boss = Main.npc[bossSlot];
            if (ticks == 610) {
                sawCombatGc = GCSettings.LatencyMode == GCLatencyMode.SustainedLowLatency;
                Log($"Boss {bossSlot} active={boss.active} name={boss.ModNPC?.Name} mode={GCSettings.LatencyMode} previous={latency}");
            }
            if (bossPresent && (!boss.active || boss.ModNPC?.Name != "PantheonBoss")) {
                bossPresent = false;
                Log($"Lost boss tick={ticks} lifetime={boss.timeLeft} dead={Main.LocalPlayer.dead} hp={boss.life}");
            }
            if (ticks == 1140) {
                Report("Pantheon I");
                Log($"Boss active={boss.active} phase={boss.ai[0]} mode={GCSettings.LatencyMode}");
                // Drop only the QA boss's health. Let the usual AI run all transitions.
                if (bossPresent) boss.life = boss.lifeMax / 5;
            }
            if (ticks >= FinalPhaseStart && bossPresent && boss.ai[0] != (ticks > CollapseStart ? 5 : 4)) {
                bossPresent = false;
                Log($"FAIL unexpected phase {boss.ai[0]} tick={ticks}");
            }
            if (ticks == CollapseStart) {
                Report("Pantheon IV");
                count = partialFrames = updateCount = 0;
                timestamp = drawTime = updateTime = 0;
                if (bossPresent) boss.life = boss.lifeMax / 20;
            }
            if (ticks == FightEnd) {
                Report("Pantheon V");
                if (bossPresent && boss.dontTakeDamage) throw new Exception("Core never opened");
                Log($"Boss active={boss.active} phase={boss.ai[0]} mode={GCSettings.LatencyMode}");
                if (bossPresent) boss.active = false;
            }
        }
        if (ticks == FightEnd + 50) restored = GCSettings.LatencyMode == latency;
        if (ticks != End) return;
        Log($"renders={renderFrames} ticks={ticks} combatGC={sawCombatGc} restored={restored}");
        int core = ModLoader.GetMod("IEoRP").Find<ModItem>("PantheonEclipseCore").Type;
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(r => !r.Disabled && r.createItem.type == core).ToArray();
        bool vanillaRecipe = recipes.Length == 1 &&
            recipes[0].requiredItem is [{ type: ItemID.LunarBar, stack: 20 }] &&
            recipes[0].requiredTile.Contains(TileID.LunarCraftingStation);
        Log((string)ModLoader.GetMod("IEoOC").Call("WorldAudit"));
        Log($"recipes={recipes.Length} vanillaRecipe={vanillaRecipe} ticks={ticks}");
        try {
            var item = new Item(ModLoader.GetMod("SOTS").Find<ModItem>("ChallengerRing").Type);
            var copy = item.Clone();
            CheckArray(item.ModItem, copy.ModItem, "GemDisabled");
            var global = ModLoader.GetMod("Redemption").GetContent<GlobalItem>().Single(g => g.Name == "ElementalItem");
            CheckArray(global, global.Clone(item, copy), "AddElement");
            foreach (var (mod, name, field) in new[] {
                ("Daybreak", "ItemDataProviderImpl", "<DataProviders>k__BackingField"),
                ("ImproveGame", "ImprovePrefixItem", "Prefixs")
            }) {
                var instance = ModLoader.GetMod(mod).GetContent<GlobalItem>().Single(g => g.Name == name);
                CheckSeparate(instance, instance.Clone(item, copy), field);
            }
            foreach (var (mod, name, field) in new[] {
                ("ImproveGame", "LiquidWand", "CanInfiniteUse"),
                ("ImproveGame", "SpaceWand", "_syncRunner"),
                ("ImproveGame", "CreateWand", "_cachedMaterialSources"),
                ("InfernumMode", "SakuraBloom", "LoveSparkles")
            }) {
                var source = new Item(ModLoader.GetMod(mod).Find<ModItem>(name).Type);
                var clone = source.Clone();
                CheckSeparate(source.ModItem, clone.ModItem, field);
                if (name == "LiquidWand") CheckSeparate(source.ModItem, clone.ModItem, "_syncRunner");
            }
            var badIcons = ModLoader.Mods.Where(m => m.Name is not ("ModLoader" or "ClientQA") &&
                (m.SmallModIcon?.IsLoaded != true || m.SmallModIcon.Value.Width != 30 || m.SmallModIcon.Value.Height != 30 ||
                 m.ModIcon?.IsLoaded != true || m.ModIcon.Value.Width != 80 || m.ModIcon.Value.Height != 80)).ToArray();
            if (badIcons.Length > 0) throw new InvalidDataException("Icons " + string.Join(", ", badIcons.Select(m => m.Name)));
            Log("verified both icon sizes");
            foreach (int i in new[] { 12, 13, 14, 24, 25, 55, 225, 226, 227, 277, 278, 279 }) {
                Main.instance.LoadBackground(i);
                if (Main.backgroundWidth[i] <= 0 || Main.backgroundHeight[i] <= 0)
                    throw new InvalidDataException("Uninitialized background dimensions " + i);
            }
            Log("verified 12 background sizes");
            CheckWeaponOutUnload();
            if (!sampled) Log("FAIL profiler did not produce both update and draw samples");
            if (bossPresent && sawCombatGc && restored && sampled && vanillaRecipe && ModLoader.Mods.Length == 90
                && CheckFinalEntry()) Log("PASS");
        }
        catch (Exception ex) { Log("FAIL " + ex); }
        Main.instance.Exit();
    }

    private void CheckWeaponOutUnload()
    {
        var code = ModLoader.GetMod("WeaponOutLite").Code;
        var field = code.GetType("WeaponOutLite.WeaponOutLite", true)!
            .GetField("ClientConfig", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        var renderer = code.GetType("WeaponOutLite.Common.Players.WeaponOutPlayerRenderer", true)!;
        var visible = renderer.GetProperty("IsShowingHeldItem")!;
        ModPlayer? player = null;
        foreach (var m in Main.LocalPlayer.ModPlayers)
            if (m.GetType() == renderer) { player = m; break; }
        if (player == null) throw new InvalidDataException("Missing WeaponOutLite renderer");
        object config = field.GetValue(null) ?? throw new InvalidDataException("No WeaponOutLite config in game");
        bool before = (bool)visible.GetValue(player)!;
        try {
            field.SetValue(null, null);
            visible.SetValue(player, true);
            if ((bool)visible.GetValue(player)!) throw new InvalidDataException("Weapon drawn after unload");
        }
        finally { field.SetValue(null, config); }
        if (before != (bool)visible.GetValue(player)!) throw new InvalidDataException("Weapon state changed");
        Log("WeaponOutLite null config during unload OK");
    }

    private void CheckSeparate(object source, object copy, string name)
    {
        var type = source.GetType();
        while (type != null) {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) { type = type.BaseType; continue; }
            if (field.GetValue(copy) == null || ReferenceEquals(field.GetValue(source), field.GetValue(copy)))
                throw new InvalidDataException(name);
            Log($"independent clone {source.GetType().Name}.{name}");
            return;
        }
        throw new MissingFieldException(name);
    }

    private void CheckArray(object source, object copy, string name)
    {
        var field = source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        if (field.GetValue(source) is not bool[] a || field.GetValue(copy) is not bool[] b ||
            ReferenceEquals(a, b) || !a.SequenceEqual(b)) throw new InvalidDataException(name);
        Log($"independent clone {source.GetType().Name}.{name}");
    }
}
