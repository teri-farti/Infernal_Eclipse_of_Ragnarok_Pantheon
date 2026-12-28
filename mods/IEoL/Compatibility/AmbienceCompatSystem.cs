using System;
using System.Collections.Generic;
using System.Reflection;
using IEoL.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace IEoL.Compatibility;

[Autoload(Side = ModSide.Client)]
public sealed class AmbienceCompatSystem : ModSystem
{
    private readonly List<ILHook> hooks = new();
    private Func<object?>? current;
    private float gain = 1;
    private bool subworld;

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        if (!SoundEngine.IsAudioSupported || GraphicsCapabilities.SafeBoot) return;
        if (ModLoader.TryGetMod("SubworldLibrary", out var library))
            current = library.Code.GetType("SubworldLibrary.SubworldSystem")?.GetProperty("Current",
                BindingFlags.Public | BindingFlags.Static)?.GetMethod?.CreateDelegate<Func<object?>>();
        if (ModLoader.TryGetMod("TerrariaAmbienceAPI", out var api)) {
            Patch(api, "TerrariaAmbienceAPI.Common.ModAmbience", "INTERNAL_Update");
            Patch(api, "TerrariaAmbienceAPI.Common.ModStreamedAmbience", "UpdatePlayback", true);
        }
        if (ModLoader.TryGetMod("TerrariaAmbience", out var ambience)) {
            Patch(ambience, "TerrariaAmbience.Content.Players.AmbientPlayer", "UpdateLocalPlayer");
            Patch(ambience, "TerrariaAmbience.Common.PositionalAudio2D", "Update");
        }
    }

    // Scale each fresh output value, never the source fade, the user's slider,
    // a previous frame's result, or the instances used by footsteps and weapons.
    private void Patch(Mod owner, string type, string name, bool streaming = false)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic;
        try {
            var target = owner.Code.GetType(type, true)!;
            var method = target.GetMethod(name, flags, Type.EmptyTypes);
            if (method?.ReturnType != typeof(void)) throw new MissingMethodException(type, name);
            hooks.Add(new ILHook(method, il => {
                var c = new ILCursor(il);
                if (streaming) {
                    var instance = target.GetField("SoundInstance", flags);
                    var level = target.GetProperty("Volume", flags)?.GetMethod;
                    if (method.IsStatic || instance?.FieldType != typeof(DynamicSoundEffectInstance) ||
                        level?.ReturnType != typeof(float)) throw new MissingMemberException(type, "SoundInstance/Volume");
                    // Streamed fades stop writing Volume at their target. Refresh even on steady frames.
                    c.Emit(OpCodes.Ldarg_0);
                    c.Emit(OpCodes.Ldfld, instance);
                    c.Emit(OpCodes.Ldarg_0);
                    c.Emit(OpCodes.Call, level);
                    c.EmitDelegate<Action<DynamicSoundEffectInstance?, float>>((sound, volume) => {
                        if (sound is { IsDisposed: false }) sound.Volume = volume * gain;
                    });
                    return;
                }
                if (!c.TryGotoNext(i => i.MatchCallvirt<SoundEffectInstance>("set_Volume")))
                    throw new InvalidProgramException("Expected IL pattern missing in " + il.Method.FullName);
                c.MoveAfterLabels();
                c.EmitDelegate<Func<float, float>>(volume => volume * gain);
            }));
        }
        catch (Exception ex) { Mod.Logger.Warn($"Skipped optional ambience adapter {type}.{name}: {ex.Message}"); }
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ) return;
        if (hooks.Count == 0) return;
        if (current != null && Main.GameUpdateCount % 15 == 0) subworld = current() != null;
        float target = subworld ? .52f : 1f;
        foreach (var n in Main.ActiveNPCs) {
            if (!n.boss && !NPCID.Sets.ShouldBeCountedAsBoss[n.type]) continue;
            if (n.target != Main.myPlayer && Vector2.DistanceSquared(n.Center, Main.LocalPlayer.Center) > 2800 * 2800) continue;
            target = n.ModNPC?.Mod.Name == "IEoRP" ? .2f : .32f;
            break;
        }
        gain = MathHelper.Lerp(gain, target, gain > target ? .16f : .035f);
        if (Math.Abs(gain - target) < .001f) gain = target;
    }

    public override void OnWorldUnload()
    {
        gain = 1;
        subworld = false;
    }

    public override void Unload()
    {
        foreach (var hook in hooks) hook.Dispose();
        hooks.Clear();
        current = null;
        OnWorldUnload();
    }
}
