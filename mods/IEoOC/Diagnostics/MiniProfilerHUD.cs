using Terraria.UI;
using Terraria.GameContent;
using ReLogic.Graphics;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;

namespace IEoOC.Diagnostics;

internal static class MiniProfilerHUD
{
    internal static (string Mod, double UpdateMs, double DrawMs, int Projectiles)[] Top = [];
    internal static readonly (string Mod, double UpdateMs, double DrawMs, int Projectiles)[] Update = new (string, double, double, int)[5];
    internal static readonly (string Mod, double UpdateMs, double DrawMs, int Projectiles)[] DrawRows = new (string, double, double, int)[5];
    internal static string Timing = "", Collections = "";
    internal static int Count;
    private static LegacyGameInterfaceLayer? layer;
    private static string shots = "";
    private static readonly (string Update, string Draw)[] Labels = new (string, string)[5];

    internal static void Attach(Stack<IDisposable> hooks)
    {
        layer = new LegacyGameInterfaceLayer("IEoOC: Profiler", Draw, InterfaceScaleType.UI);
        Top = new (string, double, double, int)[5];
        Refresh();
        var method = typeof(Mod).Assembly.GetType("Terraria.ModLoader.SystemLoader", true)!
            .GetMethod("ModifyInterfaceLayers", [typeof(List<GameInterfaceLayer>)])!;
        hooks.Push(new Hook(method, (Action<Action<List<GameInterfaceLayer>>, List<GameInterfaceLayer>>)Insert));
    }

    internal static void SetMetrics(FrameMetrics m)
    {
        Timing = $"{m.Fps:F1} FPS    1% low {m.Low:F1} FPS    {m.Milliseconds:F2} ms";
        Collections = $"GC/min    Gen0 {m.Gc.Gen0:F1}    Gen1 {m.Gc.Gen1:F1}    Gen2 {m.Gc.Gen2:F1}";
    }

    internal static void Refresh()
    {
        shots = DiffCommand.Text("Shots", Count);
        for (int i = 0; i < Labels.Length; i++)
            Labels[i] = (Update[i].UpdateMs.ToString("F2"), DrawRows[i].DrawMs.ToString("F2"));
    }

    internal static void Clear()
    {
        layer = null;
        Array.Clear(Labels);
        Top = [];
        Array.Clear(Update);
        Array.Clear(DrawRows);
        Count = 0;
        shots = Timing = Collections = "";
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
        var ui = new EclipsePanel(450, 220, 0, 1, 18);
        ui.Frame(450, 220, .81f);
        Label(ui, "IEoOC   /   TOP 5", 14, 10, 146, EclipsePanel.Accent);
        Label(ui, shots, 244, 10, 192, Color.White, .8f, 1);
        Label(ui, Timing, 14, 33, 422, Color.White);
        Label(ui, Collections, 14, 55, 422, EclipsePanel.Muted, .76f);
        Label(ui, "Update   ms/tick", 14, 78, 198, EclipsePanel.Accent, .75f);
        Label(ui, "Draw   ms/frame", 234, 78, 198, EclipsePanel.Accent, .75f);
        for (int i = 0, y = 100; i < Labels.Length; i++, y += 22) {
            Label(ui, Update[i].Mod ?? "—", 14, y, 141, Color.White, .75f);
            Label(ui, Labels[i].Update, 157, y, 55, EclipsePanel.Accent, .75f, 1);
            Label(ui, DrawRows[i].Mod ?? "—", 234, y, 141, Color.White, .75f);
            Label(ui, Labels[i].Draw, 377, y, 55, EclipsePanel.Accent, .75f, 1);
        }
        return true;
    }

}
