using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace IEoOC.Compatibility.WorldGen;

public sealed class WorldAuditSystem : ModSystem
{
    internal sealed record Landmark(string Key, string ModName, string Pass, string Marker, int Priority = 50);
    internal static readonly Landmark[] Catalog = [
        new("dungeon", "Terraria", "Dungeon", "Dungeon", 100),
        new("temple", "Terraria", "Jungle Temple", "Temple", 100),
        new("sanctuary", "SOTS", "SOTS: Sanctuary", "InvidiaGatewayTile", 90),
        new("pyramid", "SOTS", "SOTS: Pyramid", "PyramidBrickTile", 90),
        new("lab", "Redemption", "Abandoned Lab", "LabPlatingTileUnsafe", 90),
        new("garden", "InfernumMode", "Prov Arena", "ProvidenceRoomDoorPedestal", 90),
        new("abyss", "CalamityMod", "Abyss", "AbyssGravel"),
        new("sunken", "CalamityMod", "Sunken Sea", "Navystone"),
        new("crag", "CalamityMod", "Brimstone Crag", "BrimstoneSlag"),
        new("homeward", "ContinentOfJourney", "Generating the Abyss", "AbyssBrick_WorldGen"),
        new("altar", "Terraria", "Lihzahrd Altars", "LihzahrdAltar", 100),
        new("depths", "ThoriumMod", "Aquatic Depths", "LeakyMarineBlock"),
        new("archmage", "EbonianMod", "Generating the Archmage's shack", "XHouseBrick")
    ];
    internal static ReservationMap Map = new(0, 0, 0);
    internal static readonly Dictionary<string, byte[]> Rooms = new();
    private static readonly Dictionary<ushort, Landmark> Markers = new();
    internal static string Seed = "";
    internal static bool Generating;
    internal static IEnumerable<Landmark> Enabled => Catalog.Where(z => z.ModName == "Terraria" || ModLoader.HasMod(z.ModName));

    public override void ClearWorld()
    {
        Map = new(Main.maxTilesX, Main.maxTilesY, WorldSizeAdapter.Padding(Main.maxTilesX, Main.maxTilesY, 20));
        Rooms.Clear();
        Markers.Clear();
        Seed = "";
        Generating = false;
        ProgressionChestGuard.Clear();
        BugReportExporter.GenerationLog = "";
        BugReportExporter.Audit = Report;
    }

    public override void PreWorldGen()
    {
        ClearWorld();
        Generating = true;
        Seed = Main.ActiveWorldFileData?.SeedText ?? "";
        foreach (var spec in Enabled.OrderByDescending(s => s.Priority)) {
            Map.Zones[spec.Key] = new(spec.Key, spec.ModName, spec.Priority, Rectangle.Empty, ZoneStatus.Missing);
            if (ModContent.TryFind<ModTile>(spec.ModName, spec.Marker, out var tile)) Markers[tile.Type] = spec;
        }
        Markers[TileID.LihzahrdBrick] = Catalog[1];
        Markers[TileID.LihzahrdAltar] = Catalog.Single(z => z.Key == "altar");
        Markers[TileID.BlueDungeonBrick] = Markers[TileID.GreenDungeonBrick] = Markers[TileID.PinkDungeonBrick] = Catalog[0];
        GenPassTimingLogger.Begin();
        ProgressionChestGuard.Start();
    }

    internal static void Record(Landmark spec, Rectangle area)
    {
        if (!Map.Inside(area)) return;
        var status = Map.Zones.TryGetValue(spec.Key, out var before) && before.Status == ZoneStatus.Shifted
            ? ZoneStatus.Shifted : ZoneStatus.OK;
        Map.Zones[spec.Key] = new(spec.Key, spec.ModName, spec.Priority, area, status);
        if (WorldProtectionConfig.Current.ProtectStructures) GenVars.structures?.AddProtectedStructure(area, Map.Padding);
    }

    internal static void Discover(string pass, bool final = false)
    {
        if (pass.Equals("Dungeon", StringComparison.OrdinalIgnoreCase) && GenVars.dMaxX > GenVars.dMinX)
            Record(Catalog[0], new(GenVars.dMinX, GenVars.dMinY, GenVars.dMaxX - GenVars.dMinX + 1, GenVars.dMaxY - GenVars.dMinY + 1));
        if (pass.Contains("Temple") && GenVars.tRight > GenVars.tLeft)
            Record(Catalog[1], new(GenVars.tLeft, GenVars.tTop, GenVars.tRight - GenVars.tLeft + 1, GenVars.tBottom - GenVars.tTop + 1));
        var selected = Markers.Where(kv => final || (kv.Value.ModName != "Terraria" || kv.Value.Key == "altar") &&
            pass.Contains(kv.Value.Pass, StringComparison.OrdinalIgnoreCase)).ToDictionary();
        if (selected.Count == 0) return;
        var found = new Dictionary<Landmark, Rectangle>();
        bool[] wanted = new bool[TileLoader.TileCount];
        foreach (var type in selected.Keys) wanted[type] = true;
        for (int x = 10; x < Main.maxTilesX - 10; x++)
            for (int y = 10; y < Main.maxTilesY - 10; y++) {
                var t = Main.tile[x, y];
                if (t.HasTile) ProgressionChestGuard.Tile(t.TileType, final);
                if (!t.HasTile || t.TileType >= wanted.Length || !wanted[t.TileType]) continue;
                var spec = selected[t.TileType];
                var point = new Rectangle(x, y, 1, 1);
                found[spec] = found.TryGetValue(spec, out var prev) ? Rectangle.Union(prev, point) : point;
            }
        foreach (var (spec, area) in found) {
            if (spec.ModName == "Terraria" && Map.Zones[spec.Key].Status == ZoneStatus.OK) continue;
            var bounds = area;
            if (spec.Key == "sanctuary" && area.Width < 64)
                bounds = new Rectangle(area.Center.X - 400, Main.UnderworldLayer + 5, 800, Main.maxTilesY - Main.UnderworldLayer - 60);
            else if (bounds.Width < 30 || bounds.Height < 20) bounds.Inflate(28, 18);
            bounds = Rectangle.Intersect(bounds, new(10, 10, Main.maxTilesX - 20, Main.maxTilesY - 20));
            Record(spec, bounds);
        }
        if (final) foreach (var spec in selected.Values.Distinct())
            if (!found.ContainsKey(spec)) Map.Zones[spec.Key] = Map.Zones[spec.Key] with { Status = ZoneStatus.Missing };
    }

