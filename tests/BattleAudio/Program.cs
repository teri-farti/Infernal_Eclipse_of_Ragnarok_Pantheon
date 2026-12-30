using IEoRP.Content.NPCs;
using IEoRP.Common.Systems;

// Render the exact in-game mixer without Terraria, the sound device or a GPU.
var buffer = new short[BattleSynth.Frames * 2];
var synth = new BattleSynth();
for (int phase = 1; phase <= 5; ++phase) {
    int warning = Concert.Warning(phase, false);
    int length = phase == 5 ? Concert.Survival + 240 : Concert.Interval(phase) * 10;
    int impacts = 0, locks = 0;
    for (int tick = -Concert.Prelude(phase, false); tick < length; ++tick) {
        var m = new Movement(phase, tick, warning);
        synth.Render(phase, tick, warning, 1, 1, buffer, gravity: .84f, pan: .7f);
        if (m.State == Act.Telegraph && m.Delta >= -Concert.Gap + 1 && buffer.Any(v => Math.Abs((int)v) > 48))
            throw new Exception($"Missing pre-impact gap in phase {phase}, tick {tick}");
        if (m.Lock) locks++;
        if (m.Impact) {
            if (!buffer.Any(v => Math.Abs((int)v) > 9200) || ++impacts != locks)
                throw new Exception($"Weak or unannounced hit at {phase}/{tick}");
        }
    }
    if (impacts < 10 || synth.Peak > .94f) throw new Exception("Coverage or clipping");
    Console.WriteLine($"Phase {phase}: {impacts} hits, peak {synth.Peak:F3}");
    foreach (bool gentle in new[] { false, true }) {
        int notice = Concert.Warning(phase, gentle);
        for (uint seed = 0; seed < 48; ++seed) {
            var history = new Queue<Strike>();
            var attacks = new HashSet<Strike>();
            int locked = -1, index = 0;
            for (int tick = 0; tick < Concert.Interval(phase) * 32; ++tick) {
                var m = new Movement(phase, tick, notice, seed);
                if (m.Lock) locked = tick;
                if (!m.Impact) continue;
                if (m.Index != index++ || tick - locked != notice || history.Contains(m.Attack))
                    throw new Exception($"Timing or repeat at {phase}/{seed}/{tick}");
                if (history.Count == 3) history.Dequeue();
                history.Enqueue(m.Attack);
                attacks.Add(m.Attack);
            }
            if (index != 32 || attacks.Count != Enum.GetValues<Strike>().Length) throw new Exception("Missing strike");
        }
    }
}
var dry = new BattleSynth();
var bent = new BattleSynth();
var reference = new short[buffer.Length];
for (int tick = 0; tick < 70; ++tick) {
    dry.Render(4, tick, 38, 1, 1, reference);
    bent.Render(4, tick, 38, 1, 1, buffer, gravity: 1, pan: -.85f);
}
if (buffer.SequenceEqual(reference)) throw new Exception("Gravity did not affect the mix");
if (args.Length == 0) return;
Directory.CreateDirectory(args[0]);

void Write(string name, int phase, int start, int count, float music, float effects) {
    var voice = new BattleSynth();
    bool preview = name.StartsWith("Mix", StringComparison.Ordinal);
    using var file = new BinaryWriter(File.Create(Path.Combine(args[0], name + (preview ? ".wav" : ".pcm"))));
    if (preview) {
        int bytes = count * BattleSynth.Frames * 4;
        file.Write("RIFF"u8);
        file.Write(36 + bytes);
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)2);
        file.Write(BattleSynth.Rate);
        file.Write(BattleSynth.Rate * 4);
        file.Write((short)4);
        file.Write((short)16);
        file.Write("data"u8);
        file.Write(bytes);
    }
    for (int i = 0; i < count; ++i) {
        voice.Render(phase, start + i, Concert.Warning(phase, false), music, effects, buffer,
            gravity: phase == 4 ? .72f : 0, isolatedTail: effects == 0 || name == "PantheonCollapse");
        file.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(buffer.AsSpan()));
    }
}
for (int p = 1; p <= 5; ++p) {
    // Include a full pickup measure for the circular crossfade.
    Write("PantheonBossPhase" + p, p, 0, Concert.Beat(4 + (p == 5 ? 60 : 64)), 1, 0);
    Write("Mix" + p, p, -Concert.Prelude(p, false), 480, 1, 1);
}
Write("PantheonAwaken", 1, -Concert.Intro, Concert.Intro, 1, 1);
Write("PantheonBossRoar", 1, 0, 32, 0, 1);
void Cue(string name, int phase, Strike kind, bool charge = false)
{
    int warning = Concert.Warning(phase, false);
    for (int t = 0; t < 8 * Concert.Interval(phase); ++t) {
        var m = new Movement(phase, t, warning);
        if (!m.Impact || m.Attack != kind) continue;
        Write(name, phase, charge ? t - warning : t, charge ? warning : 61, 0, 1);
        return;
    }
    throw new Exception("Missing " + name);
}
Cue("EclipseTelegraph", 1, Strike.Corona, true);
Cue("LaserCharge", 3, Strike.Lance, true);
Cue("DimensionSlash", 2, Strike.Ram, true);
Cue("SolarBurst", 2, Strike.Detonate);
Cue("RiftCut", 2, Strike.Shears);
Cue("PortalSnap", 1, Strike.Ram);
Cue("PhotonLance", 1, Strike.Lance);
Cue("GravityWell", 4, Strike.Cage);
Write("PhaseFracture", 4, -Concert.Change, Concert.Change, 1, 1);
Cue("Supernova", 3, Strike.Zenith);
Write("PantheonCollapse", 5, Concert.Survival, 200, 0, 1);
