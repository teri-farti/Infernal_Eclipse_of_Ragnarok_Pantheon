namespace IEoOC.Rebalance;

internal readonly record struct BalanceRules(float Boss, float Enemy, float Knee, float Armor, float Accessory)
{
    internal static BalanceRules Current
    {
        get {
            var c = RebalanceConfig.Current;
            return c.Balance switch {
                Profile.TrueInfernal => new(1.45f, 1.22f, .18f, .90f, .85f),
                Profile.RelaxedCrossmod => new(.86f, .92f, .65f, 1.12f, 1.15f),
                Profile.Custom => new(c.BossLife, c.EnemyLife, c.DamageKnee, c.ArmorFactor, c.AccessoryFactor),
                _ => new(1.15f, 1.06f, .21f, .96f, .95f)
            };
        }
    }

    internal static readonly bool External = ModLoader.HasMod("WHummusMultiModBalancing") || ModLoader.HasMod("RevengeancePlus");
    internal static bool Owns(Mod? mod) => !External || mod?.Name == "IEoRP";
    internal static float Cap(float bonus) => RebalanceConfig.Current.Weapons ? BalanceMath.Cap(bonus, Current.Knee) : bonus;
}
