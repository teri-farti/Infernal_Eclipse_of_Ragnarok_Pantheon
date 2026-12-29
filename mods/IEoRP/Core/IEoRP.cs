namespace IEoRP.Core;

public sealed class IEoRP : Mod
{
    public override void PostSetupContent()
    {
        CrossModRefs.Resolve(this);
        PantheonAudio.Register();
        foreach (int type in PantheonProgressionSystem.BossTypes) {
            CrossModRefs.Engine.Call("RegisterPhase", type,
                (Func<NPC, (int, Rectangle, int, bool)>)(n => ((Encounter)n.ModNPC).State));
            CrossModRefs.Engine.Call("RegisterRecovery", type,
                (Action<NPC>)(n => ((Encounter)n.ModNPC).Recover()));
        }
        CrossModRefs.Engine.Call("RegisterTelegraph", ProjectileType<EclipseBolt>());
        CrossModRefs.Engine.Call("RegisterReset", (Action)PantheonProgressionSystem.Cancel);
        PantheonChecklistSystem.RegisterBosses(this);
    }

    public override object Call(params object[] args) => ModCallRouter.Call(args);

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers ||
            !Main.player[whoAmI].active || Netplay.Clients[whoAmI].State < 10) return;
        byte tier = reader.ReadByte();
        if (tier != 0) return;
        PantheonProgressionSystem.Request(Main.player[whoAmI], tier);
    }

    public override void Unload()
    {
        CrossModRefs.Clear();
        PantheonProgressionSystem.Cancel();
    }
}
