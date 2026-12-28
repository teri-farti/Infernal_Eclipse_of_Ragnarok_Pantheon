using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoL.Configs;

public enum VisualProfile { Automatic, Quality, LowEndSteamDeck }
public enum MenuMusicSource { BlackHole, Pantheon, Terraria }

public sealed class VisualConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(false)] public bool SelectBlackHole;
    [DefaultValue(VisualProfile.Automatic)] public VisualProfile Profile;
    [Range(.25f, 1f), DefaultValue(1f)] public float LensScale = 1f;
    [OptionStrings(new[] { "0", "30", "45", "60" }), DefaultValue("0")] public string MenuFps = "0";
    [DefaultValue(true)] public bool PixelBands = true;
    [DefaultValue(true)] public bool BatteryFallback = true;
    [DefaultValue(MenuMusicSource.BlackHole)] public MenuMusicSource MenuMusic;
}
