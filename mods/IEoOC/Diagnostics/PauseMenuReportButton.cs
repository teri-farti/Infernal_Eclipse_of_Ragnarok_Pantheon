using Microsoft.Xna.Framework.Graphics;

namespace IEoOC.Diagnostics;

[Autoload(Side = ModSide.Client)]
public sealed class PauseMenuReportButton : ModSystem
{
    private static string status = "";
    private static long until;
    public override void Load() => On_IngameOptions.Draw += Draw;
    public override void Unload() => On_IngameOptions.Draw -= Draw;

    internal static string Export()
    {
        try { return DiffCommand.Text("Report", BugReportExporter.Export()); }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.ToString()); return DiffCommand.Text("Failed"); }
    }

    private static void Draw(On_IngameOptions.orig_Draw orig, Main main, SpriteBatch batch)
    {
        orig(main, batch);
        if (Main.dedServ || !Main.ingameOptionsWindow) return;
        // Outside the 710 x 520 options box, including at the minimum 800 x 600.
        int width = Math.Min(446, Main.screenWidth - 16);
        var ui = new EclipsePanel((Main.screenWidth - width) / 2, Main.screenHeight - 38, 1f);
        if (ui.Hover(0, 0, width, 34)) Main.LocalPlayer.mouseInterface = true;
        ui.Frame(width, 34);
        bool showStatus = Environment.TickCount64 < until;
        if (ui.Button(showStatus ? status : DiffCommand.Text("Export"), 3, 1, width - 6, 32, icon: "IEoOC/Assets/UI/Report")) {
            status = Export();
            until = Environment.TickCount64 + 5000;
        }
    }
}
