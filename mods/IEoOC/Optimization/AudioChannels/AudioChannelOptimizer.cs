using ReLogic.Utilities;
using Terraria.Audio;

namespace IEoOC.Optimization;

[Autoload(Side = ModSide.Client)]
public sealed class AudioChannelOptimizer : ModSystem
{
    private static readonly AudioChannelBudget<SlotId> Pool = new();
    private static readonly HashSet<string> Protected = new(StringComparer.Ordinal);
    private static readonly bool Deck = Environment.GetEnvironmentVariable("SteamDeck") == "1" ||
        Environment.GetEnvironmentVariable("SteamOS") == "1";
    private static bool low = Deck;
    private static Func<bool>? audioProfile;
    [ThreadStatic] private static bool weapon;
    [ThreadStatic] private static bool npc;

    internal static bool Protect(string path) => !Main.dedServ && !string.IsNullOrWhiteSpace(path) && Protected.Add(path);

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        if (SafeBootGuard.Safe || !SoundEngine.IsAudioSupported) return;
        AmbienceGuard.Install();
        SafeDetourManager.Add("AudioChannels", () => {
            // The common main-thread entry for legacy calls and both PlaySound overloads.
            On_SoundPlayer.Play_Inner += Play;
            return () => On_SoundPlayer.Play_Inner -= Play;
        });
        SafeDetourManager.Add("WeaponAudio", () => {
            On_Player.ItemCheck += ItemCheck;
            return () => On_Player.ItemCheck -= ItemCheck;
        });
        SafeDetourManager.Add("EnemyAudio", () => {
            On_NPC.AI += NpcAI;
            return () => On_NPC.AI -= NpcAI;
        });
        if (ModLoader.TryGetMod("IEoL", out var light))
            audioProfile = light.Call("AudioProfileReader") as Func<bool>;
        ReadProfile();
    }

    private static void ReadProfile() => low = Deck || OptimizationConfig.Current.LowPowerAudio ||
        audioProfile?.Invoke() == true;

    public override void PreUpdateEntities()
    {
        if (Main.dedServ) return;
        if (SafeBootGuard.Safe || !SoundEngine.IsAudioSupported) return;
        if (Main.GameUpdateCount % 120 == 0) ReadProfile();
        Pool.Update(static slot => SoundEngine.TryGetActiveSound(slot, out var sound) && sound.IsPlayingOrPaused);
    }

    private static void NpcAI(On_NPC.orig_AI orig, NPC n)
    {
        bool previous = npc;
        npc = true;
        try { orig(n); }
        finally { npc = previous; }
    }

    private static void ItemCheck(On_Player.orig_ItemCheck orig, Player player)
    {
        bool previous = weapon;
        weapon = player.HeldItem.damage > 0 && (player.whoAmI == Main.myPlayer || !player.hostile);
        try { orig(player); }
        finally { weapon = previous; }
    }

    private static SlotId Play(On_SoundPlayer.orig_Play_Inner orig, SoundPlayer self, ref SoundStyle style,
        Vector2? position, SoundUpdateCallback callback)
    {
        if (Main.dedServ || !SoundEngine.IsAudioSupported) return SlotId.Invalid;
        bool ally = weapon || VisualNoiseBudgetSystem.AlliedSource;
        // Never take ownership of tracked loops/callbacks. Unknown combat sources
        // (including mod systems outside NPC AI) can be phase and attack warnings.
        if (Main.gameMenu || npc || VisualNoiseBudgetSystem.ProtectedSource ||
            style.Type != SoundType.Sound || style.IsLooped || callback != null ||
            !ally && (position == null || PrioritySyncQueue.Combat) ||
            Protected.Contains(style.SoundPath) || style.Identifier != null && Protected.Contains(style.Identifier))
            return orig(self, ref style, position, callback);

        string key = style.Identifier ?? style.SoundPath;
        float distance = position is { } p ? Vector2.DistanceSquared(p, Main.Camera.Center) : 0;
        float gain = Pool.Admit(key, Main.GameUpdateCount, distance, style.Volume, low,
            PrioritySyncQueue.Combat, ally ? VisualNoiseBudgetSystem.AlliedPressure : 0);
        if (gain <= 0) return SlotId.Invalid;
        var copy = style with { Volume = style.Volume * gain };
        var slot = orig(self, ref copy, position, callback);
        if (slot.IsValid) Pool.Track(slot, key, Main.GameUpdateCount, style.Volume);
        return slot;
    }

    public override void OnWorldUnload() => Pool.Clear();
    public override void Unload()
    {
        Pool.Clear();
        Protected.Clear();
        audioProfile = null;
    }
}
