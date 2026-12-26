using System;
using System.Collections.Generic;

namespace IEoOC.Multiplayer;

internal sealed class QuarantineWindow
{
    private sealed class State
    {
        internal readonly Queue<long> Times = new();
        internal long Until;
        internal int Level;
    }

    private readonly Dictionary<(string Mod, int Id, int Peer), State> states = new();

    internal bool Blocked((string, int, int) key, long now)
    {
        lock (states) return states.TryGetValue(key, out var s) && now < s.Until;
    }

    // All times are monotonic milliseconds. An idle sender loses its backoff penalty.
    internal long Fail((string, int, int) key, long now, int threshold, long window, long timeout)
    {
        lock (states) {
            if (!states.TryGetValue(key, out var s)) states[key] = s = new();
            if (now < s.Until) return s.Until;
            if (now - s.Until > 600_000) s.Level = 0;
            while (s.Times.TryPeek(out long tick) && now - tick >= window) s.Times.Dequeue();
            s.Times.Enqueue(now);
            if (s.Times.Count < threshold) return 0;
            s.Times.Clear();
            s.Until = now + Math.Min(timeout << s.Level, 3_600_000L);
            s.Level = Math.Min(8, s.Level + 1);
            return s.Until;
        }
    }

    internal void Reset(int? peer = null)
    {
        lock (states) {
            if (peer == null) states.Clear();
            else foreach (var k in new List<(string, int, int)>(states.Keys))
                if (k.Item3 == peer) states.Remove(k);
        }
    }
}
