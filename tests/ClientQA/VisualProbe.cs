using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Audio;
using Terraria.Audio;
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
    private RenderTarget2D? previous;
    private bool finished;

    public override void PostSetupContent()
    {
        if (!Main.dedServ && folder.Length > 0 && Path.GetFullPath(Main.SavePath) == Path.GetFullPath(folder))
            Main.OnPostDraw += Frame;
    }

    public override void Unload() => Main.OnPostDraw -= Frame;
    private void Log(string value) => File.AppendAllText(Path.Combine(folder, "result.txt"), value + "\n");

    private void Capture(string name)
    {
        var g = Main.instance.GraphicsDevice;
        int w = g.PresentationParameters.BackBufferWidth, h = g.PresentationParameters.BackBufferHeight;
        var pixels = new Color[w * h];
        g.GetBackBufferData(pixels);
        for (int i = 0; i < pixels.Length; i++) pixels[i].A = 255;
        using var img = new Texture2D(g, w, h);
        img.SetData(pixels);
        using var f = File.Create(Path.Combine(folder, name + ".png"));
        img.SaveAsPng(f, w, h);
    }

    private void Frame(GameTime time)
    {
        if (!Main.gameMenu || !Main.hasFocus) return;
        bool modal = Main.MenuUI.CurrentState?.GetType().Name == "SafeBootModalUI";
        if (!modal && Main.menuMode != 0 || ++frames < 36) return;
        try {
            if (!modal && ModLoader.TryGetMod("IEoL", out var test) && !PowerCycle(test)) return;
            finished = true;
            Log("Menu " + MenuLoader.CurrentMenu.FullName);
            Log("Modal " + modal);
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
            Capture("main");
            if (!modal) ExercisePanels();
            CheckAudio(modal);
            Log("Report " + ModLoader.GetMod("IEoOC").Call("Report"));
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
        if (music != (light ? 5 : 4) || effects != (light ? 18 : 10) ||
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
            foreach (var name in new[] { "PantheonBoss", "CinderAnchor", "TideAnchor", "AstralAnchor" }) {
                var boss = new NPC();
                boss.SetDefaults(rp.Find<ModNPC>(name).Type);
                Main.npc[0] = boss;
                boss.target = Main.myPlayer;
                boss.active = true;
                if (visuals != null && name == "CinderAnchor" && ModLoader.HasMod("TerrariaAmbience")) {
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
                for (int i = 1; i <= (name == "PantheonBoss" ? 4 : 3); i++) {
                    boss.ai[0] = i;
                    var title = name == "PantheonBoss" ? "PantheonBossPhase" + (i < 3 ? 1 : 2) : "AnchorTrialTheme";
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

    // Change the test client's cached reading only. Never change OS settings.
    private bool PowerCycle(Mod light)
    {
        var detector = light.Code.GetType("IEoL.Core.PowerProfileDetector", true)!;
        var renderer = light.Code.GetType("IEoL.Menu.BlackHoleRenderer", true)!;
        var target = renderer.GetField("output", Static)!.GetValue(null) as RenderTarget2D;
        if (frames == 36) {
            detector.GetField("next", Static)!.SetValue(null, long.MaxValue);
            detector.GetField("cached", Static)!.SetValue(null, (bool?)true);
            return false;
        }
        if (frames == 42) {
            Log("Battery " + renderer.GetField("basic", Static)!.GetValue(null));
            Capture("battery");
            previous = target;
            detector.GetMethod("Clear", Static)!.Invoke(null, null);
            var coordinator = light.Code.GetType("IEoL.Compatibility.RenderCoordinator", true)!;
            coordinator.GetMethod("Invalidate", Static)!.Invoke(null, null);
        }
        if (frames < 48) return false;
        Log("Released " + (previous is { IsDisposed: true } && target is { IsDisposed: false }));
        return true;
    }

    // Use real ModNPC draw methods, without running AI or modifying world slots.
    private void DrawEncounters(Mod rp)
    {
        string[] names = ["PantheonBoss", "CinderAnchor", "TideAnchor", "AstralAnchor"];
        var device = Main.instance.GraphicsDevice;
        var view = device.Viewport;
        int w = view.Width, h = view.Height;
        foreach (var name in new[] { "RuneRing", "Eye", "EclipseBolt" })
            rp.Assets.Request<Texture2D>("Assets/Boss/" + name, AssetRequestMode.ImmediateLoad);
        device.Clear(new Color(17, 15, 32));
        Main.spriteBatch.Begin();
        try {
            for (int i = 0; i < 7; i++) {
                int index = Math.Max(0, i - 3);
                var npc = new NPC();
                npc.SetDefaults(rp.Find<ModNPC>(names[index]).Type);
                Main.instance.LoadNPC(npc.type);
                int cols = i < 4 ? 4 : 3;
                npc.Center = new Vector2((i % 4 + .5f) * w / cols, h * (i < 4 ? .27f : .7f));
                npc.ai[0] = i < 4 ? i + 1 : 1;
                npc.ModNPC.PreDraw(Main.spriteBatch, Vector2.Zero, Color.White);
                Utils.DrawBorderString(Main.spriteBatch, npc.TypeName, npc.Center + new Vector2(0, i < 4 ? 125 : 83),
                    Color.White, .85f, .5f);
            }
            var bolt = new Projectile();
            bolt.SetDefaults(rp.Find<ModProjectile>("EclipseBolt").Type);
            bolt.Center = Main.screenPosition + new Vector2(w * .25f, h * .92f);
            bolt.timeLeft = 207;
            bolt.ai[1] = w * .5f / 185;
            Color color = Color.White;
            bolt.ModProjectile.PreDraw(ref color);
        }
        finally { Main.spriteBatch.End(); }
        Capture("encounters");
    }

    private void ExercisePanels()
    {
        var rp = ModLoader.GetMod("IEoRP");
        var ui = rp.Code.GetType("IEoRP.UI.PantheonCodexUI", true)!;
        Main.player[Main.myPlayer] = new Player { active = true, whoAmI = Main.myPlayer };
        Main.LocalPlayer.inventory[0].SetDefaults(rp.Find<ModItem>("EclipseScepter").Type);
        int width = Main.screenWidth, height = Main.screenHeight;
        var surface = Main.instance.GraphicsDevice.PresentationParameters;
        // Match the logical bounds of a UI layer. Simulate both extremes
        // even on monitors where Terraria would clamp the scale to a lower value.
        try {
            foreach (float scale in new[] { 1f, .5f, 2f }) {
                Main.screenWidth = (int)(surface.BackBufferWidth / scale);
                Main.screenHeight = (int)(surface.BackBufferHeight / scale);
                for (int tab = 0; tab < 3; tab++) {
                    ui.GetField("open", Static)!.SetValue(null, true);
                    ui.GetField("tab", Static)!.SetValue(null, tab);
                    Main.instance.GraphicsDevice.Clear(new Color(17, 15, 32));
                    Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                        DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(scale, scale, 1));
                    try { ui.GetMethod("Draw", Static)!.Invoke(null, null); }
                    finally { Main.spriteBatch.End(); }
                    Capture($"tab{tab}-{(int)(100 * scale)}");
                }
            }
        }
        finally {
            Main.screenWidth = width;
            Main.screenHeight = height;
        }
        if (!ModLoader.HasMod("BetterBossBarPlus")) DrawEncounters(rp);
        var profiler = ModLoader.GetMod("IEoOC").Code.GetType("IEoOC.Optimization.MiniProfilerSystem", true)!;
        profiler.GetMethod("Start", Static)!.Invoke(null, null);
        try { Log("Profiler " + profiler.GetProperty("Active", Static)!.GetValue(null)); }
        finally { profiler.GetMethod("Stop", Static)!.Invoke(null, null); }
        if (ModLoader.HasMod("RecipeBrowser"))
            Log("RecipeBrowser " + rp.Call("OpenRecipe", rp.Find<ModItem>("CinderKey").Type));
    }
}
