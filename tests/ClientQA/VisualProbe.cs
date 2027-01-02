using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Audio;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria;
using Terraria.ModLoader;
using Terraria.Localization;
using ReLogic.Content;

namespace ClientQA;

// This test mod never loads a player or a world. It runs only in the throwaway
// profile created by test_visuals.py, even if installed by mistake elsewhere.
public sealed class VisualProbe : ModSystem
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly string folder = Environment.GetEnvironmentVariable("IEO_TEST_SAVE") ?? "";
    private int frames;
    private int warmupFrames;
    private RenderTarget2D? previous;
    private bool resized;
    private bool finished;

    public override void PostSetupContent()
    {
        if (!Main.dedServ && folder.Length > 0 && Path.GetFullPath(Main.SavePath) == Path.GetFullPath(folder)) {
            Main.OnPreDraw += PrepareBackground;
            Main.OnPostDraw += Frame;
        }
    }

    // Exercise the real render path without taking OS focus from the user.
    private void PrepareBackground(GameTime time)
    {
        if (Main.hasFocus || !Main.gameMenu || Main.menuMode != 0 ||
            !ModLoader.TryGetMod("IEoL", out var light)) return;
        var coordinator = light.Code.GetType("IEoL.Compatibility.RenderCoordinator", true)!;
        Main.hasFocus = true;
        try { coordinator.GetMethod("Prepare", Static)!.Invoke(null, [time]); }
        finally { Main.hasFocus = false; }
    }

    public override void Unload()
    {
        Main.OnPreDraw -= PrepareBackground;
        Main.OnPostDraw -= Frame;
    }
    private void Log(string value) => File.AppendAllText(Path.Combine(folder, "result.txt"), value + "\n");

    private void Capture(string name)
    {
        var g = Main.instance.GraphicsDevice;
        // A graphics mod can still own the destination at OnPostDraw.
        var targets = g.GetRenderTargets();
        var target = targets.Length > 0 ? targets[0].RenderTarget as RenderTarget2D : null;
        int w = target?.Width ?? g.PresentationParameters.BackBufferWidth;
        int h = target?.Height ?? g.PresentationParameters.BackBufferHeight;
        var pixels = new Color[w * h];
        if (target != null) target.GetData(pixels);
        else g.GetBackBufferData(pixels);
        if (!pixels.Any(c => c.R > 100 || c.G > 100 || c.B > 100) &&
            name is "battery" or "main" && ModLoader.TryGetMod("IEoL", out var light)) {
            var renderer = light.Code.GetType("IEoL.Menu.BlackHoleRenderer", true)!;
            var scene = (RenderTarget2D)renderer.GetField("output", Static)!.GetValue(null)!;
            Log($"Blank {name} backbuffer, capturing the menu scene before labels");
            w = scene.Width;
            h = scene.Height;
            pixels = new Color[w * h];
            scene.GetData(pixels);
        }
        if (!pixels.Any(c => c.R > 100 || c.G > 100 || c.B > 100))
            throw new Exception($"Blank {name} capture, {targets.Length} targets");
        for (int i = 0; i < pixels.Length; i++) pixels[i].A = 255;
        using var img = new Texture2D(g, w, h);
        img.SetData(pixels);
        using var f = File.Create(Path.Combine(folder, name + ".png"));
        img.SaveAsPng(f, w, h);
    }

    private void Frame(GameTime time)
    {
        if (!Main.gameMenu) return;
        bool modal = Main.MenuUI.CurrentState?.GetType().Name == "SafeBootModalUI";
            if (!modal && Main.menuMode != 0 || ++frames < 36) return;
            // Let the shader progress overlay finish before capturing the footer.
            if (!modal && frames == 36 && warmupFrames++ < 600) {
                var warmup = ModLoader.GetMod("IEoOC").Code.GetType("IEoOC.Optimization.ShaderTextureWarmup", true)!;
                if (((System.Collections.ICollection)warmup.GetField("Work", Static)!.GetValue(null)!).Count > 0) {
                    frames--;
                    return;
                }
            }
        try {
            if (frames == 36 && Environment.GetEnvironmentVariable("IEO_TEST_RELOAD") == "1") {
                const string key = "ClientQA.Reloads";
                // Keep only weak references and framework types across mod load contexts.
                var previousLoads = AppDomain.CurrentDomain.GetData(key) as List<Dictionary<string, WeakReference>> ?? [];
                CheckRenderEvents();
                if (previousLoads.Count < 3) {
                    previousLoads.Add(ModLoader.Mods.ToDictionary(m => m.Name, m => new WeakReference(m)));
                    AppDomain.CurrentDomain.SetData(key, previousLoads);
                    Log("Reload requested");
                    Main.OnPostDraw -= Frame;
                    typeof(ModLoader).GetMethod("Reload", Static)!.Invoke(null, null);
                    return;
                }
                if (!resized) {
                    Log("Render subscriptions OK");
                    resized = true;
                    frames = 0;
                    Main.SetDisplayMode(1120, 720, false);
                    return;
                }
                var mod = ModLoader.GetMod("EbonianMod");
                var target = (RenderTarget2D)mod.GetType().GetField("blurrender")!.GetValue(mod)!;
                if (target.IsDisposed || Main.screenWidth != 1120 || target.Width != Main.screenWidth || target.Height != Main.screenHeight)
                    throw new Exception($"Unexpected blur target {target.Width}x{target.Height}");
                Log("Resize OK");
                AppDomain.CurrentDomain.SetData(key, null);
                for (int i = 0; i < 3; i++) {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
                foreach (var generation in previousLoads) {
                    var remaining = generation.Where(pair => pair.Value.IsAlive).Select(pair => pair.Key).ToArray();
                    Log("Retained instances " + remaining.Length + " " + string.Join(", ", remaining));
                    if (remaining.Any(name => name is "IEoRP" or "IEoOC" or "IEoL" or "IEoRu" or "EbonianMod" or "StructureHelper"))
                        throw new Exception("Unexpected retained instances after reload: " + string.Join(", ", remaining));
                }
            }
            if (!modal && ModLoader.TryGetMod("IEoL", out var test) && !PowerCycle(test)) return;
            finished = true;
            VerifyMenuHooks();
            Log("Menu " + MenuLoader.CurrentMenu.FullName);
            if (!modal && Main.screenWidth >= 1280 && MenuLoader.CurrentMenu.DisplayName.Contains('\n'))
                throw new Exception("Unexpected theme wrap on a wide menu");
            if (!MenuLoader.CurrentMenu.DisplayName.Contains("Infernal Eclipse of Ragnarok Pantheon"))
                throw new Exception("Unexpected menu name " + MenuLoader.CurrentMenu.DisplayName);
            Log("Modal " + modal);
            Log("Roster " + ModLoader.Mods.Count(m => m.Name is not ("ModLoader" or "ClientQA")));
            Log("Translations " + (ModLoader.HasMod("IEoRu") && ModLoader.HasMod("CalamityRuTranslate") &&
                ModLoader.HasMod("NoxusBossRu")));
            Log(Language.GetTextValue("Mods.IEoRP.Items.PantheonCodex.DisplayName"));
            if (ModLoader.TryGetMod("IEoL", out var light)) {
                Log("Packs " + ((System.Collections.ICollection)light.Call("ResourcePacks")).Count);
                Log("Graphics " + ((System.Collections.IDictionary)light.Call("GraphicsMods")).Count);
                var profile = light.Call("Capabilities");
                Log("Profile " + profile);
                Log("DeckPreset " + (profile is (.5f, 30, _, true, _)));
                var renderer = light.Code.GetType("IEoL.Menu.BlackHoleRenderer", true)!;
                foreach (var field in new[] { "failed", "basic", "ready" })
                    Log(field + " " + renderer.GetField(field, Static)!.GetValue(null));
            }
            Capture(modal ? "safe" : "main");
            if (!modal) RewardProbe.Verify(Log);
            if (!modal) ExercisePanels();
            CheckAudio(modal);
            var oc = ModLoader.GetMod("IEoOC");
            Log("Report " + oc.Call("Report"));
            if (modal) {
                if (Environment.GetEnvironmentVariable("IEO_TEST_SAFE") != "1" ||
                    File.Exists(Path.Combine(folder, "reset")))
                    throw new Exception("Unexpected or repeated Safe Boot");
                File.WriteAllText(Path.Combine(folder, "reset"), "");
                var guard = oc.Code.GetType("IEoOC.Protection.SafeBootGuard", true)!;
                guard.GetMethod("ResetAndReload", Static)!.Invoke(null, null);
                if (Main.menuMode != 10006) throw new Exception("Safe Boot did not request reload");
                Log("Reset requested");
                Main.OnPostDraw -= Frame;
                finished = false;
                return;
            }
            CheckRelease(oc);
            Log("PASS");
        }
        catch (Exception ex) {
            finished = true;
            Log(ex.ToString());
        }
        finally {
            if (finished) {
                Main.OnPostDraw -= Frame;
                Main.instance.Exit();
            }
        }
    }

    private void CheckRenderEvents()
    {
        bool valid = true;
        foreach (var (name, mod) in new[] {
            ("OnResolutionChanged", "IEoL"),
            ("OnRenderTargetsReleased", "IEoL"),
            ("OnResolutionChanged", "EbonianMod"),
            ("OnRenderTargetsReleased", "CalamityHunt"),
            ("OnRenderTargetsInitialized", "CalamityHunt")
        }) {
            var field = typeof(Main).GetField(name, Static)!;
            var handlers = ((Delegate?)field.GetValue(null))?.GetInvocationList() ?? [];
            var assemblies = handlers.Select(d => d.Method.Module.Assembly)
                .Where(a => a.GetName().Name == mod).ToArray();
            int current = assemblies.Count(a => a == ModLoader.GetMod(mod).Code);
            Log($"{mod} {name} current={current} stale={assemblies.Length - current}");
            valid &= current == 1 && assemblies.Length == 1;
        }
        if (!valid) throw new Exception("Stale or missing render event subscriptions");
    }

    private void CheckDifficultyButtons()
    {
        var cal = ModLoader.GetMod("CalamityMod").Code;
        var tiers = (System.Collections.IList)cal.GetType("CalamityMod.Systems.DifficultyModeSystem", true)!
            .GetField("DifficultyTiers")!.GetValue(null)!;
        var last = (Array)tiers[tiers.Count - 1]!;
        var mode = last.GetValue(0)!;
        if (last.Length != 1 || mode.GetType().Name != "PantheonDifficulty")
            throw new Exception("Missing separate Pantheon tier");
        foreach (string key in new[] { "Texture", "TextureDisabled", "OutlineTexture" }) {
            var asset = (Asset<Texture2D>)mode.GetType().GetProperty(key)!.GetValue(mode)!;
            asset.Wait?.Invoke();
            if (asset.Value.Width != 74) throw new Exception("Unexpected difficulty icon " + key);
            if (key == "TextureDisabled") {
                var pixels = new Color[asset.Value.Width * asset.Value.Height];
                asset.Value.GetData(pixels);
                if (!pixels.Any(p => p.A > 0) || pixels.Any(p => p.R != p.G || p.G != p.B))
                    throw new Exception("Disabled Pantheon icon must be grayscale");
            }
        }
        // A normal player has already selected a character before this screen opens.
        var saved = Main.ActivePlayerFileData;
        Terraria.GameContent.UI.States.UIWorldCreation page;
        try {
            Main.ActivePlayerFileData = new Terraria.IO.PlayerFileData { Player = new Player() };
            page = new Terraria.GameContent.UI.States.UIWorldCreation();
            EclipseMenuProbe.Check(page, folder, Log);
        }
        finally { Main.ActivePlayerFileData = saved; }
        page.Recalculate();
        var row = Descendants(page).OfType<Terraria.GameContent.UI.Elements.GroupOptionButton<bool>>()
            .Single(button => button.Description?.Key == "Mods.IEoRP.PantheonMode.Summary");
        var rect = row.GetDimensions().ToRectangle();
        if (rect.Width < 400 || rect.Height < 30 ||
            row.Parent.Children.Any(s => s != row && s.GetDimensions().ToRectangle().Intersects(rect)))
            throw new Exception("Invalid Pantheon button layout " + rect);
        row.LeftClick(new Terraria.UI.UIMouseEvent(row, rect.Center.ToVector2()));
        var field = page.GetType().GetField("_optionDifficulty", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
        if (!row.IsSelected || field.GetValue(page)?.ToString() != "Master")
            throw new Exception("Pantheon did not select Master");
        var expert = row.Parent.Children.Single(b => b.GetType().GetProperty("OptionValue")?.GetValue(b)?.ToString() == "Expert");
        expert.LeftMouseDown(new Terraria.UI.UIMouseEvent(expert, Vector2.Zero));
        if (row.IsSelected || field.GetValue(page)?.ToString() != "Expert")
            throw new Exception("Pantheon selection survived vanilla button press");
        Log($"Pantheon tier and world creation OK {rect} {row.Description.Value}");

        static IEnumerable<Terraria.UI.UIElement> Descendants(Terraria.UI.UIElement root)
        {
            foreach (var child in root.Children) {
                yield return child;
                foreach (var item in Descendants(child)) yield return item;
            }
        }
    }

    private void VerifyMenuHooks()
    {
        var footer = ModLoader.GetMod("IEoRP").Code.GetType("IEoRP.Menu.MenuFooter", true)!;
        var label = (string)footer.GetField("LastLabel", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        if (!label.StartsWith(Main.versionNumber + ", ") || !label.EndsWith(" 1.7.1"))
            throw new Exception("Unexpected menu footer: " + label);
        Log("Menu footer " + label);
        if (ModLoader.HasMod("InfernalEclipseAPI")) CheckDifficultyButtons();
        if (ModLoader.HasMod("TerrariaAmbience")) {
            if (string.IsNullOrWhiteSpace(Main.versionNumber) || Main.versionNumber.Contains("Terraria Ambience v"))
                throw new Exception("Unexpected menu version string: " + Main.versionNumber);
            Log("Menu version without Ambience: " + Main.versionNumber);
        }
        if (ModLoader.TryGetMod("ContinentOfJourney", out var journey)) {
            var clock = journey.GetType().GetMethod("On_Main_UpdateTime", BindingFlags.Instance | BindingFlags.NonPublic)!;
            int calls = 0;
            clock.Invoke(journey, [(On_Main.orig_UpdateTime)(() => calls++)]);
            if (calls != 1) throw new Exception("Menu clock callback count " + calls);
            Log("Menu clock OK");
        }
        if (ModLoader.TryGetMod("HomewardRagnarok", out var homeward)) {
            var keybinds = (System.Collections.Generic.IEnumerable<ModKeybind>)typeof(KeybindLoader)
                .GetProperty("Keybinds", Static)!.GetValue(null)!;
            var fullName = typeof(ModKeybind).GetProperty("FullName", BindingFlags.NonPublic | BindingFlags.Instance)!;
            const string name = "ContinentOfJourney/CoJDash";
            var key = keybinds.Single(k => (string)fullName.GetValue(k)! == name);
            var pressed = homeward.Code.GetType(homeward.Name +
                ".Mods.ContinentOfJourneyRebalance.Hooks.CoJServerHook", true)!
                .GetMethod("SafeJustPressed", Static)!.CreateDelegate<Func<ModKeybind, bool>>();
            var keys = Terraria.GameInput.PlayerInput.Triggers.JustPressed.KeyStatus;
            bool present = keys.Remove(name, out bool original);
            try {
                if (pressed(key)) throw new Exception("Missing hotkey reported as pressed");
                keys[name] = true;
                if (!pressed(key)) throw new Exception("Hotkey did not recover");
                Log("Homeward keybind OK");
            }
            finally {
                if (present) keys[name] = original;
                else keys.Remove(name);
            }
        }
        if (ModLoader.TryGetMod("PrettyRarities", out var pretty)) {
            var registry = pretty.Code.GetType("PrettyRarities.Graphics.Shaders.ShaderRegistry", true)!;
            var shaders = (System.Collections.IDictionary)registry.GetProperty("ShaderLookupTable", Static)!.GetValue(null)!;
            if (shaders.Count != 6) throw new Exception("Unexpected shader count " + shaders.Count);
            Log("Rarity shaders " + shaders.Count);
        }
    }

    private void CheckRelease(Mod oc)
    {
        var p = Main.LocalPlayer;
        var held = p.inventory[0];
        var before = (held.type, held.stack, held.prefix);
        p.isControlledByFilm = p.frozen = p.stoned = p.webbed = p.noItems = Main.blockInput = true;
        var manager = oc.Code.GetType("IEoOC.Protection.UnstuckFightManager", true)!;
        manager.GetMethod("Release", Static)!.Invoke(null, null);
        var after = p.inventory[0];
        if (p.isControlledByFilm || p.frozen || p.stoned || p.webbed || p.noItems || Main.blockInput ||
            Main.screenPosition != p.Center - new Vector2(Main.screenWidth, Main.screenHeight) / 2 ||
            (after.type, after.stack, after.prefix) != before)
            throw new Exception("Unstuck release failed");
        Log("Camera and inventory OK");
    }

    private void CheckAudio(bool safe)
    {
        var rp = ModLoader.GetMod("IEoRP");
        bool light = ModLoader.TryGetMod("IEoL", out var visuals);
        if (!SoundEngine.IsAudioSupported) {
            if (rp.Call("MenuMusic") is not -1 || visuals?.Call("PlayUI", "MenuClick") is true)
                throw new Exception("Unsupported audio was not bypassed");
            Log("Audio disabled safely");
            return;
        }
        int music = 0, effects = 0;
        foreach (Mod mod in ModLoader.Mods.Where(m => m.Name is "IEoRP" or "IEoL")) {
            foreach (string file in mod.GetFileNames().Where(f => f.EndsWith(".ogg", StringComparison.Ordinal))) {
                string path = mod.Name + "/" + file[..^4];
                if (file.StartsWith("Assets/Music/", StringComparison.Ordinal)) {
                    if (MusicLoader.GetMusicSlot(path) <= 0 || MusicLoader.GetMusic(path) == null)
                        throw new Exception("Missing music " + path);
                    music++;
                }
                else {
                    var effect = ModContent.Request<SoundEffect>(path, AssetRequestMode.ImmediateLoad).Value;
                    if (effect.Duration.TotalSeconds <= 0) throw new Exception("Empty sound " + path);
                    effects++;
                }
            }
        }
        string menu = light && !safe ? "IEoL/Assets/Music/BlackHoleMenu" : "IEoRP/Assets/Music/PantheonMenu";
        if (music != (light ? 7 : 6) || effects != (light ? 24 : 16) ||
            MenuLoader.CurrentMenu.Music != MusicLoader.GetMusicSlot(menu)) throw new Exception("Audio catalog/menu mismatch");
        Log($"Audio {music} tracks, {effects} effects");
        if (safe) return;
        if (visuals != null) {
            var config = visuals.Code.GetType("IEoL.Configs.VisualConfig", true)!;
            var instance = typeof(ModContent).GetMethod("GetInstance", Type.EmptyTypes)!
                .MakeGenericMethod(config).Invoke(null, null);
            var source = config.GetField("MenuMusic")!;
            var saved = source.GetValue(instance);
            try {
                source.SetValue(instance, Enum.Parse(source.FieldType, "Pantheon"));
                if (MenuLoader.CurrentMenu.Music != (int)rp.Call("MenuMusic"))
                    throw new Exception("Pantheon menu source failed");
                source.SetValue(instance, Enum.Parse(source.FieldType, "Terraria"));
                if (MenuLoader.CurrentMenu.Music != Terraria.ID.MusicID.MenuMusic)
                    throw new Exception("Terraria menu source failed");
                Log("Menu sources OK");
            }
            finally { source.SetValue(instance, saved); }
        }
        var scene = rp.GetContent<ModSceneEffect>().Single(s => s.Name == "PantheonMusicScene");
        var original = Main.npc[0];
        try {
            // Temporary in-memory slots in this isolated menu only. No NPC AI, world or packets.
            Main.gameMenu = false;
            {
                const string name = "PantheonBoss";
                var boss = new NPC();
                boss.SetDefaults(rp.Find<ModNPC>(name).Type);
                Main.npc[0] = boss;
                boss.target = Main.myPlayer;
                boss.active = true;
                if (visuals != null && ModLoader.HasMod("TerrariaAmbience")) {
                    var adapter = visuals.GetContent<ModSystem>().Single(s => s.Name == "AmbienceCompatSystem");
                    var field = adapter.GetType().GetField("gain", BindingFlags.NonPublic | BindingFlags.Instance)!;
                    var hooks = adapter.GetType().GetField("hooks", BindingFlags.NonPublic | BindingFlags.Instance)!;
                    if (hooks.GetValue(adapter) is not System.Collections.ICollection { Count: 4 })
                        throw new Exception("Missing TerrariaAmbience hooks");
                    float before = Main.ambientVolume;
                    for (int tick = 0; tick < 25; tick++) adapter.PostUpdateEverything();
                    if ((float)field.GetValue(adapter)! > .23f) throw new Exception("No ambient ducking");
                    boss.active = false;
                    for (int tick = 0; tick < 150; tick++) adapter.PostUpdateEverything();
                    if ((float)field.GetValue(adapter)! < .99f || Main.ambientVolume != before)
                        throw new Exception("Ambient release or slider failed");
                    boss.active = true;
                    Log("Ambience ducking OK");
                }
                for (int i = 1; i <= 5; i++) {
                    boss.ai[0] = i;
                    var title = "PantheonBossPhase" + i;
                    if (!scene.IsSceneEffectActive(Main.LocalPlayer) || scene.Priority != SceneEffectPriority.BossHigh ||
                        scene.Music != MusicLoader.GetMusicSlot("IEoRP/Assets/Music/" + title))
                        throw new Exception("Wrong music " + name + " " + i);
                }
                boss.active = false;
            }
            if (scene.IsSceneEffectActive(Main.LocalPlayer)) throw new Exception("Stale boss music");
            Log("Audio scenes OK");
            if (!ModLoader.HasMod("TerrariaAmbience")) {
                var style = new SoundStyle("IEoRP/Assets/Sounds/EclipsePulse") { MaxInstances = 0 };
                var point = Main.Camera.Center;
                if (!SoundEngine.PlaySound(style, point).IsValid || SoundEngine.PlaySound(style, point).IsValid ||
                    SoundEngine.PlaySound(style with { Identifier = "far" }, point + new Vector2(2800, 0)).IsValid)
                    throw new Exception("Channel admission failed");
                var cue = new SoundStyle("IEoRP/Assets/Sounds/EclipseTelegraph") { Volume = .7f, MaxInstances = 0 };
                for (int i = 0; i < 2; i++)
                    if (!SoundEngine.TryGetActiveSound(SoundEngine.PlaySound(cue, point), out var active) ||
                        active.Style.Volume != cue.Volume) throw new Exception("Protected telegraph lost");
                Log("Audio channels OK");
                // Simulate tML's unsupported-device result for synchronous calls
                // in the test child. Restore before the next game update.
                var support = typeof(SoundEngine).GetProperty(nameof(SoundEngine.IsAudioSupported))!;
                try {
                    support.SetValue(null, false);
                    if (rp.Call("MenuMusic") is not -1 || visuals?.Call("PlayUI", "SafeBootAlert") is true ||
                        scene.IsSceneEffectActive(Main.LocalPlayer))
                        throw new Exception("Unsupported audio was not bypassed");
                    Log("No-device fallback OK");
                }
                finally { support.SetValue(null, true); }
            }
        }
        finally {
            Main.npc[0] = original;
            Main.gameMenu = true;
        }
    }

    private long menuStart;

    private void CheckHorizon(RenderTarget2D? target)
    {
        if (target == null) throw new Exception("Missing menu target");
        int w = target.Width, h = target.Height;
        Color[] pixels = new Color[w * h];
        target.GetData(pixels);
        int rim = 0, upperArc = 0, lowerArc = 0, glare = 0;
        long hot = 0, cold = 0;
        int crimson = 0;
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                float dx = (x + .5f - w * .5f) / h, dy = (y + .5f - h * .5f) / h;
                float r = dx * dx + dy * dy;
                var c = pixels[y * w + x];
                if (r <= .313f * .313f && c != Color.Black)
                    throw new Exception($"Leaking horizon at {x},{y} {c}");
                if (r >= .315f * .315f && r <= .320f * .320f && c.R > 195) rim++;
                // Compare equal areas along the tilted disk, outside the photon ring.
                if (Math.Abs(dx) is > .36f and < .69f && Math.Abs(dy + .14f * dx) < .065f) {
                    if (dx < 0) hot += c.G;
                    else {
                        cold += c.G;
                        if (c.R > 40 && c.R > 3 * c.G) crimson++;
                    }
                }
                if (dx < -.10f && dx > -.32f && c.G > 55) {
                    if (dy < -.32f) upperArc++;
                    if (dy > .32f) lowerArc++;
                }
                if (Math.Abs(dx) > .62f && Math.Abs(dy) > .39f && c.R > 180) glare++;
            }
        }
        if (rim < h) throw new Exception("Photon ring missing or off centre");
        if (upperArc < h || lowerArc < h) throw new Exception("Missing lensed disk");
        if (glare > w * h / 500) throw new Exception("Excessive light in outer sky");
        if (hot <= 3 * cold || crimson < h / 3)
            throw new Exception("Missing colour shift across the disk");
        Log($"Opaque horizon {w}x{h}");
    }

    // Change the test client's cached reading only. Never change OS settings.
    private bool PowerCycle(Mod light)
    {
        var detector = light.Code.GetType("IEoL.Core.PowerProfileDetector", true)!;
        var renderer = light.Code.GetType("IEoL.Menu.BlackHoleRenderer", true)!;
        var target = renderer.GetField("output", Static)!.GetValue(null) as RenderTarget2D;
        if (frames == 36) {
            CheckHorizon(target);
            detector.GetField("next", Static)!.SetValue(null, long.MaxValue);
            detector.GetField("cached", Static)!.SetValue(null, (bool?)true);
            return false;
        }
        if (frames == 42) {
            Log("Battery " + renderer.GetField("basic", Static)!.GetValue(null));
            CheckHorizon(target);
            Capture("battery");
            previous = target;
            detector.GetMethod("Clear", Static)!.Invoke(null, null);
            var coordinator = light.Code.GetType("IEoL.Compatibility.RenderCoordinator", true)!;
            coordinator.GetMethod("Invalidate", Static)!.Invoke(null, null);
        }
        if (frames < 48) return false;
        if (frames == 48) menuStart = System.Diagnostics.Stopwatch.GetTimestamp();
        if (frames < 168) return false;
        Log($"Menu FPS {120 / System.Diagnostics.Stopwatch.GetElapsedTime(menuStart).TotalSeconds:F1} (120 draws)");
        CheckHorizon(target);
        Log("Released " + (previous is { IsDisposed: true } && target is { IsDisposed: false }));
        return true;
    }

    // Isolated client only. Restore every temporary reference before the next menu update.
    private void CheckRibbons(Mod rp)
    {
        var scene = rp.Code.GetType("IEoRP.Common.Systems.EclipseScene", true)!.GetField("Current", Static)!;
        var system = rp.GetContent<ModSystem>().Single(s => s.Name == "EclipseRibbons");
        var npc = new NPC();
        npc.SetDefaults(rp.Find<ModNPC>("PantheonBoss").Type);
        npc.active = true;
        npc.ai[0] = 4;
        npc.ai[1] = 425;
        npc.ai[2] = Main.screenPosition.X + Main.screenWidth / 2;
        npc.ai[3] = Main.screenPosition.Y + Main.screenHeight / 2;
        var previous = scene.GetValue(null);
        var saved = Main.projectile.Take(140).ToArray();
        try {
            scene.SetValue(null, npc.ModNPC);
            for (int i = 0; i < saved.Length; i++) {
                var shot = new Projectile();
                shot.SetDefaults(rp.Find<ModProjectile>("EclipseBolt").Type);
                shot.active = true;
                shot.timeLeft = 260 - i;
                shot.ai[0] = i * .72f;
                shot.ai[1] = 12;
                shot.Center = new Vector2(npc.ai[2], npc.ai[3]);
                shot.ModProjectile.GetType().GetField("Origin", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(shot.ModProjectile, shot.Center);
                if (i >= 42) shot.Center += shot.ai[0].ToRotationVector2() * (i - 42) * 12;
                Main.projectile[i] = shot;
            }
            long bytes = 0;
            for (int i = 0; i < 40; i++) {
                long before = GC.GetAllocatedBytesForCurrentThread();
                system.PostDrawTiles();
                if (i >= 8) bytes += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Log($"Ribbons draw bytes for 32 frames at 140 bolts {bytes}");
            if (bytes != 0) throw new Exception("Ribbons allocated in the warmed draw path");
            var sceneType = scene.DeclaringType!;
            if (sceneType.GetField("filterLoaded", Static)!.GetValue(null) is true) {
                var blade = sceneType.GetField("blade", Static)!;
                try {
                    blade.SetValue(null, Main.projectile[45].ModProjectile);
                    Filters.Scene["IEoRP:DimensionSlash"].GetShader().Apply();
                    Log("DimensionSlash applied");
                }
                finally { blade.SetValue(null, null); }
                // Render a calibration grid twice with the actual client filter. A
                // painted disk alone cannot change the coordinates of the grid.
                var bending = sceneType.GetField("bending", Static)!;
                var fx = rp.Assets.Request<Effect>("Assets/Effects/DimensionSlash", AssetRequestMode.ImmediateLoad).Value;
                var device = Main.instance.GraphicsDevice;
                int w = Main.screenWidth, h = Main.screenHeight;
                var targets = device.GetRenderTargets();
                using var surface = new RenderTarget2D(device, w, h);
                using var grid = new Texture2D(device, w, h);
                var pattern = new Color[w * h];
                for (int i = 0; i < pattern.Length; i++)
                    pattern[i] = i % w % 16 < 2 || i / w % 16 < 2 ? Color.White : Color.Black;
                grid.SetData(pattern);
                Color[] Sample(bool enabled) {
                    bending.SetValue(null, enabled);
                    device.SetRenderTarget(surface);
                    Filters.Scene["IEoRP:DimensionSlash"].GetShader().Apply();
                    Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp,
                        DepthStencilState.None, RasterizerState.CullNone, fx);
                    try { Main.spriteBatch.Draw(grid, Vector2.Zero, Color.White); }
                    finally { Main.spriteBatch.End(); }
                    var pixels = new Color[w * h];
                    surface.GetData(pixels);
                    device.SetRenderTargets(targets);
                    return pixels;
                }
                try {
                    var flat = Sample(false);
                    var bent = Sample(true);
                    if (!flat.SequenceEqual(pattern)) throw new Exception("Filter changed the disabled grid");
                    int moved = 0;
                    for (int i = 0; i < flat.Length; ++i) {
                        if (flat[i] == bent[i]) continue;
                        if (i % w < 2 || i % w >= w - 2 || i / w < 2 || i / w >= h - 2)
                            throw new Exception("Lens moved the screen border");
                        moved++;
                    }
                    Log($"Gravity grid changed {moved} pixels, boundary stable");
                    if (moved < w * h / 60) throw new Exception("Missing live scene refraction");
                    npc.ai[1] += 19;
                    var later = Sample(true);
                    npc.ai[1] -= 19;
                    if (bent.SequenceEqual(later)) throw new Exception("Static gravity lens");
                }
                finally {
                    bending.SetValue(null, false);
                    device.SetRenderTargets(targets);
                    Filters.Scene["IEoRP:DimensionSlash"].GetShader().Apply();
                }
            }
            // DrawBG can expose a logical 1920x1080 to CustomSky while the
            // active surface is 2560x1440. Check the actual outermost pixels.
            void CheckSky()
            {
                var device = Main.instance.GraphicsDevice;
                var targets = device.GetRenderTargets();
                var sky = SkyManager.Instance["IEoRP:StarGate"];
                var reduced = sceneType.GetField("basicSky", Static)!;
                var original = reduced.GetValue(null);
                int width = Main.screenWidth, height = Main.screenHeight;
                using var surface = new RenderTarget2D(device, 2560, 1440);
                var border = new Color[2560];
                try {
                    sky.Activate(npc.Center);
                    foreach (bool low in new[] { false, true }) {
                        reduced.SetValue(null, low);
                        device.SetRenderTarget(surface);
                        Main.screenWidth = 1920;
                        Main.screenHeight = 1080;
                        device.Clear(Color.Magenta);
                        Main.spriteBatch.Begin();
                        try { sky.Draw(Main.spriteBatch, float.MinValue, 1f); }
                        finally { Main.spriteBatch.End(); }
                        foreach (int y in new[] { 0, 720, 1439 }) {
                            surface.GetData(0, new Rectangle(0, y, 2560, 1), border, 0, 2560);
                            if (border.Any(c => c == Color.Magenta))
                                throw new Exception($"Incomplete sky at y={y}, reduced={low}");
                        }
                    }
                    Log("Full sky 2560x1440 with 1920x1080 logical size OK");
                }
                finally {
                    Main.screenWidth = width;
                    Main.screenHeight = height;
                    reduced.SetValue(null, original);
                    device.SetRenderTargets(targets);
                    sky.Reset();
                }
            }
            CheckSky();
            void Render(string name)
            {
                Main.instance.GraphicsDevice.Clear(new Color(17, 15, 32));
                var sky = SkyManager.Instance["IEoRP:StarGate"];
                sky.Activate(npc.Center);
                Main.spriteBatch.Begin();
                try { sky.Draw(Main.spriteBatch, 0, float.MaxValue); }
                finally {
                    Main.spriteBatch.End();
                    sky.Reset();
                }
                system.PostDrawTiles();
                Main.instance.LoadNPC(npc.type);
                Main.spriteBatch.Begin();
                try {
                    npc.ModNPC.PreDraw(Main.spriteBatch, Main.screenPosition, Color.White);
                    foreach (var shot in Main.ActiveProjectiles) {
                        if (shot.ModProjectile?.Mod != rp) continue;
                        var color = Color.White;
                        shot.ModProjectile.PreDraw(ref color);
                    }
                }
                finally { Main.spriteBatch.End(); }
                if (npc.BossBar != null || npc.GetBossHeadTextureIndex() < 0)
                    throw new Exception("Keeper must use the common Terraria boss bar");
                if (npc.ai[0] == 1) {
                    Main.spriteBatch.Begin();
                    try { sceneType.GetMethod("Opening", Static)!.Invoke(null, [npc.ModNPC]); }
                    finally { Main.spriteBatch.End(); }
                }
                Capture(name);
            }

            var middle = new Vector2(npc.ai[2], npc.ai[3]);
            foreach (var shot in Main.projectile.Take(saved.Length)) shot.active = false;
            npc.Center = middle - new Vector2(0, 68);
            npc.ai[0] = 1;
            npc.ai[1] = 135;
            npc.life = npc.lifeMax;
            Render("pantheon-arrival");
            npc.ai[0] = 4;
            npc.ai[1] = 425;
            npc.life = npc.lifeMax / 5;
            npc.Center = middle + new Vector2(220, -168);
            npc.dontTakeDamage = false;
            for (int i = 0; i < saved.Length; i++)
                Main.projectile[i].active = i >= 32 && i < 104;
            Render("pantheon-ribbons");

            void Place(int slot, string form, Vector2 start, float angle, float speed, int age)
            {
                var shot = Main.projectile[slot];
                shot.active = true;
                var mod = shot.ModProjectile;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = mod.GetType();
                var shape = type.GetField("Shape", flags)!;
                shape.SetValue(mod, Enum.Parse(shape.FieldType, form));
                type.GetField("Origin", flags)!.SetValue(mod, start);
                shot.ai[0] = angle;
                shot.ai[1] = speed;
                shot.timeLeft = 218 - age;
                shot.Center = age <= 0 ? start : (Vector2)type.GetMethod("At", flags)!.Invoke(mod, [age])!;
            }

            foreach (var shot in Main.projectile.Take(saved.Length)) shot.active = false;
            npc.ai[0] = 3;
            npc.life = npc.lifeMax * 2 / 5;
            npc.ai[1] = 345;
            npc.Center = middle + new Vector2(0, -180);
            Place(0, "Laser", middle + new Vector2(-505, -250), 1.08f, 1420, 3);
            Place(1, "Laser", middle + new Vector2(505, -250), 2.06f, 1420, 3);
            Place(2, "Slash", middle + new Vector2(-720, 245), -.26f, 1580, -19);
            for (int i = 0; i < 7; i++)
                Place(3 + i, "Portal", middle + new Vector2(-556, 78), (i - 3) * .17f, 14, -12);
            Render("pantheon-lasers");
            foreach (var shot in Main.projectile.Take(saved.Length)) shot.active = false;
            npc.ai[0] = 5;
            npc.life = npc.lifeMax / 20;
            npc.ai[1] = 1112;
            npc.dontTakeDamage = true;
            for (int i = 0; i < 24; ++i)
                Place(i, "Bolt", middle, i * MathHelper.TwoPi / 24, 17, 15);
            Render("pantheon-nova");
            foreach (var shot in Main.projectile.Take(saved.Length)) shot.active = false;
            npc.ai[1] = 1230;
            npc.life = 0;
            npc.dontTakeDamage = false;
            if (npc.ModNPC.CheckDead() || npc.life != 1 || !npc.dontTakeDamage)
                throw new Exception("Missing death sequence");
            for (int tick = 1; tick <= 108; ++tick) {
                npc.ModNPC.AI();
                if (tick is 70 or 102) Render("pantheon-collapse-" + tick);
            }
        }
        finally {
            Array.Copy(saved, Main.projectile, saved.Length);
            scene.SetValue(null, previous);
        }
    }

    // Use real ModNPC draw methods without running AI.
    private void DrawEncounters(Mod rp)
    {
        const string keeper = "PantheonBoss";
        var device = Main.instance.GraphicsDevice;
        var view = device.Viewport;
        const float scale = .56f;
        float w = view.Width / scale, h = view.Height / scale;
        foreach (var name in new[] { "RuneRing", "Eye", "EclipseBolt" })
            rp.Assets.Request<Texture2D>("Assets/Boss/" + name, AssetRequestMode.ImmediateLoad);
        CheckRibbons(rp);
        device.Clear(new Color(17, 15, 32));
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(scale));
        try {
            for (int i = 0; i < 5; i++) {
                var npc = new NPC();
                npc.SetDefaults(rp.Find<ModNPC>(keeper).Type);
                Main.instance.LoadNPC(npc.type);
                npc.Center = new Vector2((i < 3 ? (i + .5f) / 3 : (i - 2) / 3f) * w, h * (i < 3 ? .24f : .67f));
                npc.ai[0] = i + 1;
                npc.ai[1] = 225 + i * 36;
                npc.dontTakeDamage = i == 4;
                npc.ModNPC.PreDraw(Main.spriteBatch, Vector2.Zero, Color.White);
                Utils.DrawBorderString(Main.spriteBatch, npc.TypeName, npc.Center + new Vector2(0, 183),
                    Color.White, .85f / scale, .5f);
            }
            var bolt = new Projectile();
            bolt.SetDefaults(rp.Find<ModProjectile>("EclipseBolt").Type);
            bolt.Center = Main.screenPosition + new Vector2(w * .25f, h * .92f);
            bolt.timeLeft = 242;
            bolt.ai[1] = w * .5f / 185;
            Color color = Color.White;
            bolt.ModProjectile.PreDraw(ref color);
        }
        finally { Main.spriteBatch.End(); }
        Capture("encounters");
    }

    private void CheckProfiler()
    {
        if (Main.playerInventory || Main.mapFullscreen || Main.hideUI)
            throw new Exception("HUD hidden");
        var hud = ModLoader.GetMod("IEoOC").Code.GetType("IEoOC.Diagnostics.MiniProfilerHUD", true)!;
        var rows = new (string, double, double, int)[5];
        for (int i = 0; i < rows.Length; i++) rows[i] = ("ProfilerTest", i + .01, i + .03, 100 + i);
        hud.GetField("Top", Static)!.SetValue(null, rows);
        hud.GetMethod("Refresh", Static)!.Invoke(null, null);
        var draw = hud.GetMethod("Draw", Static)!.CreateDelegate<Func<bool>>();
        long bytes = 0;
        for (int i = 0; i < 40; i++) {
            Main.spriteBatch.Begin();
            try {
                long before = GC.GetAllocatedBytesForCurrentThread();
                draw();
                if (i >= 8) bytes += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            finally { Main.spriteBatch.End(); }
        }
        Log("Profiler draw bytes for 32 frames " + bytes);
    }

    private void CheckProtections(Mod rp)
    {
        var oc = ModLoader.GetMod("IEoOC");
        var budget = oc.Code.GetType("IEoOC.Optimization.VisualNoiseBudgetSystem", true)!;
        var eligible = budget.GetMethod("Eligible", Static)!.CreateDelegate<Func<Projectile, bool>>();
        var shot = new Projectile { owner = Main.myPlayer, friendly = true, damage = 15,
            type = Terraria.ID.ProjectileID.WoodenArrowFriendly };
        if (!eligible(shot)) throw new Exception("No allied budget");
        shot.hostile = true;
        if (eligible(shot)) throw new Exception("Hostile effect dimmed");
        shot.hostile = false;
        shot.type = rp.Find<ModProjectile>("EclipseBolt").Type;
        if (eligible(shot)) throw new Exception("Telegraph dimmed");
        Log("Hostile and telegraph excluded");

        // Test a long, motionless stage on disposable NPC instances. No world slots or AI.
        var detector = oc.GetContent<GlobalNPC>().Single(g => g.Name == "UnkillableBossDetector");
        foreach (string key in new[] { "IEoRP/PantheonBoss", "NoxusBoss/NamelessDeityBoss",
                     "InfernumMode/BereftVassal", "FargowiltasSouls/MutantBoss", "CalamityMod/SupremeCalamitas" }) {
            if (!ModContent.TryFind<ModNPC>(key, out var modNpc)) continue;
            var n = new NPC();
            n.SetDefaults(modNpc.Type);
            n.boss = true;
            n.active = true;
            n.immortal = false;
            n.dontTakeDamage = modNpc.Mod == rp;
            n.life = n.lifeMax;
            n.Center = Main.LocalPlayer.Center + new Vector2(7000, 0);
            Vector2 start = n.Center;
            for (int tick = 0; tick < 1900; tick++) detector.PostAI(n);
            if (n.Center != start) throw new Exception("Scripted boss moved " + key);
            Log("No false recovery " + key);
        }
    }

    private void ExercisePanels()
    {
        var rp = ModLoader.GetMod("IEoRP");
        var ui = rp.Code.GetType("IEoRP.UI.PantheonCodexUI", true)!;
        Main.player[Main.myPlayer] = new Player { active = true, whoAmI = Main.myPlayer };
        Main.LocalPlayer.inventory[0].SetDefaults(rp.Find<ModItem>("EclipseScepter").Type);
        CheckProtections(rp);
        int width = Main.screenWidth, height = Main.screenHeight;
        var device = Main.instance.GraphicsDevice;
        var surface = device.PresentationParameters;
        var previousTargets = device.GetRenderTargets();
        using var uiSurface = new RenderTarget2D(device, surface.BackBufferWidth, surface.BackBufferHeight);
        var engine = ModLoader.GetMod("IEoOC");
        var type = engine.Code.GetType("IEoOC.Configs.InterfaceConfig", true)!;
        var config = typeof(ModContent).GetMethod("GetInstance", Static)!.MakeGenericMethod(type).Invoke(null, null);
        var theme = type.GetField("Theme")!;
        var original = theme.GetValue(config);
        // Match the logical bounds of a UI layer. Simulate both extremes
        // even on monitors where Terraria would clamp the scale to a lower value.
        try {
            device.SetRenderTarget(uiSurface);
            foreach (float scale in new[] { 1f, .5f, 2f }) {
                Main.screenWidth = (int)(surface.BackBufferWidth / scale);
                Main.screenHeight = (int)(surface.BackBufferHeight / scale);
                for (int tab = 0; tab < 2; tab++) {
                    ui.GetField("open", Static)!.SetValue(null, true);
                    ui.GetField("tab", Static)!.SetValue(null, tab);
                    Main.instance.GraphicsDevice.Clear(new Color(17, 15, 32));
                    Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                        DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(scale, scale, 1));
                    try { ui.GetMethod("Draw", Static)!.Invoke(null, null); }
                    finally { Main.spriteBatch.End(); }
                    Capture($"tab{tab}-{(int)(100 * scale)}");
                    if (tab == 0 && scale == 1) {
                        var style = engine.Code.GetType("IEoOC.Diagnostics.AdaptiveUIThemeProvider", true)!;
                        foreach (var name in new[] { "Vanilla", "DarkEclipse", "Auto" }) {
                            theme.SetValue(config, Enum.Parse(theme.FieldType, name));
                            Main.instance.GraphicsDevice.Clear(new Color(17, 15, 32));
                            Main.spriteBatch.Begin();
                            try { ui.GetMethod("Draw", Static)!.Invoke(null, null); }
                            finally { Main.spriteBatch.End(); }
                            bool dark = (bool)style.GetProperty("Dark", Static)!.GetValue(null)!;
                            Log($"Theme {name} dark={dark}");
                            if (name == "Vanilla" && dark || name == "DarkEclipse" && !dark)
                                throw new Exception("Theme override failed");
                            Capture("theme-" + name);
                        }
                    }
                }
            }
        }
        finally {
            device.SetRenderTargets(previousTargets);
            theme.SetValue(config, original);
            Main.screenWidth = width;
            Main.screenHeight = height;
        }
        if (!ModLoader.HasMod("BetterBossBarPlus")) DrawEncounters(rp);
        var profiler = ModLoader.GetMod("IEoOC").Code.GetType("IEoOC.Optimization.MiniProfilerSystem", true)!;
        profiler.GetMethod("Start", Static)!.Invoke(null, null);
        try {
            Log("Profiler " + profiler.GetProperty("Active", Static)!.GetValue(null));
            CheckProfiler();
        }
        finally { profiler.GetMethod("Stop", Static)!.Invoke(null, null); }
        if (profiler.GetProperty("Active", Static)!.GetValue(null) is not false)
            throw new Exception("Profiler hooks remain after Stop");
        if (ModLoader.TryGetMod("IEoRu", out var ru) && Language.ActiveCulture.Name == "ru-RU") {
            var logger = ru.Code.GetType("IEoRu.Core.UntranslatedKeyLogger", true)!;
            var toggle = logger.GetMethod("Toggle", Static)!;
            toggle.Invoke(null, [true]);
            try {
                const string key = "Mods.ClientQA.Sample";
                Language.GetOrRegister(key, () => "A \"quoted\" value\nwith another line");
                // Call the detoured entrypoint, even if the JIT inlined the static wrapper before Toggle.
                var get = typeof(LanguageManager).GetMethod("GetText", [typeof(string)])!
                    .CreateDelegate<Func<string, LocalizedText>>(LanguageManager.Instance);
                for (int i = 0; i < 10; i++) get(key);
                if (ru.Call("ExportMissing") is not true) throw new Exception("No HJSON export");
                string path = Path.Combine(folder, "IEoRu_Contributor_MissingKeys.hjson");
                if (File.ReadAllText(path).Split(key).Length != 2 || Hjson.HjsonValue.Load(path)[key] == null)
                    throw new Exception("Invalid or duplicate HJSON entry");
                Log("HJSON OK");
            }
            finally { toggle.Invoke(null, [false]); }
        }
        if (ModLoader.HasMod("RecipeBrowser"))
            Log("RecipeBrowser " + rp.Call("OpenRecipe", rp.Find<ModItem>("PantheonEclipseCore").Type));
    }
}
