using System;
using IEoRP.Content.NPCs;
using static System.MathF;

namespace IEoRP.Common.Systems;

// Pure PCM renderer. One block is one simulation tick, including for offline tests.
// The note clock is derived from the arena clock; oscillators, filters and room
// tails keep their own history. No note or percussion event allocates a voice.
internal sealed class BattleSynth
{
    internal const int Rate = 48000, Frames = Rate / 60;
    private const float Tau = PI * 2, Dt = 1f / Rate;
    private static readonly int[] Scale = [0, 1, 4, 5, 7, 8, 10]; // D Phrygian dominant
    private static readonly int[] Roots = [0, 0, 1, 0, 5, 3, 1, 4, 0, 1, 0, 3, 5, 4, 1, 0];
    private static readonly int[][] Lines = [
        [0, 4, 5, 2, 1, 0, -1, 0, 3, 5, 4, 2, 1, -1, 0, 0],
        [7, 6, 5, 4, 2, 3, 4, 1, 5, 4, 3, 2, 1, -1, 0, 4],
        [2, 0, 4, 2, 5, 4, 7, 6, 5, 3, 4, 1, 2, 1, -1, 0],
        [0, 1, 2, 5, 4, 3, 1, -1, 0, 4, 7, 8, 7, 5, 4, 2],
        [7, 4, 5, 7, 8, 9, 8, 7, 6, 5, 4, 2, 3, 1, -1, 0]
    ];
    private static readonly int[] Steps = [0, 2, 4, 7, 5, 4, 2, 1, 0, 4, 7, 9, 8, 7, 4, 2];
    private static readonly int[] Chug = [0, 0, 0, 4, 0, 1, 0, 0, 0, 0, 0, 4, 1, 0, -1, 0];
    private static readonly float[] Tables = BuildTable();
    private static float[] BuildTable()
    {
        var data = new float[8192];
        for (int i = 0; i < data.Length; ++i) data[i] = Sin(Tau * i / data.Length);
        return data;
    }
    private static float Wave(float cycles) => Tables[(int)(8192 * cycles) & 8191];
    private static float Saw(float x) => 2 * (x - Floor(x)) - 1;
    private static float Clip(float v) => v / (1 + Abs(v));
    private static float Step(ref float p, float hz) { p += hz * Dt; p -= Floor(p); return p; }
    private static float Hz(int n) {
        int octave = (int)Floor(n / 7f);
        return 36.7081f * Pow(2, octave + Scale[n - 7 * octave] / 12f);
    }
    private uint random = 0x7d3b541f;
    private float Noise() {
        random ^= random << 13;
        random ^= random >> 17;
        random ^= random << 5;
        return (int)random / 2147483648f;
    }

    private sealed class Comb(int length)
    {
        private readonly float[] line = new float[length];
        private readonly float gain = Pow(.001f, length * Dt / 3.2f);
        private int head;
        private float damp;
        internal float Push(float v) {
            float y = line[head];
            damp += .38f * (y - damp);
            line[head] = v + damp * gain;
            if (++head == length) head = 0;
            return y;
        }
    }

    private readonly Comb a = new(2017), b = new(2741), c = new(3463), d = new(4091);
    private float bass, fifth, guitar, arpeggio, melody, drone, choirA, choirB, choirC, choirD;
    private float bassLp, leadLp, arpLp, kick, hat, snare, thump, kickEnv, click, prevNoise;
    private float servo, rotor, band, low, sub, punch, blast, pressure, clang, grit, metal, choke;
    private float roomL, roomR, lowL, lowR, detector, level, masterMusic, masterEffects;
    private float hiss, bark, growl, wind, lowWind, counter, gain = 1;
    private int previousStep = -1, previousPhase, lastStrike = -1000;
    private Strike timbre;
    internal float Peak { get; private set; }

    private void Hit(Strike kind, float force)
    {
        timbre = kind;
        blast = clang = grit = force;
        pressure = 1;
        sub = punch = 0;
    }

