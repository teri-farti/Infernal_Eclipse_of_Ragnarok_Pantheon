namespace IEoOC.Multiplayer;

public sealed class PrioritySyncQueue : ModSystem
{
    private static bool[] telegraphs = [];
    internal static bool IsTelegraph(int type) => (uint)type < telegraphs.Length && telegraphs[type];
    internal static bool RegisterTelegraph(int type)
    {
        if (type <= 0 || type >= ProjectileLoader.ProjectileCount || IsTelegraph(type)) return false;
        if (type >= telegraphs.Length) Array.Resize(ref telegraphs, ProjectileLoader.ProjectileCount);
        return telegraphs[type] = true;
    }

    public override void Unload() => telegraphs = [];
    internal static bool Combat { get; private set; }
    internal enum Tier { Critical, Normal, Low }
    private readonly Dictionary<(int Msg, int Slot), (int Type, int Identity, uint Due)> pending = new();
    private readonly HashSet<(int, int)> sent = new();
    private int traffic;
    private bool flushing;

    internal static bool BossPart(NPC n) => n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] ||
        n.realLife >= 0 && n.realLife < Main.maxNPCs && Main.npc[n.realLife].boss ||
        n.ModNPC != null && !n.friendly && n.lifeMax >= 10000;

    internal static Tier Priority(Projectile p)
    {
        if (p.hostile || p.damage >= 100 || IsTelegraph(p.type) || !p.friendly && p.ModProjectile != null)
            return Tier.Critical;
        if (p.friendly || p.damage > 0 || p.minion || p.sentry || p.netImportant || p.owner < Main.maxPlayers) return Tier.Normal;
        return Distant(p.Center) ? Tier.Low : Tier.Normal;
    }

    private static bool Distant(Vector2 center)
    {
        foreach (var player in Main.ActivePlayers)
            if (Vector2.DistanceSquared(player.Center, center) < 2800 * 2800) return false;
        return true;
    }

    public override void PreUpdateEntities()
    {
        if (Main.netMode == NetmodeID.Server) {
            sent.Clear();
            traffic = 0;
        }
        Combat = false;
        foreach (var n in Main.ActiveNPCs)
            if (n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type]) { Combat = true; break; }
    }

    public override bool HijackSendData(int whoAmI, int msgType, int remoteClient, int ignoreClient, NetworkText text,
        int number, float number2, float number3, float number4, int number5, int number6, int number7)
    {
        if (!Combat || flushing || Main.netMode != NetmodeID.Server || remoteClient >= 0 || ignoreClient >= 0 ||
            !CompatibilityConfig.Current.PrioritySync) return false;
        var key = (msgType, number);
        int type, identity;
        bool low;
        if (msgType == MessageID.SyncNPC && (uint)number < Main.maxNPCs) {
            NPC n = Main.npc[number];
            type = n.type;
            identity = 0;
            low = n.active && n.life > 0 && !BossPart(n) && !n.townNPC && n.ModNPC == null &&
                n.CountsAsACritter && !n.netAlways && !BossReconnectResync.Providers.ContainsKey(n.type) && Distant(n.Center);
        }
        else if (msgType == MessageID.SyncProjectile && (uint)number < Main.maxProjectiles) {
            Projectile p = Main.projectile[number];
            type = p.type;
            identity = p.identity;
            low = p.active && Priority(p) == Tier.Low;
        }
        else return false;

        sent.Add(key);
        if (++traffic <= CompatibilityConfig.Current.SyncBudget || !low) {
            pending.Remove(key);
            return false;
        }
        pending.TryAdd(key, (type, identity, Main.GameUpdateCount + (uint)Math.Clamp(traffic / 20, 2, 10)));
        return true;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server) return;
        flushing = true;
        try {
            // Coalesce only ambient broadcasts. Bypass the queue for directed resync and combat.
            foreach (var (key, job) in pending) {
                if (Combat && unchecked((int)(Main.GameUpdateCount - job.Due)) < 0) continue;
                pending.Remove(key);
                Entity entity = key.Msg == MessageID.SyncNPC ? Main.npc[key.Slot] : Main.projectile[key.Slot];
                if (entity.active && (entity is NPC n ? n.type == job.Type :
                    entity is Projectile p && p.type == job.Type && p.identity == job.Identity))
                    NetMessage.SendData(key.Msg, number: key.Slot);
            }
            if (!Combat || !CompatibilityConfig.Current.PrioritySync) return;

            // Flush critical changes still waiting after vanilla and companion resync mods.
            foreach (var n in Main.ActiveNPCs)
                if (n.netUpdate && BossPart(n) && !sent.Contains((MessageID.SyncNPC, n.whoAmI)))
                    NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
            foreach (var p in Main.ActiveProjectiles)
                if (p.netUpdate && Priority(p) == Tier.Critical && !sent.Contains((MessageID.SyncProjectile, p.whoAmI)))
                    NetMessage.SendData(MessageID.SyncProjectile, number: p.whoAmI);
        }
        finally { flushing = false; }
    }

    public override void OnWorldUnload()
    {
        if (MiniProfilerSystem.Active) MiniProfilerSystem.Stop();
        ShaderTextureWarmup.LeaveWorld();
        pending.Clear();
        sent.Clear();
        Combat = false;
        WorldSnapshotManager.Clear();
        BossReconnectResync.Clear();
        CoopIFramesArbiter.Clear();
        WeaponBalance.ClearPreview();
        PacketQuarantineManager.Window.Reset();
        DiffCommand.ResetPeer();
    }
}
