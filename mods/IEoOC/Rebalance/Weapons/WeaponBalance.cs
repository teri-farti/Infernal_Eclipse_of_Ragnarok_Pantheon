namespace IEoOC.Rebalance;

public sealed class WeaponBalance : GlobalItem
{
    [ThreadStatic] private static Item? preview;
    [ThreadStatic] private static (float Raw, float Applied) reading;
    private static (Player Player, Item Item, uint Tick, int Type, int Prefix, int Damage, int Stack,
        DamageClass Class, float Knee, bool Enabled) key;
    private static (float Raw, float Applied) cached;

    public override void Unload() => ClearPreview();
    internal static void ClearPreview() => key = default;

    internal static bool Applies(Item item) => item.damage > 0 && item.ammo == AmmoID.None &&
        BalanceRules.Owns(item.ModItem?.Mod) && RebalanceConfig.Current.Weapons;

    public static (float Raw, float Applied) Preview(Player player, Item item)
    {
        // Run the same pipeline, including ammo bonuses and earlier damage hooks.
        if (preview != null) return default;
        // A modded damage hook can depend on movement, time or NPC state. Invalidate on
        // every simulation tick even with an unchanged inventory. Never cache real hits.
        var next = (player, item, Main.GameUpdateCount, item.type, (int)item.prefix, item.damage,
            item.stack, item.DamageType, BalanceRules.Current.Knee, RebalanceConfig.Current.Weapons);
        if (key == next) return cached;
        preview = item;
        reading = default;
        try {
            player.GetWeaponDamage(item, true);
            key = next;
            return cached = reading;
        }
        finally { preview = null; }
    }

    public override void ModifyWeaponDamage(Item item, Player player, ref StatModifier damage)
    {
        if (!Applies(item)) return;
        float raw = damage.Additive - 1;
        float capped = BalanceRules.Cap(raw);
        if (item == preview) reading = (raw, capped);
        damage += capped - raw;
    }
}
