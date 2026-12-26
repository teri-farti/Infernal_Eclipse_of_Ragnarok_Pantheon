namespace IEoRP.Content.Items;

public abstract class PantheonSeal : ModItem
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.FragmentNebula}";
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 1);
    }
}

public sealed class CalamitasSeal : PantheonSeal { }
public sealed class VassalSeal : PantheonSeal { }
public sealed class DeitySeal : PantheonSeal { }
public sealed class ExoSeal : PantheonSeal { }
public sealed class PrimordialSeal : PantheonSeal { }
public sealed class MutantSeal : PantheonSeal { }
public sealed class LuxSeal : PantheonSeal { }
public sealed class NebuleusSeal : PantheonSeal { }
public sealed class SonSeal : PantheonSeal { }
public sealed class CecitiorSeal : PantheonSeal { }
public sealed class OcramSeal : PantheonSeal { }
public sealed class PyrogenSeal : PantheonSeal { }
public sealed class VoidSeal : PantheonSeal { }

public sealed class PantheonDrops : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        // Loot tables may be built before Mod.PostSetupContent.
        if (npc.ModNPC == null) return;
        foreach (var source in CrossModRefs.Sources)
            if (source.Owner == npc.ModNPC.Mod.Name && source.Boss == npc.ModNPC.Name && ModLoader.HasMod(source.Mod))
                npcLoot.Add(ItemDropRule.Common(source.Seal));
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || npc.ModNPC == null) return;
        foreach (var s in CrossModRefs.Active)
            if (npc.type == s.BossType && PantheonProgressionSystem.Defeated.Add(s.Mod))
                PantheonProgressionSystem.Sync();
    }
}
