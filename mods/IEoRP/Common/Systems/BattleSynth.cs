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
    // D minor, open fifths in the low register. One harmonic change per
    // eight beats, with a different upper part and pedal in each act.
    private static readonly int[][] Roots = [
        [0, -2, -4, -4, 0, 3, -2, -5],
        [-4, -2, 0, 3, -4, 5, -2, -5],
        [0, 0, -5, -2, 0, -4, 1, -5],
        [-5, -4, -5, 1, 0, -4, -2, -5],
        [0, 3, 5, -4, 0, -2, -4, -5]
    ];
    private static readonly int[][] Upper = [
        [7, 5, 3, 2, 3, 7, 5, 2],
        [3, 5, 7, 10, 8, 7, 5, 4],
        [12, 10, 7, 5, 7, 8, 7, 4],
        [0, 3, 2, 1, 7, 3, 2, -1],
        [7, 10, 12, 15, 14, 10, 8, 4]
    ];
    private static readonly float[] Tables = BuildTable();
    private static float[] BuildTable()
    {
        var data = new float[8192];
        for (int i = 0; i < data.Length; ++i) data[i] = Sin(Tau * i / data.Length);
        return data;
    }
    private static float Wave(float cycles) => Tables[(int)(8192 * cycles) & 8191];
    private static float Clip(float v) => v / (1 + Abs(v));
    private static float Step(ref float p, float hz) { p += hz * Dt; p -= Floor(p); return p; }
    private static float Hz(int n) => 36.7081f * Pow(2, n / 12f);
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
    private float pedal, brass, fifth, bow, high, alto, choir, drone, rumble, breath, dust;
    private float drum, skin, mallet, drumEnv, scrape, burst, crack, pressure, sub, cone, metal, scatter;
    private float snare, wire, stick, rattles, plate, bowL, bowR, stroke, rasp, horns, kick, foot, snap, recoil;
    private float rotor, throat, wind, air, gravel, growl, masterMusic, masterEffects, choke;
    private float depth, orbit, leftLow, rightLow, detector, level, gain = 1;
    private int previousStep = -1, previousPhase, lastStrike = -1000;
    private Strike timbre;
    internal float Peak { get; private set; }

    private sealed class Echo
    {
        private readonly float[] tape = new float[8192];
        private int head;

        // A moving fractional read head bends pitch on the return, leaving
        // the transient on the dry path exactly at the hitbox tick.
        internal float Push(float sample, float delay)
        {
            float at = head + tape.Length - delay;
            int k = (int)at;
            float a = tape[k & 8191], b = tape[(k + 1) & 8191];
            float delayed = a + (b - a) * (at - k);
            tape[head] = sample + delayed * .38f;
            head = (head + 1) & 8191;
            return delayed;
        }
    }

    private readonly Echo left = new(), right = new();

    private void Hit(Strike kind, float force)
    {
        timbre = kind;
        burst = crack = force;
        snap = force;
        recoil = 0;
        pressure = 1;
        sub = cone = 0;
    }

    internal void Render(int phase, int time, int warning, float music, float effects, short[] buffer,
        uint seed = 0, float gravity = 0, float pan = 0, bool encore = false, bool isolatedTail = false)
    {
        Movement m = new(phase, time, warning, seed);
        bool changing = time < 0, intro = changing && phase == 1;
        int step = Math.Max(0, time) * Concert.Bpm * 2 / 3600;
        int bar = (step / 16) & 7;
        int root = Roots[phase - 1][bar];
        float f = Hz(root);
        float descant = Hz(Upper[phase - 1][bar]) * 4;
        float third = Hz(root + (root is 0 or 5 ? 3 : 4)) * 4;
        int slot = step & 15;
        bool crash = isolatedTail && phase == 5 && effects > 0;
        // Answer the low strings in fifths and octaves. Let the bow lift
        // between strokes, with shorter upbeats as the battle gathers speed.
        float cello = f * (slot switch {
            3 or 11 => 3, 6 or 14 => 4, 9 when phase > 1 => 3, 15 when phase > 2 => 6, _ => 2
        });
        int introLength = Concert.Prelude(1, encore);
        if (phase != previousPhase) {
            previousPhase = phase;
            previousStep = -1;
            lastStrike = -1000;
            if (changing || phase == 5 && time <= 4) Hit(Strike.Zenith, intro ? .54f : .89f);
        }
        if (!changing && step != previousStep) {
            previousStep = step;
            int mask = phase switch { 1 => 0x4549, 2 => 0x954d, 3 => 0xad65, 4 => 0x8925, _ => 0xb5ed };
            bool accent = ((mask >> slot) & 1) != 0;
            if (accent) {
                drumEnv = step % 8 == 0 ? 1 : .75f;
                mallet = 1;
                drum = skin = 0;
                kick = slot % 4 == 0 ? 1 : .74f;
                foot = 0;
                horns = 1;
            }
            if (slot is 4 or 12 || phase >= 3 && slot is 7 or 15 || phase == 5 && slot is 3 or 10 or 14) {
                snare = slot % 4 == 0 ? 1 : .54f;
                stick = 1;
                wire = 0;
            }
            if (slot == 0 || slot == 8 && phase >= 3) plate = 1;
            stroke = accent ? 1 : (slot % 2 == 0 ? .79f : .52f);
            rasp = 1;
        }
        if (intro && time == introLength * 2 / 5 - introLength) Hit(Strike.Zenith, 1.24f);
        if (time == 0 && phase != 5) Hit(Strike.Lance, .92f);
        if (phase == 5 && time == Concert.Survival) Hit(Strike.Zenith, 1.28f);
        if (crash && time == Concert.Survival + Concert.BreakCore) Hit(Strike.Zenith, 1.68f);
        if (!isolatedTail && phase == 5 && Concert.Volley(time - (warning == Concert.Warning(5, true) ? 26 : 18)))
            scatter = 1;
        if (!isolatedTail && m.Impact) {
            Hit(m.Attack, (m.Heavy ? 1.24f : .97f) * m.Force);
            lastStrike = time;
        }
        if (!isolatedTail && m.Lock) scrape = 1;
        float tempo = Concert.Bpm / 3600f;
        float color = timbre switch {
            Strike.Ram => 66, Strike.Zenith => 92, Strike.Cage => 146,
            Strike.Shears => 208, Strike.Lance => 113, Strike.Siege => 77, _ => 56
        };
        bool beam = timbre is Strike.Zenith or Strike.Lance;
        for (int i = 0; i < Frames; ++i) {
            float slice = i / (float)Frames;
            float beat = (time + slice) * tempo;
            float t = (time + slice) / 60;
            float noise = Noise();
            wind += .18f * (noise - wind);
            air += .042f * (wind - air);
            gravel += .009f * (air - gravel);
            dust += .36f * (noise - dust);

            // Large hide drum. The two membrane modes fall at different
            // rates, with a brief felt impact and a much longer shell tone.
            float hit = Wave(Step(ref drum, 45 + 42 * mallet + 10 * drumEnv));
            float shell = Wave(Step(ref skin, 79 + 84 * mallet + 14 * drumEnv));
            float drums = (.46f * hit + .26f * shell + .54f * air) * drumEnv
                + mallet * (.25f * dust + .48f * wind);
            mallet *= .9978f;
            drumEnv *= .99984f;
            float bassDrum = Wave(Step(ref foot, 47 + 55 * kick + 118 * mallet));
            float head = Wave(Step(ref wire, 163 + 71 * stick + 32 * snare));
            rattles += .63f * (noise - rattles);
            float fizz = rattles - wind;
            drums += .62f * kick * Clip(2.8f * bassDrum)
                + snare * (.33f * head + .68f * fizz + .53f * wind + .24f * stick * noise)
                + plate * (.105f * (noise - rattles) + .065f * fizz);
            kick *= .99963f;
            snare *= .99964f;
            stick *= .997f;
            plate *= .99994f;

            float swell = .5f - .5f * Wave(beat / 8 + .25f);
            float tremolo = .5f + .5f * Wave(beat * (phase >= 3 ? 1 : .5f));
            float vibrato = 1 + .0021f * Wave(t * 4.12f) + .0013f * Wave(t * .81f);
            float baseTone = Step(ref pedal, f);
            float horn = Step(ref brass, f * 2.003f * vibrato);
            float response = Step(ref fifth, f * 2.996f);
            float body = .23f * Wave(baseTone) + .16f * Wave(baseTone * 2)
                + (.12f + .08f * tremolo + .36f * horns) * Clip(2.6f * (Wave(horn) + .48f * Wave(response)
                    + .37f * Wave(horn * 3) + .26f * Wave(response * 3) + .18f * horns * Wave(horn * 7)));
            horns *= .99981f;
            float down = Step(ref bowL, cello * vibrato);
            float up = Step(ref bowR, cello * (2.006f - vibrato));
            float bowPressure = stroke * (1 - rasp) * .38f;
            float sectionL = bowPressure * Bow(down, wind);
            float sectionR = bowPressure * Bow(up, air);
            stroke *= phase >= 3 ? .99972f : .99979f;
            rasp *= .994f;
            float violin = Step(ref bow, descant * vibrato);
            float viola = Step(ref high, descant * (2.003f - vibrato));
            float lowChoir = Step(ref alto, third * .998f);
            float highChoir = Step(ref choir, f * 6.011f);
            float arc = .085f + .1f * swell;
            float padL = arc * (Wave(violin) + .45f * Wave(violin * 2) + .34f * Wave(violin * 4))
                + .12f * Wave(lowChoir + .08f * Wave(highChoir)) + .07f * Wave(response);
            float padR = arc * (Wave(viola) + .41f * Wave(viola * 2) + .29f * Wave(viola * 4))
                + .115f * Wave(highChoir + .11f * Wave(lowChoir)) + .09f * Wave(horn);
            float floor = Wave(Step(ref drone, 36.71f + .31f * Wave(t * .39f)));
            float bed = changing ? .29f * floor + .29f * gravel : body + 1.13f * drums + .06f * floor;
            float strings = intro ? Math.Clamp(1 + time / (float)introLength, 0, 1) : 1;

            // Noise-driven steel resonance before release. At impact a short
            // broadband snap precedes the falling sub and the expanding roar.
            float rise = !isolatedTail && m.State == Act.Telegraph ? Math.Clamp(1 + (m.Delta + slice) / warning, 0, 1) : 0;
            float drive = crash ? Math.Clamp((time - Concert.Survival + slice - 31) / 58f, 0, 1)
                * (time < Concert.Survival + Concert.BreakCore ? 1 : 0) : rise * rise;
            float whine = Step(ref rotor, 69 + 92 * drive + 35 * scrape);
            float resonance = Wave(whine + .16f * Wave(whine * 1.417f));
            throat += (.018f + .14f * drive) * (wind - throat);
            float intake = (throat * 2.45f + .13f * resonance + .16f * floor + .6f * gravel) * drive
                + scrape * (.28f * air + .12f * Wave(whine * 2.91f));
            float boom = Wave(Step(ref sub, 31 + 17 * burst + 102 * pressure));
            float shellHit = Wave(Step(ref cone, 58 + 28 * burst + 115 * pressure));
            float steel = Wave(Step(ref metal, color * (1 + .42f * pressure + .035f * burst)));
            growl += (.012f + .21f * crack) * (noise - growl);
            float breech = Wave(Step(ref recoil, 82 + 250 * pressure + 37 * burst));
            float shock = burst * (.94f * boom + .54f * shellHit + .14f * steel + 1.35f * growl)
                + crack * (.68f * dust + .65f * wind + .2f * Wave(metal * 3.735f))
                + snap * (.67f * fizz + .42f * breech);
            snap *= .9985f;
            float lifetime = (time - lastStrike + slice) / 60;
            float plume = lifetime < 0 ? 0 : Math.Clamp(1 - lifetime * (beam ? 1.35f : 2.4f), 0, 1);
            float exhaust = Clip((gravel * 6 + air * 1.65f + .26f * steel) * (1 + .33f * floor))
                * plume * (beam ? 1.27f : .42f);
            pressure *= .9988f; burst *= .99991f; crack *= .99938f; scrape *= .99969f;
            float fx = shock + exhaust + intake + scatter * (.63f * wind + .17f * shellHit);
            scatter *= .99924f;
            masterMusic += .003f * (music * Concert.Music - masterMusic);
            masterEffects += .003f * (effects * Concert.Effects - masterEffects);
            float l = (bed + strings * padL + sectionL + .25f * sectionR) * masterMusic + fx * masterEffects;
            float r = (bed + strings * padR + sectionR + .25f * sectionL) * masterMusic + fx * masterEffects;
            float send = .16f * (l + r);
            l += .43f * (a.Push(send) + c.Push(send * .72f));
            r += .43f * (b.Push(send) + d.Push(send * .72f));

            depth += .00067f * ((phase == 4 ? gravity : 0) - depth);
            if (depth > .0001f || phase == 4) {
                float sweep = Wave(Step(ref orbit, .28f + .61f * depth));
                float echoL = left.Push(l, 2600 + 1310 * sweep + 1580 * depth);
                float echoR = right.Push(r, 2850 - 1290 * sweep + 1700 * depth);
                float cutoff = .42f * (1 - depth) * (1 - depth) + .032f;
                leftLow += cutoff * (l - leftLow);
                rightLow += cutoff * (r - rightLow);
                breath += .006f * (wind - breath);
                float well = (.23f * Wave(Step(ref rumble, 29 + 12 * depth + 2.4f * sweep))
                    + 1.6f * breath) * masterEffects;
                l += depth * (leftLow - l + .61f * echoL + well * (1 - .52f * pan));
                r += depth * (rightLow - r + .61f * echoR + well * (1 + .52f * pan));
            }
            float gap = m.State == Act.Telegraph ? -m.Delta - slice : changing ? -time - slice : 100;
            float mute = isolatedTail ? 1 : Math.Clamp(gap - Concert.Gap, 0, 1);
            choke += (mute < choke ? .06f : .14f) * (mute - choke);
            l *= choke;
            r *= choke;
            float peak = Max(Abs(l), Abs(r));
            detector += (peak > detector ? .084f : .00042f) * (peak - detector);
            float target = detector <= .43f ? 1 : (.43f + (detector - .43f) * .18f) / detector;
            gain += (target < gain ? .048f : .0006f) * (target - gain);
            level = gain * Concert.Master;
            buffer[2*i] = Limit(l);
            buffer[2*i+1] = Limit(r);
        }
    }

    private static float Bow(float p, float grain) => Clip(2.4f * (Wave(p) + .55f * Wave(p * 2)
        + .42f * Wave(p * 3) + .27f * Wave(p * 5) + .16f * Wave(p * 8) + .13f * Wave(p * 11) + grain * .23f));

    private short Limit(float x)
    {
        float v = .93f * Clip(x * level * 2.3f);
        Peak = Max(Peak, Abs(v));
        return (short)(v * 32767);
    }
}
