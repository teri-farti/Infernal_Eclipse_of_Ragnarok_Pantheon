using Terraria.Chat;

namespace IEoOC.Protection;

public sealed class UnkillableBossDetector : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private uint ticks;
    private int life;
    internal static readonly Dictionary<int, Action<NPC>> Recover = new();
    private static readonly bool ScriptedVanilla = CoopIFramesArbiter.Infernum || ModLoader.HasMod("FargowiltasSouls");

    public override void OnSpawn(NPC npc, Terraria.DataStructures.IEntitySource source)
    {
        if (npc.boss) CoopIFramesArbiter.Invalidate();
    }

    public override void PostAI(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !npc.boss || !WorldProtectionConfig.Current.RecoverBosses) return;
        bool invalid = !float.IsFinite(npc.Center.X) || !float.IsFinite(npc.Center.Y);
        // A read-only phase provider is not permission to move a scripted boss.
        if (!invalid && !Recover.ContainsKey(npc.type) && (npc.ModNPC?.Mod.Name is
            "InfernumMode" or "NoxusBoss" or "FargowiltasSouls" or "CalamityMod" ||
            npc.ModNPC == null && ScriptedVanilla)) {
            ticks = 0;
            return;
        }
        var state = BossReconnectResync.State(npc);
        if (npc.life != life || state.Transition || npc.immortal || npc.dontTakeDamage || npc.life <= 0 ||
            npc.realLife >= 0 && npc.realLife != npc.whoAmI) { ticks = 0; life = npc.life; return; }
        Player? nearest = null;
        float distance = float.MaxValue;
        foreach (var p in Main.ActivePlayers) {
            if (p.dead || p.ghost) continue;
            float d = invalid ? 0 : npc.Distance(p.Center);
            if (d < distance) { nearest = p; distance = d; }
        }
        bool outside = state.Arena != Rectangle.Empty && !state.Arena.Intersects(npc.Hitbox);
        if (nearest == null || !invalid && !outside && distance < 5200) { ticks = 0; return; }
        if (++ticks < 60 * Math.Clamp(WorldProtectionConfig.Current.StuckSeconds, 15, 180)) return;
        ticks = 0;
        var point = nearest.Center - new Vector2(0, 400);
        if (state.Arena != Rectangle.Empty) point = state.Arena.Center.ToVector2();
        point = Vector2.Clamp(point, new Vector2(320), new Vector2(Main.maxTilesX * 16 - 320, Main.maxTilesY * 16 - 320));
        npc.Center = point;
        npc.velocity = Vector2.Zero;
        npc.TargetClosest();
        if (Recover.TryGetValue(npc.type, out var reset)) reset(npc);
        else if (npc.ModNPC == null) Array.Clear(npc.ai);
        npc.netUpdate = true;
        DiagnosticsLogger.Write($"Recovered {npc.FullName} at {point} invalid={invalid}");
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey("Mods.IEoOC.Recover", npc.FullName), Color.Orange);
        else Main.NewText(DiffCommand.Text("Recover", npc.FullName), Color.Orange);
    }
}
