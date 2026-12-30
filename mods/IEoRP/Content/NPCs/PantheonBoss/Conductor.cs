using System;

namespace IEoRP.Content.NPCs;

// All attack, animation and PCM cues use this clock. No wall time or audio
// callback can advance a hitbox. Beat positions round once, not once per beat.
internal static class Concert
{
    internal const int Bpm = 180, Intro = 228, Change = 60, Survival = 1200;
    internal const int BreakCore = 90, Collapse = 144;
    internal const int Notice = 50, RelaxedNotice = 60, Stop = 3, Gap = 3;
    internal const float Master = .84f, Music = .72f, Effects = .95f;
    internal const float ZoomOut = .14f, Shake = 13f, Flash = .34f;
    internal static int Beat(int n) => (n * 3600 + Bpm / 2) / Bpm;
    internal static int Prelude(int phase, bool encore) => phase == 1 && !encore ? Intro : phase == 5 ? 0 : Change;
    internal static int Warning(int phase, bool gentle) =>
        (gentle ? RelaxedNotice : Notice) - 4 * (Math.Max(1, phase) - 1);

    // Independent streams for timing, placement and motion. No global RNG calls on peers.
    internal static uint Roll(uint seed, int index, int stream)
    {
        unchecked {
            uint x = seed + (uint)index * 0x9E3779B9u + (uint)stream * 0x85EBCA6Bu;
            x = (x ^ (x >> 16)) * 0x7FEB352Du;
            x = (x ^ (x >> 15)) * 0x846CA68Bu;
            return x ^ (x >> 16);
        }
    }

    internal static int Interval(int phase) => phase switch { 1 => 114, 2 => 101, 3 => 88, 4 => 76, _ => 65 };
    internal static bool Volley(int time) => time >= 12 &&
        time % (time < 400 ? 23 : time < 800 ? 19 : time < Survival ? 16 : 13) == 0;
    internal static float Gate(int phase) => phase switch { 1 => .75f, 2 => .5f, 3 => .25f, 4 => .05f, _ => 0 };
}

internal enum Act { Intro, Reposition, Telegraph, Execute, Recovery, PhaseTransition }
internal enum Strike { Lance, Shears, Ram, Siege, Cage, Detonate, Zenith, Corona }

internal readonly struct Movement
{
    internal readonly int Phase, Time, Index, Delta, Warning;
    private readonly uint variation;
    internal readonly Act State;
    internal readonly Strike Attack;
    internal float Sample(int lane) => (Concert.Roll(variation, lane, 7) >> 8) / 16777216f;
    internal int Side => (variation & 1) == 0 ? 1 : -1;
    internal float Force => .86f + .34f * Sample(1);
    internal float Speed => .84f + .105f * (Phase - 1) + .25f * Sample(2);
    internal bool Heavy => Attack is Strike.Zenith or Strike.Lance or Strike.Ram;
    internal bool Lock => State == Act.Telegraph && Delta == -Warning;
    internal bool Impact => State == Act.Execute && Delta == 0;
    internal float Charge => State == Act.Telegraph ? 1 + Delta / (float)Warning : 0;
    internal float Recoil => State == Act.Execute ? Math.Clamp(1 - Math.Max(0, Delta - Concert.Stop) / 13f, 0, 1) : 0;
    internal float BeatPulse {
        get {
            float t = Math.Max(0, Time) * (Concert.Bpm / 3600f);
            return MathF.Pow(1 - (t - MathF.Floor(t)), 4);
        }
    }

    // Each event slides within a small window. Indexing the clock directly keeps
    // audio lookahead, snapshots and reconnects independent of previous frames.
    internal Movement(int phase, int time, int warning, uint seed = 0)
    {
        Phase = phase;
        Time = time;
        Warning = warning;
        int spacing = Concert.Interval(phase);
        int start = Math.Max(0, time) / spacing;
        if (start > 0 && time < start * spacing + (int)(Concert.Roll(seed, start, 1) % 8)) start--;
        Index = start;
        variation = Concert.Roll(seed, start, 2);
        int offset = (int)(Concert.Roll(seed, start, 1) % 8);
        Delta = time - start * spacing - offset - Math.Max(warning + 5, spacing - 26);
        State = time < 0 ? (phase == 1 ? Act.Intro : Act.PhaseTransition)
            : Delta < -warning ? (Index > 0 && Delta < -warning - 8 ? Act.Recovery : Act.Reposition)
            : Delta < 0 ? Act.Telegraph : Act.Execute;
        Attack = Draw(seed, Index);
    }

    // Shuffle eight families, then keep the last three out of the next
    // opening. The previous tail never moves, so seeking needs only two hands.
    private static Strike Draw(uint seed, int index)
    {
        static void Deal(Span<Strike> cards, uint seed, int hand)
        {
            for (int i = 0; i < cards.Length; ++i) cards[i] = (Strike)i;
            for (int i = cards.Length - 1; i > 0; --i) {
                int j = (int)(Concert.Roll(seed, hand, 11 + i) % (i + 1));
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
        }

        Span<Strike> current = stackalloc Strike[8];
        int hand = index / 8, position = index % 8;
        Deal(current, seed, hand);
        if (hand > 0 && position < 5) {
            Span<Strike> previous = stackalloc Strike[8];
            Deal(previous, seed, hand - 1);
            for (int i = 0; i < 3; ++i) {
                int j = i;
                while (current[j] == previous[7] || i < 2 && current[j] == previous[6]
                    || i == 0 && current[j] == previous[5]) ++j;
                (current[i], current[j]) = (current[j], current[i]);
            }
        }
        return current[position];
    }
}
