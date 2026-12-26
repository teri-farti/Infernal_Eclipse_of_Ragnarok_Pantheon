namespace IEoOC.Rebalance;

public sealed class EnemyBalance : GlobalNPC
{
    public override void SetDefaults(NPC npc)
    {
        if (!npc.boss && !npc.friendly && npc.realLife < 0 && npc.damage > 0 && npc.lifeMax > 5 &&
            RebalanceConfig.Current.Enemies && BalanceRules.Owns(npc.ModNPC?.Mod))
            npc.lifeMax = BalanceMath.Scale(npc.lifeMax, BalanceRules.Current.Enemy);
    }
}
