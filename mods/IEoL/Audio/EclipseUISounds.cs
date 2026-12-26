using System;
using System.Collections.Generic;
using IEoL.Core;
using IEoL.Menu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace IEoL.Audio;

[Autoload(Side = ModSide.Client)]
public sealed class EclipseUISounds : ModSystem
{
    private static readonly Dictionary<string, SoundStyle> Sounds = new(StringComparer.Ordinal) {
        ["MenuHover"] = new("IEoL/Assets/Sounds/MenuHover") { Volume = .16f },
        ["MenuClick"] = new("IEoL/Assets/Sounds/MenuClick") { Volume = .32f },
        ["CodexOpen"] = new("IEoL/Assets/Sounds/CodexOpen") { Volume = .42f },
        ["CodexClose"] = new("IEoL/Assets/Sounds/CodexClose") { Volume = .34f },
        ["TierUnlock"] = new("IEoL/Assets/Sounds/TierUnlock") { Volume = .56f },
        ["ReportExported"] = new("IEoL/Assets/Sounds/ReportExported") { Volume = .42f },
        ["SnapshotSaved"] = new("IEoL/Assets/Sounds/SnapshotSaved") { Volume = .36f },
        ["SafeBootAlert"] = new("IEoL/Assets/Sounds/SafeBootAlert") { Volume = .44f }
    };
    private static readonly Dictionary<string, long> Next = new();
    private bool installed;

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        if (!SoundEngine.IsAudioSupported || GraphicsCapabilities.SafeBoot) return;
        On_SoundPlayer.Play_Inner += MenuSound;
        installed = true;
    }

    private static bool Ready(string name)
    {
        long now = Environment.TickCount64;
        if (now < Next.GetValueOrDefault(name)) return false;
        Next[name] = now + (name switch { "MenuHover" => 65, "MenuClick" => 40, "CodexOpen" or "CodexClose" => 100, _ => 650 });
        return true;
    }

    // Replace the default UI click in our own menu; never layer a second sound on it.
    private static SlotId MenuSound(On_SoundPlayer.orig_Play_Inner orig, SoundPlayer self, ref SoundStyle style,
        Vector2? position, SoundUpdateCallback callback)
    {
        if (Main.dedServ || !SoundEngine.IsAudioSupported) return SlotId.Invalid;
        if (Main.gameMenu && position == null && callback == null && MenuLoader.CurrentMenu is BlackHoleModMenu) {
            string? cue = style.IsVariantOf(SoundID.MenuTick) ? "MenuHover" :
                style.IsVariantOf(SoundID.MenuOpen) || style.IsVariantOf(SoundID.MenuClose) ? "MenuClick" : null;
            if (cue != null) {
                if (!Ready(cue)) return SlotId.Invalid;
                var replacement = Sounds[cue];
                return orig(self, ref replacement, null, callback);
            }
        }
        return orig(self, ref style, position, callback);
    }

    internal static bool Play(string name)
    {
        if (Main.dedServ || !SoundEngine.IsAudioSupported || SoundEngine.SoundPlayer == null ||
            !Sounds.TryGetValue(name, out var style)) return false;
        if (!Ready(name)) return true;
        try { SoundEngine.PlaySound(style); }
        catch (NoAudioHardwareException) { return false; }
        return true;
    }

    public override void Unload()
    {
        if (installed) On_SoundPlayer.Play_Inner -= MenuSound;
        Next.Clear();
    }
}
