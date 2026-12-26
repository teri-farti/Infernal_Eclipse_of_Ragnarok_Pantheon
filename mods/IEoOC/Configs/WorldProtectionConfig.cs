using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoOC.Configs;

public sealed class WorldProtectionConfig : ServerSettings
{
    internal static WorldProtectionConfig Current => ModContent.GetInstance<WorldProtectionConfig>();
    [DefaultValue(5), Range(1, 30)] public int Snapshots = 5;
    [DefaultValue(30), Range(15, 180)] public int StuckSeconds = 30;
    [DefaultValue(true)] public bool RecoverBosses = true;
    [DefaultValue(true)] public bool ProtectStructures = true;
    [DefaultValue(true)] public bool SmoothSeams = true;
    [DefaultValue(true)] public bool ChestGuard = true;
}
