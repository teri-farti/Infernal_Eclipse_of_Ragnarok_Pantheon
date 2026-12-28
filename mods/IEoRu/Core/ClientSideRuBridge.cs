using System.Collections.Generic;
using Terraria.ModLoader;

namespace IEoRu.Core;

internal static class ClientSideRuBridge
{
    internal static readonly Dictionary<string, bool> Local = new();

    internal static void Audit(Mod owner)
    {
        foreach (var name in new[] { "CalamityRuTranslate", "NoxusBossRu", "IEoRu" }) {
            if (!ModLoader.TryGetMod(name, out var m)) continue;
            Local[name] = ModLoader.TryGetMod("IEoOC", out var engine) ? engine.Call("ClientAllowed", m) is true :
                m.Side == ModSide.Client && m.NetID < 0;
            if (m.Side == ModSide.Client && !Local[name]) owner.Logger.Warn($"{name}: {m.Side}, NetID={m.NetID}");
        }
    }
}
