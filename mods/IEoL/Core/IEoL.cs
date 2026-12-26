using Terraria;
using Terraria.ModLoader;

namespace IEoL.Core;

public sealed class IEoL : Mod
{
    public override void PostSetupContent()
    {
        if (!Main.dedServ) Compatibility.ClientSideGraphicsBridge.Audit(this);
    }

    public override object Call(params object[] args) => ModCallRouter.Call(args);
    public override void Unload()
    {
        PowerProfileDetector.Clear();
        Menu.BlackHoleRenderer.Reset();
        Compatibility.ClientSideGraphicsBridge.Clear();
    }
}
