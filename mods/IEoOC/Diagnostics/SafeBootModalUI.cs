using Microsoft.Xna.Framework.Graphics;
using Terraria.UI;

namespace IEoOC.Diagnostics;

internal sealed class SafeBootModalUI : UIState
{
    internal static (bool Visible, string Suspect) State => (!Main.dedServ && Main.MenuUI?.CurrentState is SafeBootModalUI, SafeBootGuard.Suspect);
    private string status = "";
    private readonly string suspect = SafeBootGuard.Suspect.StartsWith("Mod/", StringComparison.Ordinal)
        ? SafeBootGuard.Suspect[4..] : ModLoader.Mods.Where(m => m.Name != "ModLoader").OrderByDescending(m => m.Name.Length)
        .FirstOrDefault(m => SafeBootGuard.Suspect.Contains(m.Name, StringComparison.OrdinalIgnoreCase))?.Name
        ?? DiffCommand.Text("UnknownMod");

    internal static void Show()
    {
        Main.menuMode = 888;
        Main.MenuUI.SetState(new SafeBootModalUI());
        EclipsePanel.Cue("SafeBootAlert");
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        var ui = new EclipsePanel(572, 398);
        spriteBatch.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value,
            new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), Color.Black * .68f);
        ui.Frame(572, 398);
        ui.Icon("IEoOC/Assets/UI/SafeBoot", 22, 18, 46);
        ui.Label("SAFE BOOT", 84, 15, 450, Color.Orange, 1.12f);
        ui.Label(DiffCommand.Text("SafeBoot"), 84, 43, 455, Color.White);
        ui.Fill(24, 80, 524, 1, EclipsePanel.Muted * .38f);
        ui.Label(DiffCommand.Text("Suspect", suspect), 24, 93, 524, EclipsePanel.Accent, .94f);
        ui.Label(DiffCommand.Text("Skipped"), 24, 129, 524, Color.White);
        ui.Label(DiffCommand.Text("SkippedEffects"), 24, 155, 524, EclipsePanel.Muted);
        ui.Label(DiffCommand.Text("SkippedHooks"), 24, 178, 524, EclipsePanel.Muted);
        if (ui.Button(DiffCommand.Text("ContinueSafe"), 24, 216, 524, 42, true)) Main.menuMode = 0;
        if (ui.Button(DiffCommand.Text("Export"), 24, 265, 524, 42, icon: "IEoOC/Assets/UI/Report"))
            status = PauseMenuReportButton.Export();
        if (ui.Button(DiffCommand.Text("ResetSafe"), 24, 314, 524, 42)) {
            Main.menuMode = 0;
            SafeBootGuard.ResetAndReload();
        }
        ui.Label(status, 25, 365, 522, EclipsePanel.Accent, .74f, .5f);
    }
}
