namespace IEoOC.Rebalance;

public sealed class ArmorBalance : GlobalItem
{
    public override void UpdateEquip(Item item, Player player)
    {
        if (item.defense > 0 && !item.accessory && RebalanceConfig.Current.Armor && BalanceRules.Owns(item.ModItem?.Mod))
            player.statDefense += BalanceMath.Scale(item.defense, BalanceRules.Current.Armor) - item.defense;
    }
}
