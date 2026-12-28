using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace IEoOC.Compatibility.WorldGen;

internal enum ZoneStatus { Missing, OK, Shifted, Repaired }

internal sealed record Zone(string Key, string Owner, int Priority, Rectangle Bounds, ZoneStatus Status)
{
    internal Rectangle[] Outliers { get; init; } = [];
    internal int DungeonTiles { get; init; } = -1;
    internal IEnumerable<Rectangle> Parts => Outliers.Prepend(Bounds);
}

// Some bricks also appear in scattered ruins and on satellite islands. Group adjacent
// occupied 16-tile cells, retaining each component without reserving the gaps between them.
internal sealed class MarkerClusters
{
    private readonly Dictionary<Point, (Rectangle Area, int Count)> cells = new();

    internal void Add(int x, int y)
    {
        Point key = new(x / 16, y / 16);
        Rectangle tile = new(x, y, 1, 1);
        cells[key] = cells.TryGetValue(key, out var old)
            ? (Rectangle.Union(old.Area, tile), old.Count + 1) : (tile, 1);
    }

    internal Rectangle[] Components()
    {
        var result = new List<(Rectangle Area, int Count)>();
        var pending = new Stack<Point>();
        foreach (var first in cells.Keys.ToArray()) {
            if (!cells.Remove(first, out var group)) continue;
            pending.Push(first);
            while (pending.TryPop(out var cell))
                for (int x = cell.X - 1; x <= cell.X + 1; x++)
                    for (int y = cell.Y - 1; y <= cell.Y + 1; y++) {
                        Point next = new(x, y);
                        if (!cells.Remove(next, out var part)) continue;
                        group.Area = Rectangle.Union(group.Area, part.Area);
                        group.Count += part.Count;
                        pending.Push(next);
                    }
            result.Add(group);
        }
        return result.OrderByDescending(g => g.Count).Select(g => g.Area).ToArray();
    }
}

internal sealed class ReservationMap(int width, int height, int padding)
{
    internal readonly Dictionary<string, Zone> Zones = new(StringComparer.OrdinalIgnoreCase);
    internal int Width => width;
    internal int Height => height;
    internal int Padding => padding;
    internal int? CoastalGap;

    internal bool Inside(Rectangle r) => r.Width > 0 && r.Height > 0 && r.X >= 10 && r.Y >= 10 &&
        (long)r.X + r.Width <= width - 10 && (long)r.Y + r.Height <= height - 10;

    internal bool Free(Rectangle r, string key)
    {
        if (!Inside(r)) return false;
        r.Inflate(padding, padding);
        foreach (var zone in Zones.Values) {
            if (key.Equals(zone.Key, StringComparison.OrdinalIgnoreCase) || zone.Status == ZoneStatus.Missing) continue;
            if (zone.Bounds.Intersects(r)) return false;
            foreach (var part in zone.Outliers)
                if (part.Intersects(r)) return false;
        }
        return true;
    }

    internal IEnumerable<string> Intersections(Zone zone)
    {
        if (zone.Status == ZoneStatus.Missing) yield break;
        foreach (var other in Zones.Values) {
            if (zone.Key == other.Key || other.Status == ZoneStatus.Missing ||
                !zone.Parts.Any(a => other.Parts.Any(b => a.Intersects(b)))) continue;
            // The Lihzahrd altar belongs inside the temple.
            if ((zone.Key, other.Key) is ("altar", "temple") or ("temple", "altar")) continue;
            if (zone.Key == "dungeon" && other.DungeonTiles == 0 || other.Key == "dungeon" && zone.DungeonTiles == 0)
                continue;
            if (CoastalGap is >= 0 && (zone.Key, other.Key) is ("homeward", "depths") or ("depths", "homeward"))
                continue;
            yield return other.Key;
        }
    }

    internal Zone Reserve(Zone planned, int top, int bottom, Func<Rectangle, bool>? terrain = null)
    {
        if (Zones.TryGetValue(planned.Key, out var existing) && existing.Status != ZoneStatus.Missing)
            return existing;
        var slot = StructureShiftPlacer.Find(this, planned.Key, planned.Bounds, top, bottom, terrain);
        return Zones[planned.Key] = planned with {
            Bounds = slot ?? planned.Bounds,
            Status = slot == null ? ZoneStatus.Missing : slot == planned.Bounds ? ZoneStatus.OK : ZoneStatus.Shifted
        };
    }
}
