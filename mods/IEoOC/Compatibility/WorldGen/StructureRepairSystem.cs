using System.IO.Compression;
using System.Threading.Tasks;
using Terraria.DataStructures;

namespace IEoOC.Compatibility.WorldGen;

public sealed class StructureRepairSystem : ModSystem
{
    private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> ConsoleJobs = new();

    internal static void Schedule(Action action) => ConsoleJobs.Enqueue(action);
    public override void Load()
    {
        if (Main.dedServ) Main.OnTickForThirdPartySoftwareOnly += ConsoleTick;
    }

    private static void ConsoleTick()
    {
        while (ConsoleJobs.TryDequeue(out var task)) {
            try { task(); }
            catch (Exception ex) { DiagnosticsLogger.Write(ex.ToString()); }
        }
        Complete();
    }

    public override void Unload()
    {
        Main.OnTickForThirdPartySoftwareOnly -= ConsoleTick;
        ConsoleJobs.Clear();
    }

    private static (Zone Zone, Task<bool> Backup, int Peer)? pending;
    private static Rectangle Room(Rectangle r)
    {
        int w = Math.Min(61, r.Width), h = Math.Min(41, r.Height);
        return new(r.Center.X - w / 2, r.Center.Y - h / 2, w, h);
    }

    private static bool Sensitive(int x, int y)
    {
        var t = Main.tile[x, y];
        return TileEntity.ByPosition.ContainsKey(new Point16(x, y)) ||
            t.HasTile && (Main.tileContainer[t.TileType] || Main.tileSign[t.TileType] || TileID.Sets.BasicDresser[t.TileType]);
    }

    // Store names for modded IDs. Numeric IDs can change when a mod is added or removed.
    internal static byte[] Capture(Rectangle area)
    {
        Rectangle r = Room(area);
        using var buffer = new MemoryStream();
        using (var zip = new DeflateStream(buffer, CompressionLevel.Fastest, true))
        using (var w = new BinaryWriter(zip)) {
            w.Write((byte)1);
            w.Write(r.Width);
            w.Write(r.Height);
            for (int x = r.Left; x < r.Right; x++) for (int y = r.Top; y < r.Bottom; y++) {
                var t = Main.tile[x, y];
                bool skip = Sensitive(x, y);
                w.Write(skip);
                if (skip) continue;
                w.Write(t.HasTile);
                w.Write(t.HasTile ? TileLoader.GetTile(t.TileType)?.FullName ?? t.TileType.ToString() : "0");
                w.Write(WallLoader.GetWall(t.WallType)?.FullName ?? t.WallType.ToString());
                w.Write(t.TileFrameX); w.Write(t.TileFrameY);
                w.Write((byte)t.Slope); w.Write(t.IsHalfBlock);
                w.Write(t.LiquidAmount); w.Write((byte)t.LiquidType);
            }
        }
        return buffer.ToArray();
    }

    internal static void Request(string key, int peer)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || pending != null || !WorldAuditSystem.Rooms.ContainsKey(key)
            || !WorldAuditSystem.Map.Zones.TryGetValue(key, out var zone) || !WorldAuditSystem.Map.Inside(zone.Bounds)) {
            Notify(peer, "Failed"); return;
        }
        pending = (zone, WorldSnapshotManager.Capture("repair/" + key, peer), peer);
        Notify(peer, "BackingUp");
    }

    private static void Notify(int peer, string key)
    {
        if (Main.netMode == NetmodeID.SinglePlayer) Main.NewText(DiffCommand.Text(key));
        else if (peer < 0) Console.WriteLine(DiffCommand.Text(key));
        else {
            var p = Core.IEoOC.Packet(Op.Notice);
            p.Write(key);
            p.Send(peer);
        }
    }

    public override void PostUpdateWorld()
    {
        if (!Main.dedServ) Complete();
    }

    private static void Complete()
    {
        if (pending is not { } job || !job.Backup.IsCompleted) return;
        pending = null;
        if (!job.Backup.IsCompletedSuccessfully || !job.Backup.Result) { Notify(job.Peer, "BackupFailed"); return; }
        try {
            var zone = job.Zone;
            var r = Room(zone.Bounds);
            if (!WorldAuditSystem.Map.Inside(r)) throw new InvalidDataException();
            if (Restore(r, WorldAuditSystem.Rooms[zone.Key]) == 0) {
                Notify(job.Peer, "NoRepair");
                return;
            }
            WorldAuditSystem.Map.Zones[zone.Key] = zone with { Status = ZoneStatus.Repaired };
            if (Main.netMode == NetmodeID.Server) {
                NetMessage.SendTileSquare(-1, r.X, r.Y, r.Width, r.Height);
                NetMessage.SendData(MessageID.WorldData);
            }
            DiagnosticsLogger.Write($"Repair {zone.Key} {r} by slot {job.Peer}");
            Notify(job.Peer, "Repaired");
        }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.ToString()); Notify(job.Peer, "Failed"); }
    }

    private static int Restore(Rectangle r, byte[] data)
    {
        using var stream = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress);
        using var b = new BinaryReader(stream);
        if (b.ReadByte() != 1 || b.ReadInt32() != r.Width || b.ReadInt32() != r.Height) throw new InvalidDataException();
        var changes = new List<Action>();
        for (int x = r.Left; x < r.Right; x++) for (int y = r.Top; y < r.Bottom; y++) {
            if (b.ReadBoolean()) continue;
            bool exists = b.ReadBoolean();
            string tile = b.ReadString(), wall = b.ReadString();
            if (!(ushort.TryParse(tile, out ushort type) && type < TileID.Count))
                type = ModContent.Find<ModTile>(tile).Type;
            if (!(ushort.TryParse(wall, out ushort wallType) && wallType < WallID.Count))
                wallType = ModContent.Find<ModWall>(wall).Type;
            short fx = b.ReadInt16(), fy = b.ReadInt16();
            var slope = (SlopeType)b.ReadByte();
            bool half = b.ReadBoolean();
            byte amount = b.ReadByte(), liquid = b.ReadByte();
            if ((byte)slope > 4 || liquid > 3) throw new InvalidDataException();
            if (Sensitive(x, y)) continue;
            var t = Main.tile[x, y];
            // Only fill empty cells. Preserve furniture, wiring, paint and liquids.
            if (t.HasTile || t.HasActuator || t.RedWire || t.GreenWire || t.BlueWire || t.YellowWire ||
                t.TileColor != PaintID.None || t.WallColor != PaintID.None || t.LiquidAmount != 0 || amount != 0 ||
                t.WallType != WallID.None && t.WallType != wallType) continue;
            bool block = exists && !Main.tileFrameImportant[type];
            bool background = wallType != 0 && t.WallType == WallID.None;
            if (!block && !background) continue;
            changes.Add(() => {
                if (block) {
                    t.HasTile = true;
                    t.TileType = type;
                    t.TileFrameX = fx;
                    t.TileFrameY = fy;
                    t.Slope = slope;
                    t.IsHalfBlock = half;
                }
                if (background) t.WallType = wallType;
            });
        }
        if (stream.ReadByte() != -1) throw new InvalidDataException();
        foreach (var apply in changes) apply();
        DiagnosticsLogger.Write($"Repair filled {changes.Count} cells at {r}");
        return changes.Count;
    }

    public override void OnWorldUnload()
    {
        pending = null;
        ConsoleJobs.Clear();
    }
}
