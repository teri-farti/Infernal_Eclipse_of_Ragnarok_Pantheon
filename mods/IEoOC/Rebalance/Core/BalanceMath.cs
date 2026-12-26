using System;

namespace IEoOC.Rebalance;

internal static class BalanceMath
{
    // Preserve penalties and small bonuses. Retain one third of the excess.
    internal static float Cap(float bonus, float knee)
    {
        if (!float.IsFinite(bonus)) return 0;
        knee = float.IsFinite(knee) ? Math.Max(0, knee) : .21f;
        return bonus <= knee ? bonus : knee + (bonus - knee) / 3;
    }

    internal static int Scale(int value, float multiplier) => value <= 0 || !float.IsFinite(multiplier)
        ? value : (int)Math.Clamp(Math.Round((double)value * multiplier), 1, int.MaxValue / 4);
}
