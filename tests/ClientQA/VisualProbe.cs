using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
