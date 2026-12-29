using IEoRP.Content.NPCs;
using IEoRP.Common.Systems;

// Render the exact in-game mixer without Terraria, the sound device or a GPU.
var buffer = new short[BattleSynth.Frames * 2];
var synth = new BattleSynth();
var attacks = new HashSet<Strike>();
for (int phase = 1; phase <= 5; ++phase) {
    int length = phase == 5 ? Concert.Survival : Concert.Beat(32);
    int impacts = 0, rest = 0;
    for (int tick = -Concert.Prelude(phase, false); tick < length; ++tick) {
        var m = new Movement(phase, tick, Concert.Notice);
        synth.Render(phase, tick, m.Warning, 1, 1, buffer);
        if (m.State == Act.Telegraph && m.Delta is >= -4 and < 0 && buffer.Any(v => Math.Abs((int)v) > 48))
            throw new Exception($"Missing pre-impact gap in phase {phase}, tick {tick}");
        if (m.Impact) {
            if (tick * Concert.Bpm % 3600 != 0 || !buffer.Any(v => Math.Abs((int)v) > 9200))
                throw new Exception($"Weak or off-grid hit at {phase}/{tick}");
            impacts++;
            attacks.Add(m.Attack);
        }
        if (m.State == Act.Recovery) rest++;
    }
    int sets = phase == 5 ? 4 : 2;
    if (impacts != 3 * sets || rest != Concert.Recovery * sets) throw new Exception("Incomplete phrase");
    Console.WriteLine($"Phase {phase}: {impacts} hits, {rest} recovery ticks, peak {synth.Peak:F3}");
}
if (attacks.Count != Enum.GetValues<Strike>().Length || synth.Peak > .94f) throw new Exception("Coverage or clipping");
if (args.Length == 0) return;

void Write(string name, int phase, int start, int count, float music, float effects) {
    var voice = new BattleSynth();
    using var file = new BinaryWriter(File.Create(Path.Combine(args[0], name + ".pcm")));
    for (int i = 0; i < count; ++i) {
        voice.Render(phase, start + i, Concert.Notice, music, effects, buffer);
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
Write("EclipseTelegraph", 1, 32, 44, 0, 1);
Write("LaserCharge", 3, 192, 44, 0, 1);
Write("DimensionSlash", 2, 32, 44, 0, 1);
Write("SolarBurst", 2, 160, 48, 0, 1);
Write("RiftCut", 2, 80, 48, 0, 1);
Write("PortalSnap", 1, 160, 46, 0, 1);
Write("PhotonLance", 1, 80, 48, 0, 1);
Write("GravityWell", 4, 80, 54, 0, 1);
Write("PhaseFracture", 4, -Concert.Change, Concert.Change, 1, 1);
Write("Supernova", 3, 240, 98, 0, 1);
Write("PantheonCollapse", 5, Concert.Survival, 200, 0, 1);
