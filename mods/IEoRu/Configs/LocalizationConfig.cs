using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoRu.Configs;

public sealed class LocalizationConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(false)] public bool ContributorMode;
    [DefaultValue(true)] public bool FillGaps = true;
    public override void OnChanged() => Core.UntranslatedKeyLogger.Toggle(ContributorMode);
}
