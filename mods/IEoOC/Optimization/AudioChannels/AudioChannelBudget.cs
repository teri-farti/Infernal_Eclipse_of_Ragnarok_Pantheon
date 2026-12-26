using System;

namespace IEoOC.Optimization;

// Pool only the accounting records. The engine owns the voices and their lifetimes.
internal sealed class AudioChannelBudget<T> where T : struct
{
    private readonly (T Slot, string Key, float Power)[] active = new (T, string, float)[32];
    private readonly (string Key, uint Tick)[] recent = new (string, uint)[64];
    private int count, cursor;
    private float power;
    private float gain = 1;

    internal void Update(Func<T, bool> alive)
    {
        power = 0;
        for (int i = count - 1; i >= 0; i--) {
            if (alive(active[i].Slot)) power += active[i].Power;
            else {
                active[i] = active[--count];
                active[count] = default;
            }
        }
        // Slow release prevents rapid volleys from pumping the mix.
        gain += (1 - gain) * .045f;
    }

    internal float Admit(string key, uint tick, float distanceSquared, float volume, bool low, bool combat, float alliedPressure)
    {
        int limit = low ? 16 : active.Length;
        float range = low ? 1700 : 2450;
        if (count >= limit || !(distanceSquared < range * range) || !float.IsFinite(volume) || volume <= 0) return 0;
        int copies = 0;
        for (int i = 0; i < count; i++)
            if (active[i].Key == key && ++copies >= (low ? 2 : 4)) return 0;
        bool repeat = copies > 0;
        foreach (var last in recent) {
            if (last.Key != key) continue;
            uint age = unchecked(tick - last.Tick);
            if (age < (low ? 5 : 2)) return 0;
            if (age < 18) repeat = true;
        }

        // Soft knee in estimated signal power; leave extra headroom for boss cues.
        float load = (power + volume * volume) / (combat ? 2f : 4f);
        gain = Math.Min(gain, 1 / MathF.Sqrt(1 + Math.Max(0, load - .5f) * 1.6f));
        return gain * (combat && repeat ? 1 - .67f * Math.Clamp(alliedPressure, 0, 1) : 1);
    }

    internal void Track(T slot, string key, uint tick, float volume)
    {
        if (count >= active.Length) return;
        float weight = volume * volume;
        active[count++] = (slot, key, weight);
        power += weight;
        recent[cursor++ & (recent.Length - 1)] = (key, tick);
    }

    internal void Clear()
    {
        Array.Clear(active);
        Array.Clear(recent);
        count = cursor = 0;
        power = 0;
        gain = 1;
    }
}
