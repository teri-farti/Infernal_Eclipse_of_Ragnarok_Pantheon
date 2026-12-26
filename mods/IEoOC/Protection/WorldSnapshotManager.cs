using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MonoMod.RuntimeDetour;
using Terraria.IO;

namespace IEoOC.Protection;

internal static class WorldSnapshotManager
{
    private static readonly SemaphoreSlim Writer = new(1);
    private static readonly object? SaveGate = typeof(WorldFile).GetField("IOLock",
        BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);

    internal static void Notify(bool success)
    {
        if (Main.dedServ) return;
        EclipsePanel.Cue(success ? "SnapshotSaved" : "SafeBootAlert");
    }

    internal static Task<bool> Capture(string reason, int peer = -1)
    {
        var world = Main.ActiveWorldFileData;
        if (Main.netMode == NetmodeID.MultiplayerClient) return Task.FromResult(false);
        var requester = (uint)peer < Main.maxPlayers ? Main.player[peer] : null;
        void Complete(bool success)
        {
            if (world != Main.ActiveWorldFileData) return;
            if (Main.netMode == NetmodeID.SinglePlayer) Notify(success);
            else if (Main.netMode == NetmodeID.Server && requester is { active: true } && Main.player[peer] == requester) {
                var p = Core.IEoOC.Packet(Op.BackupResult);
                p.Write(success);
                p.Send(peer);
            }
        }
        if (world == null || world.IsCloudSave || SaveGate == null || string.IsNullOrEmpty(world.Path)) {
            Main.QueueMainThreadAction(() => Complete(false));
            return Task.FromResult(false);
        }
        string file = world.Path;
        string folder = Path.Combine(Main.SavePath, "Worlds", "IEoOC_Snapshots", Path.GetFileNameWithoutExtension(file));
        int keep = Math.Clamp(WorldProtectionConfig.Current.Snapshots, 1, 30);
        var task = Task.Run(() => Copy(file, folder, keep, reason));
        _ = task.ContinueWith(t => Main.QueueMainThreadAction(() => Complete(t.IsCompletedSuccessfully && t.Result)),
            TaskScheduler.Default);
        return task;
    }

    private static (long, DateTime) Stamp(string path)
    {
        var f = new FileInfo(path);
        if (!f.Exists || f.Length == 0) throw new IOException("Missing world file: " + path);
        return (f.Length, f.LastWriteTimeUtc);
    }

    private static async Task<bool> Copy(string file, string folder, int keep, string reason)
    {
        string[] paths = [file, Path.ChangeExtension(file, ".twld")];
        string pending = Path.Combine(folder, ".partial-" + Guid.NewGuid().ToString("N"));
        await Writer.WaitAsync();
        try {
            Directory.CreateDirectory(pending);
            for (int attempt = 0; attempt < 3; attempt++) {
                (long, DateTime)[] before;
                // Do not hold tML's TryEnter lock across disk I/O. A concurrent save invalidates the copy.
                lock (SaveGate!) before = paths.Select(Stamp).ToArray();
                foreach (var source in paths) {
                    await using var input = new FileStream(source, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete, 65536, true);
                    await using var output = File.Create(Path.Combine(pending, Path.GetFileName(source)));
                    await input.CopyToAsync(output);
                }
                lock (SaveGate!)
                    if (!before.SequenceEqual(paths.Select(Stamp))) continue;
                File.WriteAllText(Path.Combine(pending, "reason.txt"), reason);
                Directory.Move(pending, Path.Combine(folder, $"snapshot-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{Guid.NewGuid():N}"));
                foreach (var old in Directory.GetDirectories(folder, "snapshot-*").OrderDescending().Skip(keep))
                    if (File.Exists(Path.Combine(old, "reason.txt"))) Directory.Delete(old, true);
                DiagnosticsLogger.Write("Snapshot completed: " + reason);
                return true;
            }
            throw new IOException("World changed during snapshot");
        }
        catch (Exception ex) { DiagnosticsLogger.Write($"Snapshot failed {reason}: {ex}"); return false; }
        finally {
            Writer.Release();
            try { if (Directory.Exists(pending)) Directory.Delete(pending, true); }
            catch (Exception ex) { DiagnosticsLogger.Write(ex.Message); }
        }
    }

    internal static void Install()
    {
        if (!ModLoader.TryGetMod("SubworldLibrary", out var library)) return;
        if (Main.dedServ) {
            SafeDetourManager.Add("SubworldBackup", () => {
                var move = library.Code.GetType("SubworldLibrary.SubworldSystem")?.GetMethod("MovePlayerToSubserver",
                    BindingFlags.NonPublic | BindingFlags.Static, [typeof(int), typeof(ushort)]) ?? throw new MissingMethodException();
                var hook = new Hook(move, (Action<Action<int, ushort>, int, ushort>)BeforeMove);
                return hook.Dispose;
            });
            return;
        }
        SafeDetourManager.Add("SubworldBackup", () => {
            var target = library.Code.GetType("SubworldLibrary.SubworldSystem")?.GetMethod("BeginEntering",
                BindingFlags.NonPublic | BindingFlags.Static, [typeof(int)]) ?? throw new MissingMethodException();
            var hook = new Hook(target, (Action<Action<int>, int>)BeforeEnter);
            return hook.Dispose;
        });
    }

    private static Task<bool>? groupSnapshot;
    private static long lastMove;
    private static bool entering;

    private static void AfterSnapshot(Task<bool> backup, Action resume)
    {
        var world = Main.ActiveWorldFileData;
        _ = backup.ContinueWith(task => Main.QueueMainThreadAction(() => {
            if (world != Main.ActiveWorldFileData) return;
            if (task.IsCompletedSuccessfully && task.Result) resume();
            else {
                entering = false;
                DiagnosticsLogger.Write("Subworld transition cancelled: " + DiffCommand.Text("BackupFailed"));
                if (!Main.dedServ) Main.NewText(DiffCommand.Text("BackupFailed"));
            }
        }), TaskScheduler.Default);
    }

    internal static void Clear()
    {
        groupSnapshot = null;
        entering = false;
        lastMove = 0;
    }
    private static void BeforeMove(Action<int, ushort> orig, int peer, ushort index)
    {
        long now = Environment.TickCount64;
        if (index == ushort.MaxValue || BossReconnectResync.CurrentSubworld() != "" ||
            (uint)peer >= Main.maxPlayers || !Main.player[peer].active) {
            orig(peer, index);
            return;
        }
        if (groupSnapshot == null || now - lastMove > 5000) {
            lastMove = now;
            groupSnapshot = Capture("Subserver/" + index, peer);
        }
        var player = Main.player[peer];
        AfterSnapshot(groupSnapshot, () => {
            if (Main.player[peer] == player && player.active) orig(peer, index);
        });
    }

    private static void BeforeEnter(Action<int> orig, int index)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || BossReconnectResync.CurrentSubworld() != "" || index < 0) {
            orig(index);
            return;
        }
        if (entering) return;
        entering = true;
        AfterSnapshot(Capture("Subworld/" + index), () => {
            entering = false;
            orig(index);
        });
    }
}
