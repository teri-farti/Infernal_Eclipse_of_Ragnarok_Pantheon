namespace IEoOC.Rebalance;

public sealed class BossBalance : GlobalNPC
{
    public override void SetDefaults(NPC npc)
    {
        if (npc.boss && RebalanceConfig.Current.Bosses && BalanceRules.Owns(npc.ModNPC?.Mod))
            npc.lifeMax = BalanceMath.Scale(npc.lifeMax, BalanceRules.Current.Boss);
    }
}
