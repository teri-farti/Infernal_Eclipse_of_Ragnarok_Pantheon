using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoOC.Configs;

public abstract class ServerSettings : ModConfig
{
    public sealed override ConfigScope Mode => ConfigScope.ServerSide;
    public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
        => Core.IEoOC.Host(whoAmI);
}

public sealed class CompatibilityConfig : ServerSettings
{
    internal static CompatibilityConfig Current => ModContent.GetInstance<CompatibilityConfig>();
    [ReloadRequired, DefaultValue("")] public string DisabledPatches = "";
    [DefaultValue(true)] public bool Quarantine = true;
    [Range(2, 100), DefaultValue(5)] public int ErrorThreshold = 5;
    [Range(1, 120), DefaultValue(10)] public int WindowSeconds = 10;
    [Range(1, 600), DefaultValue(15)] public int TimeoutSeconds = 15;
    [Range(10, 500), DefaultValue(80)] public int SyncBudget = 80;
    [DefaultValue(true)] public bool PrioritySync = true;
    [DefaultValue(true)] public bool Reconnect = true;
    [DefaultValue(true)] public bool SplitSummonCooldowns = true;
    [DefaultValue(false)] public bool SplitOtherCooldowns;
}
