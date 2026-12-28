namespace IEoOC.Multiplayer;

public sealed class BossReconnectResync : ModPlayer
{
    internal static readonly Dictionary<int, Func<NPC, (int Phase, Rectangle Arena, int Timer, bool Transition)>> Providers = new();
    internal static readonly Dictionary<int, (int Phase, Rectangle Arena, int Timer, bool Transition)> Snapshot = new();
    internal static string Subworld = "";
    private static readonly Dictionary<int, long> Last = new();

    public override void OnEnterWorld()
    {
        ClientSideSyncGuard.Audit();
        if (Main.netMode == NetmodeID.MultiplayerClient) Core.IEoOC.Packet(Op.Join).Send();
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server && newPlayer && toWho == Player.whoAmI) Send(toWho);
    }

    public override void PlayerDisconnect()
    {
        int peer = Player.whoAmI;
        Last.Remove(peer);
        ModContent.GetInstance<Core.IEoOC>().Disconnected(peer);
        CoopIFramesArbiter.Disconnect(peer);
        PacketQuarantineManager.Window.Reset(peer);
    }

    internal static void Clear()
    {
        Last.Clear();
        Snapshot.Clear();
        Subworld = "";
    }

    internal static (int Phase, Rectangle Arena, int Timer, bool Transition) State(NPC n)
    {
        if (Providers.TryGetValue(n.type, out var provider)) return provider(n);
        return ((int)n.ai[0], Rectangle.Empty, (int)n.ai[1], n.dontTakeDamage || n.immortal);
    }

    internal static void Send(int peer)
    {
        if (!CompatibilityConfig.Current.Reconnect || (uint)peer >= Main.maxPlayers ||
            !Main.player[peer].active || Netplay.Clients[peer].State < 10 ||
            Last.TryGetValue(peer, out long at) && Environment.TickCount64 - at < 5000) return;
        bool fight = false;
        foreach (var n in Main.ActiveNPCs)
            if (n.boss || Providers.ContainsKey(n.type) || NPCID.Sets.ShouldBeCountedAsBoss[n.type]) { fight = true; break; }
        if (!fight) return;
        Last[peer] = Environment.TickCount64;
        // Vanilla SyncNPC and SyncProjectile include the mod's own SendExtraAI payload.
        var packet = Core.IEoOC.Packet(Op.Snapshot);
        packet.Write(CurrentSubworld());
        foreach (var n in Main.ActiveNPCs) {
            if (n.friendly && !n.boss) continue;
            NetMessage.SendData(MessageID.SyncNPC, peer, number: n.whoAmI);
            if (!PrioritySyncQueue.BossPart(n) && !Providers.ContainsKey(n.type)) continue;
            packet.Write((byte)n.whoAmI);
            packet.Write(n.type);
            var (phase, rect, timer, transition) = State(n);
            packet.Write(phase);
            packet.Write(rect.X);
            packet.Write(rect.Y);
            packet.Write(rect.Width);
            packet.Write(rect.Height);
            packet.Write(timer);
            packet.Write(transition);
        }
        packet.Write(byte.MaxValue);
        packet.Send(peer);
        foreach (var p in Main.ActiveProjectiles)
            if (PrioritySyncQueue.Priority(p) == PrioritySyncQueue.Tier.Critical || p.netImportant)
                NetMessage.SendData(MessageID.SyncProjectile, peer, number: p.whoAmI);
    }

    private static readonly Func<object?>? ReadWorld = ModLoader.TryGetMod("SubworldLibrary", out var library)
        ? library.Code.GetType("SubworldLibrary.SubworldSystem")?.GetProperty("Current")?.GetMethod?.CreateDelegate<Func<object?>>()
        : null;

    internal static string CurrentSubworld()
    {
        return (ReadWorld?.Invoke() as ModType)?.FullName ?? "";
    }

    internal static void Receive(BinaryReader reader)
    {
        // SyncNPC is authoritative for ai and ExtraAI. In particular localAI may
        // hold a client-only projectile slot resolved from a network identity.
        string world = reader.ReadString();
        var staged = new Dictionary<int, (int, Rectangle, int, bool)>();
        for (int count = 0; ; count++) {
            int i = reader.ReadByte();
            if (i == byte.MaxValue) break;
            if (count >= Main.maxNPCs || i >= Main.maxNPCs) throw new InvalidDataException();
            int type = reader.ReadInt32();
            int phase = reader.ReadInt32();
            var rect = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            int timer = reader.ReadInt32();
            bool transition = reader.ReadBoolean();
            if (Main.npc[i].active && Main.npc[i].type == type &&
                !staged.TryAdd(i, (phase, rect, timer, transition))) throw new InvalidDataException();
        }
        if (world != CurrentSubworld()) return;
        Snapshot.Clear();
        Subworld = world;
        foreach (var pair in staged) Snapshot.Add(pair.Key, pair.Value);
    }
}
