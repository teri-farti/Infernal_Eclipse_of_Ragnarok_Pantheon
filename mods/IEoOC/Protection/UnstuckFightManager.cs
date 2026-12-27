using IEoOC.Compatibility.CrashFixes;

namespace IEoOC.Protection;

internal static class UnstuckFightManager
{
    internal static readonly List<Action> Resetters = new();

    internal static void Run(int peer)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int count = 0;
        var bosses = new HashSet<int>();
        foreach (var n in Main.ActiveNPCs)
            if (n.boss || BossReconnectResync.Providers.ContainsKey(n.type) || NPCID.Sets.ShouldBeCountedAsBoss[n.type])
                bosses.Add(n.whoAmI);
        foreach (var n in Main.ActiveNPCs) {
            if (!bosses.Contains(n.whoAmI) && !bosses.Contains(n.realLife)) continue;
            n.active = false;
            count++;
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
        }
        foreach (var p in Main.ActiveProjectiles) {
            if (!(p.hostile && count > 0) && !PrioritySyncQueue.Telegraphs.Contains(p.type)) continue;
            p.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
        }
        foreach (var release in Resetters) {
            try { release(); }
            catch (Exception ex) { DiagnosticsLogger.Write(ex.ToString()); }
        }
        DiagnosticsLogger.Write($"unstuck requested by slot {peer}, stopped {count}, subworld={BossReconnectResync.CurrentSubworld()}");
        bool subworld = BossReconnectResync.CurrentSubworld() != "";
        if (!subworld) foreach (var p in Main.ActivePlayers) {
            if (p.dead) continue;
            var position = new Vector2(Main.spawnTileX * 16 + 8 - p.width / 2, Main.spawnTileY * 16 - p.height);
            p.Teleport(position);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.TeleportEntity, number: 0, number2: p.whoAmI, number3: position.X, number4: position.Y);
        }
        if (Main.netMode == NetmodeID.Server) Core.IEoOC.Packet(Op.Release).Send();
        else Release();
    }

    internal static void Release()
    {
        if (Main.dedServ) return;
        var p = Main.LocalPlayer;
        p.isControlledByFilm = false;
        p.frozen = p.stoned = p.webbed = p.noItems = false;
        p.SetTalkNPC(-1);
        Main.blockInput = false;
        Main.SetCameraLerp(0, 0);
        Main.screenPosition = p.Center - new Vector2(Main.screenWidth, Main.screenHeight) / 2;
        try { CutsceneRecovery.Release(); }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.ToString()); }
        if (BossReconnectResync.CurrentSubworld() != "" && ModLoader.TryGetMod("SubworldLibrary", out var library)) {
            try {
                var exit = library.Code.GetType("SubworldLibrary.SubworldSystem")?.GetMethod("Exit", Type.EmptyTypes)
                    ?? throw new MissingMethodException("SubworldSystem.Exit");
                exit.Invoke(null, null);
            }
            catch (Exception ex) {
                DiagnosticsLogger.Write($"PatchId=SubworldBackup exit failed: {ex}");
                Main.NewText(DiffCommand.Text("Failed"));
                return;
            }
        }
        Main.NewText(DiffCommand.Text("Released"));
        EclipsePanel.Cue("SafeBootAlert");
    }
}
