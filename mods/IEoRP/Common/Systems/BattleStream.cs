using Microsoft.Xna.Framework.Audio;
using Terraria.Audio;

namespace IEoRP.Common.Systems;

// Four ticks of stereo PCM. Queueing future ticks absorbs render jitter; the
// client resynchronizes after a phase change or a server correction, never by
// rewriting game volume settings or advancing the server clock.
internal static class BattleStream
{
    private static DynamicSoundEffectInstance? stream;
    private static BattleSynth? engine;
    private static readonly short[] mix = new short[BattleSynth.Frames * 2];
    private static readonly byte[] pcm = new byte[BattleSynth.Frames * 4];
    private static int phase, cursor;
    private static bool failed;
    internal static bool Playing => stream != null;
    internal static bool Fallback => failed;

    internal static void Update(Encounter fight)
    {
        if (failed || Main.dedServ || !SoundEngine.IsAudioSupported || Main.gameMenu) return;
        try {
            int time = fight.Time;
            if (stream == null || phase != fight.Phase ||
                Math.Abs(cursor - stream.PendingBufferCount - time) > 5) {
                stream?.Dispose();
                stream = new DynamicSoundEffectInstance(BattleSynth.Rate, AudioChannels.Stereo);
                engine ??= new BattleSynth();
                cursor = time;
                phase = fight.Phase;
            }
            int needed = 4 - stream.PendingBufferCount;
            for (int i = 0; i < needed; ++i) {
                engine!.Render(phase, cursor++, fight.Warning, Main.musicVolume, Main.soundVolume, mix);
                Buffer.BlockCopy(mix, 0, pcm, 0, pcm.Length);
                stream.SubmitBuffer(pcm);
            }
            if (stream.State == SoundState.Stopped) stream.Play();
        }
        catch (Exception ex) when (ex is NoAudioHardwareException or InvalidOperationException or ArgumentException) {
            Reset();
            failed = true;
            fight.Mod.Logger.Warn("PCM unavailable, switching to the embedded battle score", ex);
        }
    }

    internal static void Reset()
    {
        // OnWorldUnload may run on tML's TCP thread. Queue only the old
        // voice so a late callback can never stop a subsequent encounter.
        var old = stream;
        stream = null;
        if (old != null) Main.QueueMainThreadAction(old.Dispose);
        engine = null;
        failed = false;
        phase = cursor = 0;
    }
}
