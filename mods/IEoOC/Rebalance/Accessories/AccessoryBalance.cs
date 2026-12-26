namespace IEoOC.Rebalance;

public sealed class AccessoryBalance : GlobalItem
{
    public override void UpdateAccessory(Item item, Player player, bool hideVisual)
    {
        if (item.defense > 0 && RebalanceConfig.Current.Accessories && BalanceRules.Owns(item.ModItem?.Mod))
            player.statDefense += BalanceMath.Scale(item.defense, BalanceRules.Current.Accessory) - item.defense;
    }
}
