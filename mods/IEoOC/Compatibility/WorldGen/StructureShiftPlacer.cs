using System;
using Microsoft.Xna.Framework;

namespace IEoOC.Compatibility.WorldGen;

internal static class StructureShiftPlacer
{
    // Expand square rings. Stop only when the closest possible unvisited point is farther.
    internal static Rectangle? Find(ReservationMap map, string key, Rectangle origin, int top, int bottom,
        Func<Rectangle, bool>? terrain = null)
    {
        if (!map.Inside(origin) || bottom < top || bottom < 10) return null;
        int mid = map.Width / 2;
        bool west = origin.Center.X < mid;
        int left = west ? 10 : mid;
        int right = (west ? mid : map.Width - 10) - origin.Width;
        top = Math.Max(10, top);
        bottom = Math.Min(map.Height - 10, bottom) - origin.Height;
        if (right < left || bottom < top) return null;
        // If a whole layer is blocked, do not probe every tile against expensive terrain callbacks.
        foreach (var zone in map.Zones.Values) {
            if (zone.Status == ZoneStatus.Missing || string.Equals(key, zone.Key, StringComparison.OrdinalIgnoreCase)) continue;
            var rect = zone.Bounds;
            rect.Inflate(map.Padding, map.Padding);
            if (rect.Left < left + origin.Width && rect.Right > right &&
                rect.Top < top + origin.Height && rect.Bottom > bottom) return null;
        }
        Rectangle? best = null;
        long cost = long.MaxValue;
        void Consider(int dx, int dy)
        {
            long distance = (long)dx * dx + (long)dy * dy;
            if (distance >= cost) return;
            var slot = new Rectangle(origin.X + dx, origin.Y + dy, origin.Width, origin.Height);
            if (slot.X < left || slot.X > right || slot.Y < top || slot.Y > bottom ||
                !map.Free(slot, key) || terrain != null && !terrain(slot)) return;
            best = slot;
            cost = distance;
        }
        // Clip each ring to the feasible region. A one-row layer now costs O(width).
        int x0 = left - origin.X, x1 = right - origin.X;
        int y0 = top - origin.Y, y1 = bottom - origin.Y;
        int limit = Math.Max(Math.Max(-x0, x1), Math.Max(-y0, y1));
        for (int d = 0; d <= limit && (long)d * d < cost; d++) {
            if (-d >= y0 && -d <= y1 || d >= y0 && d <= y1)
                for (int x = Math.Max(-d, x0); x <= Math.Min(d, x1); x++) {
                    if (-d >= y0 && -d <= y1) Consider(x, -d);
                    if (d != 0 && d >= y0 && d <= y1) Consider(x, d);
                }
            if (-d >= x0 && -d <= x1 || d >= x0 && d <= x1)
                for (int y = Math.Max(1 - d, y0); y <= Math.Min(d - 1, y1); y++) {
                    if (-d >= x0 && -d <= x1) Consider(-d, y);
                    if (d >= x0 && d <= x1) Consider(d, y);
                }
        }
        return best;
    }
}
