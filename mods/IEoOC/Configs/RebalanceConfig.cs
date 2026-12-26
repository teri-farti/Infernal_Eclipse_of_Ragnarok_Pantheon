using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace IEoOC.Configs;

public enum Profile { PantheonStandard, TrueInfernal, RelaxedCrossmod, Custom }

public sealed class RebalanceConfig : ServerSettings
{
    internal static RebalanceConfig Current => ModContent.GetInstance<RebalanceConfig>();
    [DefaultValue(Profile.PantheonStandard)] public Profile Balance;
    [DefaultValue(true)] public bool Bosses = true;
    [DefaultValue(true)] public bool Enemies = true;
    [DefaultValue(true)] public bool Weapons = true;
    [DefaultValue(true)] public bool Armor = true;
    [DefaultValue(true)] public bool Accessories = true;
    [Range(.25f, 5f), DefaultValue(1.2f)] public float BossLife = 1.2f;
    [Range(.25f, 5f), DefaultValue(1.1f)] public float EnemyLife = 1.1f;
    [Range(.05f, 3f), DefaultValue(.21f)] public float DamageKnee = .21f;
    [Range(.25f, 2f), DefaultValue(1f)] public float ArmorFactor = 1f;
    [Range(.25f, 2f), DefaultValue(1f)] public float AccessoryFactor = 1f;
}
