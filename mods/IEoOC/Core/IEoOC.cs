namespace IEoOC.Core;

internal enum Op : byte { Join, Snapshot, Diff, Result, Reset }

public sealed class IEoOC : Mod
{
    private readonly Dictionary<(int, Op), long> requests = new();

    internal static bool Host(int peer) => Main.netMode == NetmodeID.SinglePlayer ||
        Main.netMode == NetmodeID.Server && (uint)peer < Main.maxPlayers && NetMessage.DoesPlayerSlotCountAsAHost(peer);

    public override void Load()
    {
        SafeDetourManager.Add("PacketQuarantine", PacketQuarantineManager.Install);
        SafeDetourManager.Add("CoopIFrames", CoopIFramesArbiter.Install);
    }

    public override void PostSetupContent()
    {
        ClientSideSyncGuard.Audit();
        DiffCommand.Cache();
    }

    public override object Call(params object[] args) => ModCallRouter.Call(args);

    internal static ModPacket Packet(Op op)
    {
        var p = ModContent.GetInstance<IEoOC>().GetPacket();
        p.Write((byte)op);
        return p;
    }

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        var op = (Op)reader.ReadByte();
        if (Main.netMode == NetmodeID.MultiplayerClient) {
            switch (op) {
                case Op.Snapshot: BossReconnectResync.Receive(reader); break;
                case Op.Result: DiffCommand.Receive(reader); break;
            }
            return;
        }
        if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers ||
            !Main.player[whoAmI].active || Netplay.Clients[whoAmI].State < 10 || !Enum.IsDefined(op)) return;
        var key = (whoAmI, op);
        long now = Environment.TickCount64;
        if (requests.TryGetValue(key, out long at) && now - at < 3000) return;
        requests[key] = now;
        switch (op) {
            case Op.Join: BossReconnectResync.Send(whoAmI); break;
            case Op.Diff: DiffCommand.Send(whoAmI); break;
            case Op.Reset when Host(whoAmI): ModCallRouter.Reset(); break;
        }
    }

    public override void Unload()
    {
        SafeDetourManager.Clear();
        requests.Clear();
        DiffCommand.Clear();
        CoopIFramesArbiter.Clear();
        PrioritySyncQueue.Telegraphs.Clear();
        BossReconnectResync.Clear();
        BossReconnectResync.Providers.Clear();
        PacketQuarantineManager.Window.Reset();
    }
}