    internal void Render(int phase, int time, int warning, float music, float effects, short[] buffer)
    {
        Movement m = new(phase, time, warning);
        bool changing = time < 0, intro = changing && phase == 1;
        int step = Math.Max(0, time) * Concert.Bpm * 4 / 3600;
        int sixteenth = step % 16;
        int measure = step / 16;
        int root = Roots[(measure + (phase - 1) * 3) & 15];
        float f = Hz(root + Chug[sixteenth]);
        float high = Hz(root + Steps[(step + phase * 2) & 15]) * 8;
        int note = (step / (phase is 1 or 4 ? 4 : 2)) & 15;
        float lead = Hz(Lines[phase - 1][note]) * 8;
        float chord = Hz(root) * 4;
        if (phase != previousPhase) {
            previousPhase = phase;
            previousStep = -1;
            lastStrike = -1000;
            if (changing || phase == 5 && time <= 4) Hit(Strike.Zenith, intro ? .54f : .89f);
        }
        if (!changing && step != previousStep) {
            previousStep = step;
            int mask = phase switch { 1 => 0x4d4d, 2 => 0xdddd, 3 => 0xf7df, 4 => 0x5d75, _ => 0xffff };
            if ((measure & 3) == 3 && sixteenth >= 12 || ((mask >> sixteenth) & 1) != 0) {
                kickEnv = 1;
                click = .89f;
                kick = 0;
            }
            if (sixteenth is 4 or 12 || (measure & 3) == 3 && sixteenth is 14 or 15) snare = 1;
            hat = (step & 1) == 0 ? .9f : .45f;
        }
        if (intro && time % 40 == 0) { kickEnv = .8f; kick = 0; }
        if (time == 0 && phase != 5) Hit(Strike.Lance, .86f);
        if (phase == 5 && time == Concert.Survival) Hit(Strike.Zenith, 1.28f);
        if (m.Impact || m.Attack == Strike.Siege && m.State == Act.Execute && m.Delta is 4 or 8) {
            Hit(m.Attack, m.Index == 2 ? 1.24f : 1);
            lastStrike = time;
        }
        if (m.Lock) metal = .68f;
        if (m.Tick == m.Length - Concert.Recovery || m.Tick == m.Length - Concert.Recovery + 11)
            metal = .98f;

        float cut = intro ? .014f : changing ? .024f : .76f;
        float tempo = Concert.Bpm / 3600f;
        float color = timbre switch {
            Strike.Ram => 78, Strike.Zenith => 108, Strike.Cage => 176,
            Strike.Shears => 221, Strike.Lance => 138, Strike.Siege => 91, _ => 63
        };
        for (int i = 0; i < Frames; ++i) {
            float slice = i / (float)Frames;
            float beat = (time + slice) * tempo;
            float u = beat * 4 - step;
            float t = (time + slice) / 60;
            float noise = Noise(), bright = noise - prevNoise;
            prevNoise = noise;
            float drum = Wave(Step(ref kick, 46 + 142 * kickEnv * kickEnv * kickEnv));
            drum = Clip(drum * 2.8f) * kickEnv * 1.04f + click * bright * .28f;
            drum += snare * (.46f * noise + .29f * Wave(Step(ref thump, 164 + snare * 71)));
            drum += bright * hat * .095f;
            kickEnv *= .99953f; click *= .993f; snare *= .99955f; hat *= .9983f;

            // Palm-muted fifths, alternate pedal accents, then a short answer in the upper register.
            float envelope = changing ? 0 : Math.Clamp(u * 18, 0, 1) * Math.Clamp((.97f - u) * 5, 0, 1);
            float accent = sixteenth % 4 == 1 && phase < 4 ? .11f : sixteenth % 4 == 0 ? 1 : .79f;
            float fundamental = Step(ref bass, f);
            float strings = Saw(Step(ref guitar, f * 2.013f)) + Saw(Step(ref fifth, f * 3.001f)) * .69f;
            float crunch = Clip(3.9f * (strings + .77f * Saw(fundamental * 2)));
            bassLp += (.14f + .2f * envelope) * (crunch - bassLp);
            float rhythm = (bassLp * .47f + Wave(fundamental) * .34f) * envelope * accent;
            float arp = Saw(Step(ref arpeggio, high)) * envelope * (1 - .63f * u);
            arpLp += .29f * (arp - arpLp);
            float p = Step(ref melody, lead * (1 + .0054f * Wave(t * 5.3f)));
            float pipe = Saw(p) + .58f * Saw(2 * p) + .3f * Wave(3 * p) + .28f * Wave(p);
            leadLp += .16f * (Clip(pipe * 1.75f) - leadLp);
            float doublet = Step(ref counter, lead * .498f);
            float voice = (leadLp + .31f * Saw(doublet) + .21f * Saw(doublet * 3))
                * (phase == 1 ? .29f : .38f) * (.78f + .22f * envelope);
            float padL = Saw(Step(ref choirA, chord * .992f)) + .61f * Saw(Step(ref choirB, chord * 1.504f));
            float padR = Saw(Step(ref choirC, chord * 1.008f)) + .61f * Saw(Step(ref choirD, chord * 1.491f));
            float rumble = Wave(Step(ref drone, 36.71f)) * (.19f + .12f * Wave(t * 1.5f));
            float bed = changing ? rumble + drum * .65f + (intro ? .26f * bark : .58f * voice)
                : rhythm + drum + voice + .15f * arpLp;
            float choir = intro ? .048f : changing ? .14f : .074f;
            lowL += cut * (bed + choir * padL - lowL);
            lowR += cut * (bed + choir * padR - lowR);

            // Mechanical rise: inharmonic FM, ring modulation and a resonant
            // state-variable band-pass. A second, pitched-down latch marks recovery.
            float rise = m.State == Act.Telegraph ? Math.Clamp(1 + (m.Delta + slice) / warning, 0, 1) : 0;
            float drive = rise * rise;
            float speed = (int)m.Attack * 5 + 38 + 46 * drive;
            float motor = Step(ref servo, speed + color * metal);
            float turbine = Step(ref rotor, color * (1.42f + .64f * pressure) + 78 * drive);
            float teeth = Wave(motor + .68f * Wave(turbine)) * Saw(turbine);
            float gritIn = noise + teeth * .28f;
            float center = .036f + drive * (.081f + .006f * (int)m.Attack) + metal * .15f;
            low += center * band;
            band += center * (gritIn - low - .33f * band);
            wind += (.12f + drive * .27f) * (noise - wind);
            lowWind += .035f * (wind - lowWind);
            float rattle = .63f + .29f * Wave(beat * 4 + drive * 3);
            float machine = (Clip(teeth * 2) * rattle * .46f + band * .42f + wind - lowWind)
                * (.56f * drive + metal * .37f);
            machine += Clip(Saw(motor) * 2) * (.15f * drive);
            float boom = Wave(Step(ref sub, 38 + 19 * blast + 96 * pressure));
            float body = Wave(Step(ref punch, 111 + pressure * 39 + blast * 10));
            float clangor = Wave(turbine + Wave(motor) * (1.36f + pressure)) * Saw(motor);
            hiss += .32f * (noise - hiss);
            bark += .09f * (hiss - bark);
            float roar = Clip(3 * (clangor + hiss - bark)) * clang + grit * (hiss * .8f + bark);
            growl += (timbre is Strike.Shears or Strike.Lance ? .48f : .17f) * (roar - growl);
            float impact = blast * (.82f * boom + .48f * body) + .38f * growl
                + .19f * clang * Clip(Saw(sub * 2) * 2 + bark);
            pressure *= .9983f; blast *= .99989f; clang *= .99989f; grit *= .99978f; metal *= .99945f;
            float since = (time - lastStrike + slice) / 60;
            float exhaust = since < 0 ? 0 : Math.Clamp(1 - since * 1.7f, 0, 1);
            float wash = (hiss - bark) * exhaust * (timbre is Strike.Zenith or Strike.Lance ? .39f : .13f);
            float fx = (impact + wash + machine) * .81f;
            float swell = .094f * (drive + clang);
            masterMusic += .003f * (music * Concert.Music - masterMusic);
            masterEffects += .003f * (effects * Concert.Effects - masterEffects);
            float l = lowL * masterMusic + (fx + padL * swell) * masterEffects;
            float r = lowR * masterMusic + (fx + padR * swell) * masterEffects;

            float gap = m.State == Act.Telegraph ? -m.Delta - slice : changing ? -time - slice : 100;
            float mute = Math.Clamp(gap - Concert.Gap, 0, 1);
            // Mute the return too. Do not let the reverb bridge the five-tick vacuum.
            float send = (.14f * (l + r) + .14f * (padL + padR) * masterMusic) * mute;
            roomL = a.Push(send) + c.Push(send * .72f);
            roomR = b.Push(send) + d.Push(send * .72f);
            choke += (mute < choke ? .06f : .14f) * (mute - choke);
            l = (l + .42f * roomL) * choke;
            r = (r + .42f * roomR) * choke;
            float peak = Max(Abs(l), Abs(r));
            detector += (peak > detector ? .084f : .00042f) * (peak - detector);
            float target = detector <= .43f ? 1 : (.43f + (detector - .43f) * .18f) / detector;
            gain += (target < gain ? .048f : .0006f) * (target - gain);
            level = gain * Concert.Master;
            buffer[2*i] = Limit(l);
            buffer[2*i+1] = Limit(r);
        }
    }

    private short Limit(float x)
    {
        float v = .93f * Clip(x * level * 2.3f);
        Peak = Max(Peak, Abs(v));
        return (short)(v * 32767);
    }
}
