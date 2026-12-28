namespace IEoRP.UI;

internal static class ClassStatsTabUI
{
    private static (Item Item, uint Tick, int Type, int Prefix, int Damage, DamageClass Class) key;
    private static string damageClass = "", elements = "", inherits = "", capBonus = "", multiplier = "", damage = "";
    internal static void Reset() => key = default;

    private static void Refresh(Player player, Item item)
    {
        var stat = ClassDamageConverterSystem.Resolve(player, item);
        var (raw, applied) = IEoOC.Rebalance.WeaponBalance.Preview(player, item);
        damageClass = stat.Class;
        elements = string.IsNullOrEmpty(stat.Elements) ? "—" : stat.Elements;
        inherits = stat.Inherits.Length == 0 ? "—" : string.Join(", ", stat.Inherits);
        capBonus = $"{raw:+0.##%;-0.##%;0%}  →  {applied:+0.##%;-0.##%;0%}";
        multiplier = $"×{stat.Multiplier:F3}";
        damage = $"{item.damage}  →  {stat.Damage}";
    }

    internal static void Draw(EclipsePanel ui, Player player)
    {
        var item = player.HeldItem;
        if (item.IsAir || item.damage <= 0) {
            ui.Label(CrossModRefs.Text("HoldWeapon"), 38, 265, 660, EclipsePanel.Muted, .94f, .5f);
            return;
        }
        var next = (item, Main.GameUpdateCount, item.type, (int)item.prefix, item.damage, item.DamageType);
        if (key != next) { Refresh(player, item); key = next; }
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
        Row("Class", damageClass);
        Row("Elements", elements);
        Row("Inherits", inherits);
        Row("CapBonus", capBonus);
        Row("Multiplier", multiplier);
        Row("Damage", damage);
    }
}
