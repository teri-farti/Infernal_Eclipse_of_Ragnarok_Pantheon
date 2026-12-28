using System.Collections.Generic;
using Terraria;

namespace IEoL.Core;

internal static class ModCallRouter
{
    internal static object Call(object[] args) => args switch {
        ["Version"] => 1,
        ["Capabilities"] => GraphicsCapabilities.Read(),
        ["EncounterQuality"] => (System.Func<bool>)(static () => {
            var caps = GraphicsCapabilities.Read();
            return !caps.SpriteBatch && caps.Scale >= .75f;
        }),
        ["LowPowerAudio"] => GraphicsCapabilities.LowPowerAudio,
        ["AudioProfileReader"] => (System.Func<bool>)(static () => GraphicsCapabilities.LowPowerAudio),
        ["RelicReader"] => (System.Func<object>)Compatibility.RenderCoordinator.Relic,
        ["PlayUI", string cue] => Audio.EclipseUISounds.Play(cue),
        ["ColoredRelic"] => Compatibility.RenderCoordinator.Relic(),
        ["ResourcePacks"] => new List<string>(Compatibility.RenderCoordinator.Packs),
        ["GraphicsMods"] => new Dictionary<string, bool>(Compatibility.ClientSideGraphicsBridge.Local),
        ["RenderFrame"] => !Main.dedServ && Menu.BlackHoleRenderer.ShouldRender(),
        ["MenuAvailable"] => !Main.dedServ && !GraphicsCapabilities.SafeBoot,
        _ => false
    };
}
