using System;
using Microsoft.Xna.Framework;

namespace IEoOC.Compatibility.WorldGen;

internal static class StructureShiftPlacer
{
    // Expand square rings. Stop only when the closest possible unvisited point is farther.
    internal static Rectangle? Find(ReservationMap map, string key, Rectangle origin, int top, int bottom,
        Func<Rectangle, bool>? terrain = null)
    {
        int mid = map.Width / 2;
        bool west = origin.Center.X < mid;
        int left = west ? 10 : mid;
        int right = (west ? mid : map.Width - 10) - origin.Width;
        top = Math.Max(10, top);
        bottom = Math.Min(map.Height - 10, bottom) - origin.Height;
        if (right < left || bottom < top || !map.Inside(origin)) return null;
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
        for (int d = 0; d <= Math.Max(map.Width, map.Height) && (long)d * d < cost; d++) {
            for (int i = -d; i <= d; i++) {
                Consider(i, -d);
                if (d == 0) break;
                Consider(i, d);
                if (Math.Abs(i) != d) { Consider(-d, i); Consider(d, i); }
            }
        }
        return best;
    }
}
