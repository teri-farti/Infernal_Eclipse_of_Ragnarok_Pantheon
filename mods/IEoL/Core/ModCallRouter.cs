using System.Collections.Generic;
using Terraria;

namespace IEoL.Core;

internal static class ModCallRouter
{
    internal static object Call(object[] args) => args switch {
        ["Version"] => 1,
        ["Capabilities"] => GraphicsCapabilities.Read(),
        ["LowPowerAudio"] => GraphicsCapabilities.LowPowerAudio,
        ["PlayUI", string cue] => Audio.EclipseUISounds.Play(cue),
        ["ColoredRelic"] => Compatibility.RenderCoordinator.Relic(),
        ["ResourcePacks"] => new List<string>(Compatibility.RenderCoordinator.Packs),
        ["GraphicsMods"] => new Dictionary<string, bool>(Compatibility.ClientSideGraphicsBridge.Local),
        ["RenderFrame"] => !Main.dedServ && Menu.BlackHoleRenderer.ShouldRender(),
        ["MenuAvailable"] => !Main.dedServ && !GraphicsCapabilities.SafeBoot,
        _ => false
    };
}
