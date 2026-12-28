using static IEoRP.Core.CrossModRefs;

namespace IEoRP.UI;

internal static class PantheonChecklistUI
{
    private static readonly Dictionary<string, (int Trophy, bool Own, bool Seal, bool Won)> rows = new();
    private static long next;
    private static string collected = "";
    private static string notice = "";
    internal static void Reset()
    {
        notice = "";
        next = 0;
        rows.Clear();
    }

    internal static void Refresh()
    {
        rows.Clear();
        int count = 0;
        foreach (var r in PantheonChecklistSystem.Rows(Main.LocalPlayer)) {
            rows[r.Mod] = (r.Trophy, r.HasTrophy, r.HasSeal, r.Defeated);
            if (r.HasSeal) count++;
        }
        collected = Text("Collected", count, rows.Count);
        next = Environment.TickCount64 + 500;
    }

    internal static void Draw(EclipsePanel ui)
    {
        if (Environment.TickCount64 >= next) Refresh();
        ui.Label(collected, 24, 119, 328, EclipsePanel.Accent);
        ui.Label(Text("OpenRecipe"), 366, 119, 345, EclipsePanel.Muted, .8f, 1);
        for (int i = 0; i < Sources.Length; i++) {
            var source = Sources[i];
            bool active = rows.TryGetValue(source.Mod, out var r);
            int x = 20 + i % 2 * 352, y = 151 + i / 2 * 45;
            bool hot = ui.HoverControl(x, y, 344, 41);
            ui.Fill(x, y, 344, 41, Color.White * (hot ? .14f : .047f));
            ui.Fill(x, y, 3, 41, r.Won ? EclipsePanel.Accent : EclipsePanel.Muted * .2f);
            int item = r.Trophy > 0 ? r.Trophy : source.Seal;
            PantheonCodexUI.ItemIcon(ui, item, x + 8, y + 4, 33, active);
            ui.Label(source.Mod, x + 49, y + 10, 168, active ? Color.White : EclipsePanel.Muted, .8f);
            ui.Label(!active ? Text("Absent") : r.Seal ? Text("Seal") : r.Own ? Text("HasTrophy") :
                r.Won ? Text("Defeated") : "—", x + 222, y + 10, 113, r.Seal ? EclipsePanel.Accent : EclipsePanel.Muted, .75f, 1);
            if (active && hot && EclipsePanel.Click()) {
                if (PantheonChecklistSystem.Open(item)) { PantheonCodexUI.Toggle(); return; }
                notice = Text("NoBrowser", Lang.GetItemNameValue(item));
            }
        }
        ui.Label(string.IsNullOrEmpty(notice) ? Text("ChecklistHint") : notice, 24, 475, 688, EclipsePanel.Muted, .8f);
    }
}
