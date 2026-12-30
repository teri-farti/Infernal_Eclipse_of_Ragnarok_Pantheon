namespace IEoRP.Content.NPCs;

[AutoloadBossHead]
public sealed class PantheonBoss : Encounter
{
    public override string BossHeadTexture => "IEoRP/Assets/Boss/Head";
    protected override int Tier => 0;

    public override void ModifyNPCLoot(NPCLoot loot)
    {
        loot.Add(ItemDropRule.BossBag(ItemType<PantheonBag>()));
        loot.Add(ItemDropRule.MasterModeCommonDrop(ItemType<PantheonRelic>()));
        loot.Add(ItemDropRule.Common(ItemType<PantheonTrophy>(), 10));
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        foreach (var drop in KeeperRewards.Rolls()) normal.OnSuccess(drop);
        loot.Add(normal);
    }
}
