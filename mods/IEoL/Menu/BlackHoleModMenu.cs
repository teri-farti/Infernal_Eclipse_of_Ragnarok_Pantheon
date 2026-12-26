using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace IEoL.Menu;

public sealed class BlackHoleModMenu : ModMenu
{
    public override bool IsAvailable => !Main.dedServ && !Core.GraphicsCapabilities.SafeBoot;
    public override string DisplayName => Language.GetTextValue("Mods.IEoL.Menu");
}
