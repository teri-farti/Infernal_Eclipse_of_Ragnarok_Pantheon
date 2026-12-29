using System;

namespace IEoRP.Content.NPCs;

// All attack, animation and PCM cues use this clock. No wall time or audio
// callback can advance a hitbox. Beat positions round once, not once per beat.
internal static class Concert
{
    internal const int Bpm = 180, Intro = 144, Change = 60, Survival = 1200;
    internal const int Notice = 48, RelaxedNotice = 58, Stop = 3, Gap = 5, Recovery = 60;
    internal const float Master = .84f, Music = .72f, Effects = .95f;
    internal const float ZoomOut = .14f, Shake = 13f, Flash = .34f;
    internal static int Beat(int n) => (n * 3600 + Bpm / 2) / Bpm;
    internal static int Prelude(int phase, bool encore) => phase == 1 && !encore ? Intro : phase == 5 ? 0 : Change;
    internal static float Gate(int phase) => phase switch { 1 => .75f, 2 => .5f, 3 => .25f, 4 => .05f, _ => 0 };
}

internal enum Act { Intro, Reposition, Telegraph, Execute, Recovery, PhaseTransition, Exposed }
internal enum Strike { Lance, Shears, Ram, Siege, Cage, Detonate, Zenith, Corona }

internal readonly struct Movement
{
    internal readonly int Phase, Time, Set, Tick, Index, Delta, Warning, Length;
    internal readonly Act State;
    internal readonly Strike Attack;
    internal int Side => ((Set + Index + Phase) & 1) == 0 ? 1 : -1;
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

    internal Movement(int phase, int time, int warning)
    {
        Phase = phase;
        Time = time;
        Warning = warning;
        bool last = phase == 5;
        Length = Concert.Beat(last ? 15 : 16);
        Set = Math.Max(0, time) / Length;
        Tick = Math.Max(0, time) % Length;
        int second = Concert.Beat(last ? 7 : 8), third = Concert.Beat(last ? 11 : 12);
        Index = Tick >= third - warning ? 2 : Tick >= second - warning ? 1 : 0;
        Delta = Tick - (Index == 2 ? third : Index == 1 ? second : Concert.Beat(last ? 3 : 4));
        State = time < 0 ? (phase == 1 ? Act.Intro : Act.PhaseTransition)
            : last && time >= Concert.Survival ? Act.Exposed
            : Tick >= Length - Concert.Recovery ? Act.Recovery
            : Delta < -warning ? Act.Reposition : Delta < 0 ? Act.Telegraph : Act.Execute;
        // A three-hit phrase. Alternate the answer on the next pass and
        // change staging completely at the next health gate.
        bool odd = (Set & 1) != 0;
        Attack = (phase, Index) switch {
            (1, 0) => odd ? Strike.Corona : Strike.Lance,
            (1, 1) => Strike.Ram,
            (1, _) => odd ? Strike.Siege : Strike.Shears,
            (2, 0) => odd ? Strike.Shears : Strike.Corona,
            (2, 1) => odd ? Strike.Siege : Strike.Detonate,
            (2, _) => odd ? Strike.Ram : Strike.Cage,
            (3, 0) => odd ? Strike.Cage : Strike.Siege,
            (3, 1) => Strike.Ram,
            (3, _) => odd ? Strike.Detonate : Strike.Zenith,
            (4, 0) => Strike.Cage,
            (4, 1) => odd ? Strike.Corona : Strike.Shears,
            (4, _) => odd ? Strike.Zenith : Strike.Detonate,
            (5, 0) => odd ? Strike.Corona : Strike.Detonate,
            (5, 1) => odd ? Strike.Cage : Strike.Ram,
            _ => Strike.Zenith
        };
    }
}
