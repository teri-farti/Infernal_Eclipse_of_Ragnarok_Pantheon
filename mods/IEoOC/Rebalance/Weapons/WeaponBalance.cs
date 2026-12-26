namespace IEoOC.Rebalance;

public sealed class WeaponBalance : GlobalItem
{
    internal static bool Applies(Item item) => item.damage > 0 && item.ammo == AmmoID.None &&
        BalanceRules.Owns(item.ModItem?.Mod) && RebalanceConfig.Current.Weapons;

    public override void ModifyWeaponDamage(Item item, Player player, ref StatModifier damage)
    {
        if (Applies(item)) damage += BalanceRules.Cap(damage.Additive - 1) - (damage.Additive - 1);
    }
}