    internal static Rectangle Reserve(string key, string owner, Rectangle planned, int priority)
    {
        if (!Generating || string.IsNullOrWhiteSpace(key) || !WorldProtectionConfig.Current.ProtectStructures || !Map.Inside(planned) ||
            Map.Zones.TryGetValue(key, out var existing) && existing.Status != ZoneStatus.Missing) return Rectangle.Empty;
        int[] layers = [10, (int)Main.worldSurface, (int)Main.rockLayer, Main.UnderworldLayer, Main.maxTilesY - 10];
        for (int i = 0; i < layers.Length - 1; i++) {
            if (planned.Center.Y >= layers[i + 1]) continue;
            var zone = Map.Reserve(new(key, owner, priority, planned, ZoneStatus.Missing), layers[i], layers[i + 1],
                r => r.Left >= Map.Padding && r.Top >= Map.Padding && r.Right <= Map.Width - Map.Padding &&
                    r.Bottom <= Map.Height - Map.Padding && GenVars.structures.CanPlace(r, Map.Padding));
            if (zone.Status == ZoneStatus.Missing) return Rectangle.Empty;
            GenVars.structures.AddProtectedStructure(zone.Bounds, Map.Padding);
            return zone.Bounds;
        }
        return Rectangle.Empty;
    }

    public override void PostWorldGen()
    {
        try {
            Discover("", true);
            if (WorldProtectionConfig.Current.SmoothSeams) BiomeSeamSmoother.Run();
            if (WorldProtectionConfig.Current.ChestGuard) ProgressionChestGuard.Finish();
            foreach (var zone in Map.Zones.Values.Where(z => z.Status != ZoneStatus.Missing))
                Rooms[zone.Key] = StructureRepairSystem.Capture(zone.Bounds);
            GenPassTimingLogger.Log(Report());
        }
        finally { Generating = false; ProgressionChestGuard.Clear(); GenPassTimingLogger.End(); }
    }

    public override void SaveWorldData(TagCompound tag)
    {
        tag["seed"] = Seed;
        tag["zones"] = Map.Zones.Values.Select(z => new TagCompound {
            ["key"] = z.Key, ["owner"] = z.Owner, ["priority"] = z.Priority, ["status"] = (int)z.Status,
            ["bounds"] = new[] { z.Bounds.X, z.Bounds.Y, z.Bounds.Width, z.Bounds.Height },
            ["room"] = Rooms.GetValueOrDefault(z.Key, [])
        }).ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Seed = tag.GetString("seed");
        foreach (var data in tag.GetList<TagCompound>("zones")) {
            int[] p = data.GetIntArray("bounds");
            if (p.Length != 4) continue;
            string key = data.GetString("key");
            Rectangle r = new(p[0], p[1], p[2], p[3]);
            var state = (ZoneStatus)data.GetInt("status");
            if (!Map.Inside(r) || !Enum.IsDefined(state)) {
                state = ZoneStatus.Missing;
                r = Rectangle.Empty;
            }
            Map.Zones[key] = new(key, data.GetString("owner"), data.GetInt("priority"), r, state);
            var room = data.GetByteArray("room");
            if (room.Length > 0 && state != ZoneStatus.Missing) Rooms[key] = room;
        }
        BugReportExporter.GenerationLog = GenPassTimingLogger.PathName;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Seed);
        writer.Write((ushort)Map.Zones.Count);
        foreach (var z in Map.Zones.Values) {
            writer.Write(z.Key); writer.Write(z.Owner); writer.Write((byte)z.Status);
            writer.Write(z.Bounds.X); writer.Write(z.Bounds.Y); writer.Write(z.Bounds.Width); writer.Write(z.Bounds.Height);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        Seed = reader.ReadString();
        Map.Zones.Clear();
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++) {
            string key = reader.ReadString(), owner = reader.ReadString();
            var state = (ZoneStatus)reader.ReadByte();
            Map.Zones[key] = new(key, owner, 0, new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()), state);
        }
    }

    internal static string Report()
    {
        var rows = new List<string> { DiffCommand.Text("Seed", Seed) };
        foreach (var zone in Map.Zones.Values) {
            var c = zone.Bounds.Center;
            int dx = (c.X - Main.maxTilesX / 2) * 2;
            string where = zone.Bounds == Rectangle.Empty ? "—" : DiffCommand.Text("Location", c.X, c.Y,
                Math.Abs(dx), DiffCommand.Text(dx < 0 ? "West" : "East"), (int)((c.Y - Main.worldSurface) * 2));
            rows.Add($"{zone.Key} [{zone.Owner}] {zone.Status} {where}");
        }
        return string.Join("\n", rows);
    }

    public override void OnWorldUnload() { ClearWorld(); GenPassTimingLogger.End(); }
}
