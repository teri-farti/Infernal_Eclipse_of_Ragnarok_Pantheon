namespace IEoRP.Menu;

public sealed class PantheonModMenu : ModMenu
{
    public override bool IsAvailable => !Main.dedServ && (!ModLoader.HasMod("IEoL") || CrossModRefs.Engine.Call("SafeBoot") is true);
    public override string DisplayName => CrossModRefs.Text("Menu");
}
