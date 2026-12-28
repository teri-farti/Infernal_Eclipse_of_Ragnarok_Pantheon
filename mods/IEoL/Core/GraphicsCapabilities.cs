using System;
using IEoL.Configs;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace IEoL.Core;

internal static class GraphicsCapabilities
{
    private static Func<bool>? safeBoot;
    internal static bool SafeBoot => (safeBoot ??= SafeReader())();

    private static Func<bool> SafeReader()
    {
        if (!ModLoader.TryGetMod("IEoOC", out var engine)) return static () => false;
        return engine.Call("SafeBootReader") as Func<bool> ?? (() => engine.Call("SafeBoot") is true);
    }

    internal static bool LowPowerAudio {
        get {
            if (Main.dedServ) return false;
            var cfg = ModContent.GetInstance<VisualConfig>();
            return cfg.Profile == VisualProfile.LowEndSteamDeck ||
                cfg.Profile == VisualProfile.Automatic && (PowerProfileDetector.Deck ||
                    Main.instance?.GraphicsDevice is not { GraphicsProfile: GraphicsProfile.HiDef }) ||
                cfg.BatteryFallback && PowerProfileDetector.OnBattery() == true;
        }
    }

    internal static (float Scale, int Fps, bool SpriteBatch, bool Deck, bool? Battery) Read()
    {
        if (Main.dedServ) return (0, 0, true, false, null);
        var cfg = ModContent.GetInstance<VisualConfig>();
        var power = PowerProfileDetector.OnBattery();
        bool deck = PowerProfileDetector.Deck;
        bool basic = Main.instance?.GraphicsDevice is not { GraphicsProfile: GraphicsProfile.HiDef };
        bool low = cfg.Profile == VisualProfile.LowEndSteamDeck || cfg.Profile == VisualProfile.Automatic && (deck || basic);
        bool fallback = basic || SafeBoot || power == true && cfg.BatteryFallback;
        return (Math.Clamp(cfg.LensScale, .25f, low ? .5f : 1f),
            FrameRate(int.TryParse(cfg.MenuFps, out int limit) ? limit : 60, low), fallback, deck, power);
    }

    private static int FrameRate(int requested, bool low)
    {
        if (low) return 30;
        return requested switch { <= 0 => 0, <= 30 => 30, <= 45 => 45, _ => 60 };
    }
}
