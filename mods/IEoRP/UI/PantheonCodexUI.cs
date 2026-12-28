using Microsoft.Xna.Framework.Input;
using static IEoRP.Core.CrossModRefs;

namespace IEoRP.UI;

[Autoload(Side = ModSide.Client)]
public sealed class PantheonCodexUI : ModSystem
{
    private string toggleKey = "";
    private static bool open;
    private static int tab;
    private static readonly string[] Labels = ["Checklist", "Converter", "Trials"];
    private static readonly string[] Icons = ["IEoRP/Assets/UI/Checklist", "IEoRP/Assets/UI/Converter", "IEoRP/Assets/UI/Trials"];
    private static readonly LegacyGameInterfaceLayer CodexLayer = new("IEoRP: Codex", Draw, InterfaceScaleType.UI);
    internal static void Toggle(bool itemUse = false)
    {
        open = !open;
        if (!EclipsePanel.Cue(open ? "CodexOpen" : "CodexClose") && !itemUse)
            PantheonAudio.Play(PantheonAudio.Codex with { Pitch = open ? 0 : -.22f });
        if (open) {
            Main.playerInventory = false;
            PantheonChecklistUI.Refresh();
        }
    }

    public override void Load()
    {
        KeybindLoader.RegisterKeybind(Mod, "Codex", "P");
        toggleKey = Mod.Name + "/Codex";
    }
    public override void OnWorldUnload()
    {
        open = false;
        tab = 0;
        PantheonChecklistUI.Reset();
        ClassStatsTabUI.Reset();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (open && (Main.gameMenu || Main.ingameOptionsWindow || Main.mapFullscreen || Main.LocalPlayer.dead || Main.playerInventory)) Toggle();
        if (Main.gameMenu || Main.ingameOptionsWindow || Main.mapFullscreen || Main.drawingPlayerChat ||
            Main.editSign || Main.editChest || Main.LocalPlayer.dead) return;
        // After focus loss tML may update UI before the first full trigger poll.
        if (Terraria.GameInput.PlayerInput.Triggers?.JustPressed?.KeyStatus?.TryGetValue(toggleKey, out bool pressed) == true &&
            pressed) Toggle();
        if (open && Main.keyState.IsKeyDown(Keys.Escape)) Toggle();
        if (open && new EclipsePanel(736, 514).Hover(0, 0, 736, 514)) Main.LocalPlayer.mouseInterface = true;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!open && !AnchorTelemetry.Read().Active) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, CodexLayer);
    }

    private static bool Draw()
    {
        if (Main.hideUI || Main.mapFullscreen) return true;
        if (!open) { AnchorTrialHUD.Draw(); return true; }
        var ui = new EclipsePanel(736, 514);
        if (ui.Hover(0, 0, 736, 514)) Main.LocalPlayer.mouseInterface = true;
        ui.Frame(736, 514, .99f);
        ui.Icon("IEoRP/Assets/Items/PantheonCodex", 20, 12, 36);
        ui.Label(Text("Items.PantheonCodex.DisplayName"), 68, 16, 580, EclipsePanel.Accent, 1.08f);
        if (ui.Button("×", 678, 12, 38, 34)) { Toggle(); return true; }
        for (int i = 0; i < 3; i++)
            if (ui.Button(Text(Labels[i]), 20 + i * 234, 60, 228, 44, tab == i, Icons[i])) tab = i;
        switch (tab) {
            case 0: PantheonChecklistUI.Draw(ui); break;
            case 1: ClassStatsTabUI.Draw(ui, Main.LocalPlayer); break;
            case 2: AnchorTrialHUD.Trials(ui); break;
        }
        return true;
    }

    internal static void ItemIcon(EclipsePanel ui, int type, int x, int y, int size, bool bright = true)
    {
        Main.instance.LoadItem(type);
        var tex = TextureAssets.Item[type].Value;
        ui.Image(tex, x, y, size, bright ? Color.White : EclipsePanel.Muted * .65f, Main.itemAnimations[type]?.GetFrame(tex));
    }
}
