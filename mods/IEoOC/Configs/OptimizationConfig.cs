using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoOC.Configs;

public sealed class OptimizationConfig : ModConfig
{
    internal static OptimizationConfig Current => ModContent.GetInstance<OptimizationConfig>();
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(true)] public bool ShowSoftCapTooltips = true;
    [DefaultValue(true)] public bool VisualBudget = true;
    [DefaultValue(false)] public bool LowPowerAudio;
    [DefaultValue(140), Range(30, 800)] public int DensityThreshold = 140;
    [DefaultValue(.4f), Range(.15f, 1f)] public float OpacityFloor = .4f;
    [DefaultValue(true)] public bool Warmup = true;
    [DefaultValue(2), Range(1, 8)] public int WarmupMs = 2;
    [DefaultValue(96), Range(16, 512)] public int TextureLimit = 96;
}
