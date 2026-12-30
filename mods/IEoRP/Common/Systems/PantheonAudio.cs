using Microsoft.Xna.Framework.Audio;
using Terraria.Audio;

namespace IEoRP.Common.Systems;

internal static class PantheonAudio
{
    internal const string Menu = "IEoRP/Assets/Music/PantheonMenu";
    internal const string Dawn = "IEoRP/Assets/Music/PantheonBossPhase1";
    internal const string Totality = "IEoRP/Assets/Music/PantheonBossPhase2";
    internal const string Engine = "IEoRP/Assets/Music/PantheonBossPhase3";
    internal const string Ragnarok = "IEoRP/Assets/Music/PantheonBossPhase4";
    internal const string Nova = "IEoRP/Assets/Music/PantheonBossPhase5";

    internal static readonly SoundStyle Slash = new("IEoRP/Assets/Sounds/DimensionSlash") { Volume = .65f };
    internal static readonly SoundStyle Charge = new("IEoRP/Assets/Sounds/LaserCharge") { Volume = .56f };
    internal static readonly SoundStyle Gravity = new("IEoRP/Assets/Sounds/GravityWell") { Volume = .61f };
    internal static readonly SoundStyle Supernova = new("IEoRP/Assets/Sounds/Supernova") { Volume = .78f };
    internal static readonly SoundStyle Burst = new("IEoRP/Assets/Sounds/SolarBurst") { Volume = .37f, PitchVariance = .10f, MaxInstances = 2 };
    internal static readonly SoundStyle Cut = new("IEoRP/Assets/Sounds/RiftCut") { Volume = .63f, PitchVariance = .14f, MaxInstances = 2 };
    internal static readonly SoundStyle Lance = new("IEoRP/Assets/Sounds/PhotonLance") { Volume = .54f, PitchVariance = .08f, MaxInstances = 2 };
    internal static readonly SoundStyle Warp = new("IEoRP/Assets/Sounds/PortalSnap") { Volume = .43f, PitchVariance = .12f, MaxInstances = 2 };

    internal static readonly SoundStyle Roar = new("IEoRP/Assets/Sounds/PantheonBossRoar") { Volume = .74f };
    internal static readonly SoundStyle Warning = new("IEoRP/Assets/Sounds/EclipseTelegraph") { Volume = .74f, MaxInstances = 2 };
    internal static readonly SoundStyle Fracture = new("IEoRP/Assets/Sounds/PhaseFracture") { Volume = .78f };
    internal static readonly SoundStyle Collapse = new("IEoRP/Assets/Sounds/PantheonCollapse") { Volume = .78f };
    internal static readonly SoundStyle Codex = new("IEoRP/Assets/Sounds/CodexUse") { Volume = .38f };
    internal static readonly SoundStyle Pulse = new("IEoRP/Assets/Sounds/EclipsePulse") { Volume = .34f, PitchVariance = .08f, MaxInstances = 3 };
    internal static readonly SoundStyle Awaken = new("IEoRP/Assets/Sounds/PantheonAwaken") { Volume = .66f };

    internal static void Register()
    {
        if (Main.dedServ) return;
        if (!SoundEngine.IsAudioSupported) return;
        foreach (var cue in new[] { Roar, Warning, Fracture, Collapse, Awaken,
            Slash, Charge, Gravity, Supernova })
            CrossModRefs.Engine.Call("RegisterTelegraphSound", cue);
    }

    internal static bool Nearby(NPC n, Player player) => n.target == player.whoAmI ||
        Vector2.DistanceSquared(player.Center, n.Center) < 2800 * 2800;

    internal static void Play(in SoundStyle cue, Vector2? position = null)
    {
        if (Main.dedServ) return;
        if (!SoundEngine.IsAudioSupported || SoundEngine.SoundPlayer == null || Main.gameMenu) return;
        try { SoundEngine.PlaySound(cue, position); }
        catch (NoAudioHardwareException) { }
    }

    internal static int Slot(string path, int fallback = -1)
    {
        if (Main.dedServ || !SoundEngine.IsAudioSupported) return fallback;
        int slot = MusicLoader.GetMusicSlot(path);
        return slot > 0 ? slot : fallback;
    }
}

// Slot zero is tML's explicit silence while the PCM mix owns this scene.
// Keep a native OGG mix for platforms where streaming voices are unavailable.
[Autoload(Side = ModSide.Client)]
public sealed class PantheonMusicScene : ModSceneEffect
{
    private int track = -1;
    public override int Music => BattleStream.Playing || EclipseScene.Current is { Dying: true } ? 0 : track;
    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;
    public override float GetWeight(Player player) => .95f;

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || Main.gameMenu || !SoundEngine.IsAudioSupported || player.whoAmI != Main.myPlayer) return false;
        track = -1;
        foreach (var n in Main.ActiveNPCs) {
            if (n.ModNPC is not Encounter || n.life <= 0 || !PantheonAudio.Nearby(n, player)) continue;
            track = PantheonAudio.Slot((int)n.ai[0] switch {
                    2 => PantheonAudio.Totality, 3 => PantheonAudio.Engine,
                    4 => PantheonAudio.Ragnarok, 5 => PantheonAudio.Nova, _ => PantheonAudio.Dawn
                });
            break;
        }
        return track > 0;
    }
}
