using Terraria.UI;
using Terraria.GameContent;
using ReLogic.Graphics;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;

namespace IEoOC.Diagnostics;

internal static class MiniProfilerHUD
{
    internal static (string Mod, double UpdateMs, double DrawMs, int Projectiles)[] Top = [];
    internal static int Count;
    private static LegacyGameInterfaceLayer? layer;
    private static string shots = "", frameTime = "";
    private static readonly (string Update, string Draw, string Count)[] Labels = new (string, string, string)[5];

    internal static void Attach(Stack<IDisposable> hooks)
    {
        layer = new LegacyGameInterfaceLayer("IEoOC: Profiler", Draw, InterfaceScaleType.UI);
        Refresh();
        var method = typeof(Mod).Assembly.GetType("Terraria.ModLoader.SystemLoader", true)!
            .GetMethod("ModifyInterfaceLayers", [typeof(List<GameInterfaceLayer>)])!;
        hooks.Push(new Hook(method, (Action<Action<List<GameInterfaceLayer>>, List<GameInterfaceLayer>>)Insert));
    }

    internal static void Refresh()
    {
        shots = DiffCommand.Text("Shots", Count);
        frameTime = DiffCommand.Text("FrameTime");
        for (int i = 0; i < Top.Length; i++) {
            var row = Top[i];
            Labels[i] = (row.UpdateMs.ToString("F2"), row.DrawMs.ToString("F2"), row.Projectiles.ToString());
        }
    }

    internal static void Clear()
    {
        layer = null;
        Array.Clear(Labels);
        shots = frameTime = "";
    }

    private static void Insert(Action<List<GameInterfaceLayer>> orig, List<GameInterfaceLayer> layers)
    {
        orig(layers);
        if (layer == null) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, layer);
    }

    // These are plain labels. Avoid ChatManager parsing snippets on every draw.
    private static void Label(EclipsePanel ui, string text, int x, int y, int width, Color color,
        float size = .85f, float anchor = 0)
    {
        var font = FontAssets.MouseText.Value;
        float measured = font.MeasureString(text).X;
        float scale = Math.Min(size, width / Math.Max(1f, measured)) * ui.Scale;
        var origin = new Vector2(measured * anchor, 0);
        var position = new Vector2(ui.X + (x + width * anchor) * ui.Scale, ui.Y + y * ui.Scale);
        Main.spriteBatch.DrawString(font, text, position + Vector2.One, Color.Black, 0, origin, scale, SpriteEffects.None, 0);
        Main.spriteBatch.DrawString(font, text, position, color, 0, origin, scale, SpriteEffects.None, 0);
    }

    private static bool Draw()
    {
        if (Main.playerInventory || Main.mapFullscreen || Main.hideUI) return true;
        var ui = new EclipsePanel(343, 186, 0, 1, 18);
        ui.Frame(343, 186, .81f);
        Label(ui, "IEoOC   /   TOP 5", 14, 10, 146, EclipsePanel.Accent);
        Label(ui, shots, 164, 10, 165, Color.White, .8f, 1);
        Label(ui, frameTime, 14, 36, 149, EclipsePanel.Muted, .72f);
        Label(ui, "Update", 167, 36, 58, EclipsePanel.Muted, .72f, 1);
        Label(ui, "Draw", 230, 36, 51, EclipsePanel.Muted, .72f, 1);
        Label(ui, "×", 285, 36, 44, EclipsePanel.Muted, .72f, 1);
        int y = 57;
        for (int i = 0; i < Top.Length; i++) {
            var row = Top[i];
            double ms = row.UpdateMs + row.DrawMs;
            Color load = ms >= 4 ? new(255, 104, 96) : ms >= 1.5 ? new(255, 203, 86) : new(98, 222, 164);
            Label(ui, row.Mod, 14, y, 147, Color.White, .75f);
            Label(ui, Labels[i].Update, 167, y, 58, load, .75f, 1);
            Label(ui, Labels[i].Draw, 230, y, 51, load, .75f, 1);
            Label(ui, Labels[i].Count, 285, y, 44, EclipsePanel.Muted, .75f, 1);
            ui.Fill(14, y + 18, 147, 2, Color.White * .15f);
            ui.Fill(14, y + 18, (int)(147 * Math.Min(ms / 8, 1)), 2, load);
            y += 24;
        }
        return true;
    }

}
