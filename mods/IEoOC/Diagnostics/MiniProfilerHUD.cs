using Terraria.UI;

namespace IEoOC.Diagnostics;

public sealed class MiniProfilerHUD : ModSystem
{
    internal static (string Mod, double UpdateMs, double DrawMs, int Projectiles)[] Top = [];
    internal static int Count;
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !MiniProfilerSystem.Active) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer("IEoOC: Profiler", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        if (Main.playerInventory || Main.mapFullscreen || Main.hideUI) return true;
        var ui = new EclipsePanel(343, 186, 0, 1, 18);
        ui.Frame(343, 186, .81f);
        ui.Label("IEoOC   /   TOP 5", 14, 10, 146, EclipsePanel.Accent);
        ui.Label(DiffCommand.Text("Shots", Count), 164, 10, 165, Color.White, .8f, 1);
        ui.Label(DiffCommand.Text("FrameTime"), 14, 36, 149, EclipsePanel.Muted, .72f);
        ui.Label("Update", 167, 36, 58, EclipsePanel.Muted, .72f, 1);
        ui.Label("Draw", 230, 36, 51, EclipsePanel.Muted, .72f, 1);
        ui.Label("×", 285, 36, 44, EclipsePanel.Muted, .72f, 1);
        int y = 57;
        foreach (var row in Top) {
            double ms = row.UpdateMs + row.DrawMs;
            Color load = ms >= 4 ? new(255, 104, 96) : ms >= 1.5 ? new(255, 203, 86) : new(98, 222, 164);
            ui.Label(row.Mod, 14, y, 147, Color.White, .75f);
            ui.Label($"{row.UpdateMs:F2}", 167, y, 58, load, .75f, 1);
            ui.Label($"{row.DrawMs:F2}", 230, y, 51, load, .75f, 1);
            ui.Label(row.Projectiles.ToString(), 285, y, 44, EclipsePanel.Muted, .75f, 1);
            ui.Fill(14, y + 18, 147, 2, Color.White * .15f);
            ui.Fill(14, y + 18, (int)(147 * Math.Min(ms / 8, 1)), 2, load);
            y += 24;
        }
        return true;
    }

    public override void OnWorldUnload()
    {
        if (MiniProfilerSystem.Active) MiniProfilerSystem.Stop();
    }
}
