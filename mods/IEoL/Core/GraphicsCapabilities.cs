using System;
using IEoL.Configs;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace IEoL.Core;

internal static class GraphicsCapabilities
{
    internal static bool SafeBoot => ModLoader.TryGetMod("IEoOC", out var engine) && engine.Call("SafeBoot") is true;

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
            Math.Clamp(cfg.MenuFps, 15, low ? 30 : 144), fallback, deck, power);
    }
}
