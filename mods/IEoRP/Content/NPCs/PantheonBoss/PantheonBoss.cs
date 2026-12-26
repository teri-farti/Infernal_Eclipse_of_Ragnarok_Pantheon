namespace IEoRP.Content.NPCs;

public sealed class PantheonBoss : Encounter
{
    protected override int Tier => 0;

    public override void ModifyNPCLoot(NPCLoot loot)
    {
        loot.Add(ItemDropRule.BossBag(ItemType<PantheonBag>()));
        loot.Add(ItemDropRule.MasterModeCommonDrop(ItemType<PantheonRelic>()));
        loot.Add(ItemDropRule.Common(ItemType<PantheonTrophy>(), 10));
        var normal = new LeadingConditionRule(new Conditions.NotExpert());
        normal.OnSuccess(ItemDropRule.Common(ItemType<SoulOfTheInfernalPantheon>()));
        normal.OnSuccess(ItemDropRule.Common(ItemType<EclipseScepter>()));
        loot.Add(normal);
    }
}
