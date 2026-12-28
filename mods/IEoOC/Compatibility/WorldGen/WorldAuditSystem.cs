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
        new("planetarium", "SOTS", "SOTS: Planetarium", "AvaritianPlatingTile", 90),
        new("gathic", "Redemption", "Icy Ancient Decal", "GathicFroststoneBrickTile", 80),
        new("blossom", "InfernumMode", "Growing garden", "SakuraTreetopTile", 90),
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
    private static readonly Dictionary<string, Rectangle> Planned = new();
    private static readonly Dictionary<ushort, Landmark> Markers = new();
    private static readonly HashSet<Point> PyramidBricks = new();
    private static bool measuredPyramid;
    internal static string Seed = "";
    internal static bool Generating;
    internal static IEnumerable<Landmark> Enabled => Catalog.Where(z => z.ModName == "Terraria" || ModLoader.HasMod(z.ModName));

    public override void ClearWorld()
    {
        Map = new(Main.maxTilesX, Main.maxTilesY, WorldSizeAdapter.Padding(Main.maxTilesX, Main.maxTilesY, 20));
        Rooms.Clear();
        Markers.Clear();
        PyramidBricks.Clear();
        measuredPyramid = false;
        Planned.Clear();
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
        if (ModContent.TryFind<ModTile>("Redemption", "GathicColdstoneBrickTile", out var cold))
            Markers[cold.Type] = Catalog.Single(z => z.Key == "gathic");
        Markers[TileID.LihzahrdBrick] = Catalog[1];
        Markers[TileID.LihzahrdAltar] = Catalog.Single(z => z.Key == "altar");
        Markers[TileID.BlueDungeonBrick] = Markers[TileID.GreenDungeonBrick] = Markers[TileID.PinkDungeonBrick] = Catalog[0];
        GenPassTimingLogger.Begin();
        ProgressionChestGuard.Start();
    }

    internal static Rectangle Plan(string key, Rectangle proposed, int top, int bottom, Func<Rectangle, bool>? terrain)
    {
        if (!Generating || !Map.Zones.TryGetValue(key, out var zone) || !Map.Inside(proposed)) return proposed;
        var result = proposed;
        if (WorldProtectionConfig.Current.ProtectStructures && !Map.Free(proposed, key)) {
            var chests = Main.chest.Where(c => c != null).Select(c => new Rectangle(c.x, c.y, 2, 2)).ToArray();
            var slot = StructureShiftPlacer.Find(Map, key, proposed, top, bottom,
                r => (terrain == null || terrain(r)) && !chests.Any(b => b.Intersects(r)));
            if (slot.HasValue) result = slot.Value;
            else GenPassTimingLogger.Log($"Conflict: no safe site for {key} at {proposed}");
        }
        Planned[key] = result;
        if (result != proposed) Map.Zones[key] = zone with { Bounds = result, Status = ZoneStatus.Shifted };
        GenPassTimingLogger.Log($"Placement {key} {proposed} -> {result}");
        return result;
    }

    internal static void Record(Landmark spec, Rectangle area, Rectangle[]? outliers = null)
    {
        if (!Map.Inside(area)) return;
        var status = Map.Zones.TryGetValue(spec.Key, out var before) && before.Status == ZoneStatus.Shifted
            ? ZoneStatus.Shifted : ZoneStatus.OK;
        var zone = new Zone(spec.Key, spec.ModName, spec.Priority, area, status) { Outliers = outliers ?? [] };
        Map.Zones[spec.Key] = zone;
        if (WorldProtectionConfig.Current.ProtectStructures)
            foreach (var part in zone.Parts) GenVars.structures?.AddProtectedStructure(part, Map.Padding);
    }

    internal static void BeforePass(string pass)
    {
        if (pass != "SOTS: Pyramid" || !ModContent.TryFind<ModTile>("SOTS", "PyramidBrickTile", out var brick)) return;
        // GenerateBiomeChestIslands and GenerateCoconutIsland also use pyramid bricks.
        // Attribute only the tiles actually added during the named pyramid pass.
        PyramidBricks.Clear();
        for (int x = 10; x < Main.maxTilesX - 10; x++)
            for (int y = 10; y < Main.maxTilesY - 10; y++) {
                var t = Main.tile[x, y];
                if (t.HasTile && t.TileType == brick.Type) PyramidBricks.Add(new(x, y));
            }
        measuredPyramid = true;
    }

    internal static void Discover(string pass, bool final = false)
    {
        if (pass.Equals("Dungeon", StringComparison.OrdinalIgnoreCase) && GenVars.dMaxX > GenVars.dMinX)
            Record(Catalog[0], new(GenVars.dMinX, GenVars.dMinY, GenVars.dMaxX - GenVars.dMinX + 1, GenVars.dMaxY - GenVars.dMinY + 1));
        if (pass.Contains("Temple") && GenVars.tRight > GenVars.tLeft)
            Record(Catalog[1], new(GenVars.tLeft, GenVars.tTop, GenVars.tRight - GenVars.tLeft + 1, GenVars.tBottom - GenVars.tTop + 1));
        if (pass == "Prov Arena" && ModLoader.TryGetMod("InfernumMode", out var infernum) &&
            infernum.Code.GetType("InfernumMode.Core.GlobalInstances.Systems.WorldSaveSystem")?
                .GetProperty("ProvidenceArena")?.GetValue(null) is Rectangle arena && Map.Inside(arena))
            Planned["garden"] = arena;
        var selected = Markers.Where(kv => final || (kv.Value.ModName != "Terraria" || kv.Value.Key == "altar") &&
            pass.Equals(kv.Value.Pass, StringComparison.OrdinalIgnoreCase) ||
            kv.Value.Key == "depths" && pass == "Thorium Mod: Aquatic Depths").ToDictionary();
        if (selected.Count == 0) return;
        var found = new Dictionary<Landmark, Rectangle>();
        var generated = new HashSet<Point>();
        var mazeTop = new int[Main.maxTilesX];
        var seaBottom = new int[Main.maxTilesX];
        var scattered = selected.Values.Distinct().Where(s => s.Key is "gathic" or "planetarium" or "pyramid")
            .ToDictionary(s => s, _ => new MarkerClusters());
        bool[] wanted = new bool[TileLoader.TileCount];
        foreach (var type in selected.Keys) wanted[type] = true;
        for (int x = 10; x < Main.maxTilesX - 10; x++)
            for (int y = 10; y < Main.maxTilesY - 10; y++) {
                var t = Main.tile[x, y];
                if (t.HasTile) ProgressionChestGuard.Tile(t.TileType, final);
                if (!t.HasTile || t.TileType >= wanted.Length || !wanted[t.TileType]) continue;
                var spec = selected[t.TileType];
                if (spec.Key == "pyramid" && measuredPyramid) {
                    if (PyramidBricks.Contains(new(x, y)) != final) continue;
                    if (!final) generated.Add(new(x, y));
                }
                // Compare the two irregular coastlines column by column. A non-negative
                // minimum means the last marine block is above the first maze brick everywhere.
                if (final && spec.Key == "depths") seaBottom[x] = y;
                if (final && spec.Key == "homeward" && mazeTop[x] == 0) mazeTop[x] = y;
                if (scattered.TryGetValue(spec, out var clusters)) clusters.Add(x, y);
                var point = new Rectangle(x, y, 1, 1);
                found[spec] = found.TryGetValue(spec, out var prev) ? Rectangle.Union(prev, point) : point;
            }
        if (measuredPyramid && !final && pass == "SOTS: Pyramid") {
            PyramidBricks.Clear();
            PyramidBricks.UnionWith(generated);
        }
        if (final) {
            Map.CoastalGap = Enumerable.Range(0, Main.maxTilesX).Where(x => mazeTop[x] > 0 && seaBottom[x] > 0)
                .Select(x => (int?)(mazeTop[x] - seaBottom[x] - 1)).Min();
            if (Map.CoastalGap.HasValue) GenPassTimingLogger.Log($"Coastal marker gap={Map.CoastalGap}");
            PyramidBricks.Clear();
        }
        foreach (var (spec, area) in found) {
            if (spec.ModName == "Terraria" && Map.Zones[spec.Key].Status == ZoneStatus.OK) continue;
            var bounds = area;
            Rectangle[] outliers = [];
            if (scattered.TryGetValue(spec, out var clusters)) {
                var parts = clusters.Components();
                bounds = parts[0];
                outliers = parts[1..];
            }
            if (Planned.TryGetValue(spec.Key, out var footprint) && footprint.Intersects(area))
                bounds = footprint;
            else if (spec.Key == "sanctuary" && area.Width < 64)
                bounds = new Rectangle(area.Center.X - 400, Main.UnderworldLayer + 5, 800, Main.maxTilesY - Main.UnderworldLayer - 60);
            else if (bounds.Width < 30 || bounds.Height < 20) bounds.Inflate(28, 18);
            bounds = Rectangle.Intersect(bounds, new(10, 10, Main.maxTilesX - 20, Main.maxTilesY - 20));
            Record(spec, bounds, outliers);
        }
        if (final) foreach (var spec in Enabled)
            if (!found.ContainsKey(spec)) Map.Zones[spec.Key] = Map.Zones[spec.Key] with { Status = ZoneStatus.Missing };
        if (final && Map.Zones.TryGetValue("dungeon", out var dungeon) && dungeon.Status != ZoneStatus.Missing) {
            // The dungeon's large bounding rectangle encloses empty natural caves between corridors.
            foreach (var zone in Map.Zones.Values.ToArray()) {
                if (zone.Key == "dungeon" || zone.Status == ZoneStatus.Missing ||
                    !zone.Parts.Any(p => dungeon.Bounds.Intersects(p))) continue;
                int contact = 0;
                foreach (var area in zone.Parts.Select(p => Rectangle.Intersect(p, dungeon.Bounds)))
                    for (int x = area.Left; x < area.Right; x++)
                        for (int y = area.Top; y < area.Bottom; y++) {
                            var tile = Main.tile[x, y];
                            if (tile.HasTile && Main.tileDungeon[tile.TileType] || Main.wallDungeon[tile.WallType]) contact++;
                        }
                Map.Zones[zone.Key] = zone with { DungeonTiles = contact };
                GenPassTimingLogger.Log($"Dungeon contact {zone.Key} tiles={contact}");
            }
        }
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
        if (Map.CoastalGap is int gap) tag["coastalGap"] = gap;
        tag["zones"] = Map.Zones.Values.Select(z => new TagCompound {
            ["key"] = z.Key, ["owner"] = z.Owner, ["priority"] = z.Priority, ["status"] = (int)z.Status,
            ["dungeonTiles"] = z.DungeonTiles,
            ["bounds"] = new[] { z.Bounds.X, z.Bounds.Y, z.Bounds.Width, z.Bounds.Height },
            ["outliers"] = z.Outliers.SelectMany(p => new[] { p.X, p.Y, p.Width, p.Height }).ToArray(),
            ["room"] = Rooms.GetValueOrDefault(z.Key, [])
        }).ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Seed = tag.GetString("seed");
        Map.CoastalGap = tag.ContainsKey("coastalGap") ? tag.GetInt("coastalGap") : null;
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
            var parts = data.GetIntArray("outliers").Chunk(4).Where(v => v.Length == 4)
                .Select(v => new Rectangle(v[0], v[1], v[2], v[3])).Where(Map.Inside).ToArray();
            Map.Zones[key] = new(key, data.GetString("owner"), data.GetInt("priority"), r, state) {
                Outliers = parts, DungeonTiles = data.ContainsKey("dungeonTiles") ? data.GetInt("dungeonTiles") : -1
            };
            var room = data.GetByteArray("room");
            if (room.Length > 0 && state != ZoneStatus.Missing) Rooms[key] = room;
        }
        BugReportExporter.GenerationLog = GenPassTimingLogger.PathName;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Seed);
        writer.Write(Map.CoastalGap ?? int.MinValue);
        writer.Write((ushort)Map.Zones.Count);
        foreach (var z in Map.Zones.Values) {
            writer.Write(z.Key); writer.Write(z.Owner); writer.Write((byte)z.Status);
            writer.Write(z.Bounds.X); writer.Write(z.Bounds.Y); writer.Write(z.Bounds.Width); writer.Write(z.Bounds.Height);
            writer.Write(z.DungeonTiles);
            writer.Write(checked((ushort)z.Outliers.Length));
            foreach (var p in z.Outliers) {
                writer.Write((ushort)p.X); writer.Write((ushort)p.Y); writer.Write((ushort)p.Width); writer.Write((ushort)p.Height);
            }
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        string seed = reader.ReadString();
        var incoming = new ReservationMap(Main.maxTilesX, Main.maxTilesY, Map.Padding);
        int gap = reader.ReadInt32();
        if (gap != int.MinValue) incoming.CoastalGap = gap;
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++) {
            string key = reader.ReadString(), owner = reader.ReadString();
            var state = (ZoneStatus)reader.ReadByte();
            Rectangle r = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            if (!Enum.IsDefined(state) || state != ZoneStatus.Missing && !incoming.Inside(r))
                throw new InvalidDataException("Invalid world audit zone");
            int dungeonTiles = reader.ReadInt32();
            var parts = new Rectangle[reader.ReadUInt16()];
            for (int j = 0; j < parts.Length; j++) {
                parts[j] = new(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16());
                if (!incoming.Inside(parts[j])) throw new InvalidDataException("Invalid world audit bounds");
            }
            incoming.Zones.Add(key, new(key, owner, 0, r, state) { Outliers = parts, DungeonTiles = dungeonTiles });
        }
        Map = incoming;
        Seed = seed;
    }

    internal static string Report()
    {
        var rows = new List<string> { DiffCommand.Text("Seed", Seed) };
        foreach (var zone in Map.Zones.Values) {
            var c = zone.Bounds.Center;
            int dx = (c.X - Main.maxTilesX / 2) * 2;
            string where = zone.Bounds == Rectangle.Empty ? "—" : DiffCommand.Text("Location", c.X, c.Y,
                Math.Abs(dx), DiffCommand.Text(dx < 0 ? "West" : "East"), (int)((c.Y - Main.worldSurface) * 2));
            var overlaps = Map.Intersections(zone).Order().ToArray();
            string conflict = overlaps.Length == 0 ? "" : " BoundsOverlap=" + string.Join(",", overlaps);
            string parts = zone.Outliers.Length == 0 ? "" : $" parts={zone.Outliers.Length + 1}";
            if (zone.Key == "depths" && Map.CoastalGap.HasValue) parts += $" coastalGap={Map.CoastalGap}";
            if (zone.DungeonTiles >= 0) parts += $" dungeonTiles={zone.DungeonTiles}";
            string status = overlaps.Length == 0 ? zone.Status.ToString() : "Overlap";
            rows.Add($"{zone.Key} [{zone.Owner}] {status} {where} {zone.Bounds}{parts}{conflict}");
        }
        return string.Join("\n", rows);
    }

    public override void OnWorldUnload() { ClearWorld(); GenPassTimingLogger.End(); }
}
