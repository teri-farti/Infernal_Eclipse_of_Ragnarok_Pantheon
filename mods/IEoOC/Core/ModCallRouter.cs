namespace IEoOC.Core;

internal static class ModCallRouter
{
    internal static object Call(object[] args) => args switch {
        ["Version"] => 1,
        ["RegisterTelegraph", int id] when id > 0 => PrioritySyncQueue.Telegraphs.Add(id),
        ["RegisterPhase", int type, Func<NPC, (int, Rectangle, int, bool)> provider] when type > 0 =>
            BossReconnectResync.Providers.TryAdd(type, provider),
        ["GetPhase", NPC n] => BossReconnectResync.State(n),
        ["GetSnapshot", int slot] => BossReconnectResync.Snapshot.GetValueOrDefault(slot),
        ["GetSubworld"] => BossReconnectResync.CurrentSubworld(),
        ["ClientAllowed", Mod m] => ClientSideSyncGuard.Allowed(m),
        ["ResetQuarantine"] => Reset(),
        _ => false
    };

    internal static bool Reset()
    {
        PacketQuarantineManager.Window.Reset();
        return true;
    }
}
