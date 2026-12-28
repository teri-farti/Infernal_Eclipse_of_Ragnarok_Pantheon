using static IEoRP.Core.CrossModRefs;

namespace IEoRP.UI;

internal static class AnchorTrialHUD
{
    private static int page;
    private static (int Tier, int Wave, int Hits, int Deaths, int Slice, GameCulture Culture) last;
    private static string title = "", stats = "";
    private static string Time(int ticks) => $"{ticks / 3600:00}:{ticks / 60 % 60:00}";

    internal static void Draw()
    {
        var t = AnchorTelemetry.Read();
        if (!t.Active || Main.playerInventory) return;
        var ui = new EclipsePanel(390, 72, .5f, 0, 14);
        ui.Frame(390, 72, .83f);
        var key = (t.Tier, t.Wave, t.Hits, t.Deaths, t.Ticks / 12, Language.ActiveCulture);
        if (key != last) {
            last = key;
            title = $"{Lang.GetNPCNameValue(PantheonProgressionSystem.BossTypes[t.Tier])}    {Time(t.Ticks)}";
            stats = Text("Trial", t.Tier, t.Wave, t.Dps, t.Hits, t.Deaths);
        }
        ui.Label(title, 14, 8, 262, EclipsePanel.Accent);
        ui.Label(t.Profile, 279, 9, 97, EclipsePanel.Muted, .73f, 1);
        ui.Label(stats, 14, 33, 362, Color.White, .78f);
        for (int i = 0; i < 3; i++)
            ui.Fill(14 + i * 122, 59, 118, 3, i < t.Wave ? EclipsePanel.Accent : EclipsePanel.Muted * .23f);
    }

    internal static void Trials(EclipsePanel ui)
    {
        var player = Main.LocalPlayer;
        var summons = PantheonProgressionSystem.Summons;
        var bosses = PantheonProgressionSystem.BossTypes;
        for (byte tier = 1; tier <= 3; tier++) {
            int y = 124 + (tier - 1) * 55;
            bool available = PantheonProgressionSystem.Available(tier);
            bool key = player.HasItem(summons[tier]);
            ui.Fill(22, y, 692, 49, Color.White * .054f);
            PantheonCodexUI.ItemIcon(ui, summons[tier], 32, y + 6, 37, key);
            ui.Label(Lang.GetNPCNameValue(bosses[tier]), 79, y + 13, 195, Color.White);
            ui.Label(PantheonProgressionSystem.Downed(tier) ? Text("Defeated") : Text("Unlock" + tier),
                282, y + 14, 204, EclipsePanel.Muted, .78f);
            if (!key || !available) {
                ui.Label(!key ? Text("Need", Lang.GetItemNameValue(summons[tier])) : Text("Locked"),
                    492, y + 14, 208, EclipsePanel.Muted, .78f, 1);
                continue;
            }
            if (!ui.Button(Text("Begin"), 520, y + 5, 187, 39, true)) continue;
            if (Main.netMode == NetmodeID.MultiplayerClient) {
                var packet = GetInstance<Core.IEoRP>().GetPacket();
                packet.Write(tier);
                packet.Send();
            }
            else PantheonProgressionSystem.Request(player, tier);
            PantheonCodexUI.Toggle();
            return;
        }

        var history = player.GetModPlayer<AnchorTelemetry>().History;
        int pages = Math.Max(1, (history.Count + 3) / 4);
        page = Math.Clamp(page, 0, pages - 1);
        if (ui.Button("<", 616, 299, 42, 30)) page = (page + pages - 1) % pages;
        if (ui.Button(">", 666, 299, 42, 30)) page = (page + 1) % pages;
        page = ui.PageScroll(694, 340, 148, page, pages);
        ui.Label(Text("History", page + 1, pages), 26, 305, 548, EclipsePanel.Accent);
        if (history.Count == 0) ui.Label(Text("NoTrials"), 26, 350, 670, EclipsePanel.Muted);
        int row = 338;
        foreach (var h in history.Skip(page * 4).Take(4)) {
            string stats = Text("Trial", h.GetInt("tier"), h.GetInt("wave"), (float)h.GetInt("dps"), h.GetInt("hits"), h.GetInt("deaths"));
            ui.Label($"{Time(h.GetInt("ticks"))}   {stats}   /   {h.GetString("profile")}", 26, row, 555, Color.White, .77f);
            ui.Label(Text(h.GetBool("won") ? "Victory" : "Stopped"), 584, row, 103, EclipsePanel.Accent, .75f, 1);
            row += 39;
        }
    }
}
