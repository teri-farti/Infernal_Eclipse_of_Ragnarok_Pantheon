using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoOC.Configs;

public enum InterfaceTheme { Auto, Vanilla, DarkEclipse }

public sealed class InterfaceConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(InterfaceTheme.Auto)] public InterfaceTheme Theme;
}
