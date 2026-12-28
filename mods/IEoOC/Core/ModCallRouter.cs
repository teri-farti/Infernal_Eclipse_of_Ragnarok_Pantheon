namespace IEoOC.Core;

internal static class ModCallRouter
{
    internal static object Call(object[] args) => args switch {
        ["Version"] => 1,
        ["Reserve", string key, string owner, Rectangle r, int priority] => WorldAuditSystem.Reserve(key, owner, r, priority),
        ["Crowding", int width, int height] => WorldSizeWarningUI.Estimate(width, height),
        ["WorldAudit"] => WorldAuditSystem.Report(),
        ["Snapshot", string reason] => WorldSnapshotManager.Capture(reason),
        ["Snapshot", string reason, int peer] => WorldSnapshotManager.Capture(reason, peer),
        ["SafeBoot"] => SafeBootGuard.Safe,
        ["SafeBootReader"] => (Func<bool>)(static () => SafeBootGuard.Safe),
        ["ReduceBloomReader"] => (Func<bool>)(static () => AdaptiveBossPerfController.Budget.ReduceBloom),
        ["SubworldReader"] => (Func<string>)BossReconnectResync.CurrentSubworld,
        ["BootState"] => SafeBootModalUI.State,
        ["Report"] => BugReportExporter.Export(),
        ["Profile"] => RebalanceConfig.Current.Balance.ToString(),
        ["SoftCap", float bonus] => BalanceRules.Cap(bonus),
        ["DamagePreview", Player player, Item item] => WeaponBalance.Preview(player, item),
        ["CappedDamage", Item item, float bonus] => WeaponBalance.Applies(item) ? BalanceRules.Cap(bonus) : bonus,
        ["RegisterRecovery", int type, Action<NPC> reset] => UnkillableBossDetector.Recover.TryAdd(type, reset),
        ["RegisterReset", Action reset] => RegisterReset(reset),
        ["Profiler"] => MiniProfilerHUD.Top.ToArray(),
        ["AllowParticle", Vector2 point] => VisualNoiseBudgetSystem.AllowVisual(point),
        ["UpdateDecorativeTileEntity", Vector2 point] => VisualNoiseBudgetSystem.UpdateDecoration(point),
        ["RegisterTelegraph", int id] when id > 0 => PrioritySyncQueue.RegisterTelegraph(id),
        ["RegisterTelegraphSound", string path] => AudioChannelOptimizer.Protect(path),
        ["RegisterTelegraphSound", Terraria.Audio.SoundStyle style] => AudioChannelOptimizer.Protect(style.SoundPath),
        ["RegisterPhase", int type, Func<NPC, (int, Rectangle, int, bool)> provider] when type > 0 =>
            BossReconnectResync.Providers.TryAdd(type, provider),
        ["GetPhase", NPC n] => BossReconnectResync.State(n),
        ["GetSnapshot", int slot] => BossReconnectResync.Snapshot.GetValueOrDefault(slot),
        ["GetSubworld"] => BossReconnectResync.CurrentSubworld(),
        ["ClientAllowed", Mod m] => ClientSideSyncGuard.Allowed(m),
        ["ResetQuarantine"] => Reset(),
        _ => false
    };

    private static bool RegisterReset(Action action)
    {
        UnstuckFightManager.Resetters.Add(action);
        return true;
    }

    internal static bool Reset()
    {
        PacketQuarantineManager.Window.Reset();
        return true;
    }
}
