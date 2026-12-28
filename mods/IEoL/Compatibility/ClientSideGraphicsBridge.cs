using System.Collections.Generic;
using Terraria.ModLoader;

namespace IEoL.Compatibility;

internal static class ClientSideGraphicsBridge
{
    internal static readonly Dictionary<string, bool> Local = new();

    internal static void Audit(Mod owner)
    {
        string[] names = ["IEoL", "Lights", "RealisticSky", "TerrariaAmbience", "TerrariaAmbienceAPI",
            "BetterBossBarPlus", "PrettyRarities", "FixHotbarRarity", "WeaponOutLite", "ColoredCalRelics",
            "ColoredFargoRelics", "ColouredModsRelics"];
        foreach (string name in names) {
            if (!ModLoader.TryGetMod(name, out var mod)) continue;
            bool allowed = ModLoader.TryGetMod("IEoOC", out var engine) ? engine.Call("ClientAllowed", mod) is true :
                mod.Side == ModSide.Client && mod.NetID < 0;
            Local[name] = allowed;
            if (mod.Side == ModSide.Client && !allowed) owner.Logger.Warn($"{name}: {mod.Side}, NetID={mod.NetID}");
        }
    }

    internal static void Clear() => Local.Clear();
}
