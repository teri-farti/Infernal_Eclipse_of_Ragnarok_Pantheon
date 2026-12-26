namespace IEoRP.UI;

internal static class ClassStatsTabUI
{
    internal static void Draw(EclipsePanel ui, Player player)
    {
        var item = player.HeldItem;
        if (item.IsAir || item.damage <= 0) {
            ui.Label(CrossModRefs.Text("HoldWeapon"), 38, 265, 660, EclipsePanel.Muted, .94f, .5f);
            return;
        }
        var stat = ClassDamageConverterSystem.Resolve(player, item);
        var (raw, applied) = ((float, float))CrossModRefs.Engine.Call("DamagePreview", player, item);
        PantheonCodexUI.ItemIcon(ui, item.type, 39, 130, 62);
        ui.Label(item.HoverName, 120, 146, 542, Color.White, 1.1f);
        int y = 208;
        void Row(string key, string value)
        {
            ui.Fill(30, y, 676, 1, Color.White * .11f);
            ui.Label(CrossModRefs.Text(key), 42, y + 10, 190, EclipsePanel.Muted);
            ui.Label(value, 243, y + 10, 448, EclipsePanel.Accent, .88f, 1);
            y += 44;
        }
        Row("Class", stat.Class);
        Row("Elements", string.IsNullOrEmpty(stat.Elements) ? "—" : stat.Elements);
        Row("Inherits", stat.Inherits.Length == 0 ? "—" : string.Join(", ", stat.Inherits));
        Row("CapBonus", $"{raw:+0.##%;-0.##%;0%}  →  {applied:+0.##%;-0.##%;0%}");
        Row("Multiplier", $"×{stat.Multiplier:F3}");
        Row("Damage", $"{item.damage}  →  {stat.Damage}");
    }
}
