namespace IEoOC.Core;

internal enum Op : byte { Join, Snapshot, Diff, Result, Reset, Unstuck, Release, Denied }

public sealed class IEoOC : Mod
{
    private readonly Dictionary<(int, Op), long> requests = new();

    internal static bool Host(int peer) => Main.netMode == NetmodeID.SinglePlayer ||
        Main.netMode == NetmodeID.Server && (uint)peer < Main.maxPlayers && NetMessage.DoesPlayerSlotCountAsAHost(peer);

    public override void Load()
    {
        SafeBootGuard.Start();
        SafeDetourManager.Add("PacketQuarantine", PacketQuarantineManager.Install);
        SafeDetourManager.Add("CoopIFrames", CoopIFramesArbiter.Install);
    }

    public override void PostSetupContent()
    {
        ClientSideSyncGuard.Audit();
        DiffCommand.Cache();
        WorldSnapshotManager.Install();
        if (!Main.dedServ && !SafeBootGuard.Safe) {
            SafeDetourManager.Add("VisualBudget", VisualNoiseBudgetSystem.Install);
            ShaderTextureWarmup.Start();
        }
        SafeBootGuard.Ready();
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
                case Op.Release: UnstuckFightManager.Release(); break;
                case Op.Denied: Main.NewText(DiffCommand.Text("Denied")); break;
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
            case Op.Unstuck when Host(whoAmI): UnstuckFightManager.Run(whoAmI); break;
            case Op.Reset when Host(whoAmI): ModCallRouter.Reset(); break;
            case Op.Unstuck or Op.Reset: Packet(Op.Denied).Send(whoAmI); break;
        }
    }

    public override void Unload()
    {
        MiniProfilerSystem.Stop();
        ShaderTextureWarmup.Stop();
        SafeBootGuard.Detach();
        UnstuckFightManager.Resetters.Clear();
        UnkillableBossDetector.Recover.Clear();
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
