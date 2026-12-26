using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace IEoOC.Compatibility.WorldGen;

internal enum ZoneStatus { Missing, OK, Shifted, Repaired }

internal sealed record Zone(string Key, string Owner, int Priority, Rectangle Bounds, ZoneStatus Status);

internal sealed class ReservationMap(int width, int height, int padding)
{
    internal readonly Dictionary<string, Zone> Zones = new(StringComparer.OrdinalIgnoreCase);
    internal int Width => width;
    internal int Height => height;
    internal int Padding => padding;

    internal bool Inside(Rectangle r) => r.Width > 0 && r.Height > 0 && r.X >= 10 && r.Y >= 10 &&
        (long)r.X + r.Width <= width - 10 && (long)r.Y + r.Height <= height - 10;

    internal bool Free(Rectangle r, string key)
    {
        if (!Inside(r)) return false;
        r.Inflate(padding, padding);
        foreach (var zone in Zones.Values)
            if (!key.Equals(zone.Key, StringComparison.OrdinalIgnoreCase) && zone.Status != ZoneStatus.Missing &&
                zone.Bounds.Intersects(r)) return false;
        return true;
    }

    internal Zone Reserve(Zone planned, int top, int bottom, Func<Rectangle, bool>? terrain = null)
    {
        var slot = StructureShiftPlacer.Find(this, planned.Key, planned.Bounds, top, bottom, terrain);
        return Zones[planned.Key] = planned with {
            Bounds = slot ?? planned.Bounds,
            Status = slot == null ? ZoneStatus.Missing : slot == planned.Bounds ? ZoneStatus.OK : ZoneStatus.Shifted
        };
    }
}
