using System;

namespace IEoOC.Optimization;

internal sealed class FrameBudget
{
    internal const double BudgetMs = 1000d / 80;
    private double average = BudgetMs;
    internal float Pressure { get; private set; }
    internal bool ReduceBloom { get; private set; }

    internal void Observe(double ms)
    {
        if (!double.IsFinite(ms) || ms <= 0) return;
        // Bound the influence of a window drag or one driver stall. The profiler keeps the raw value.
        ms = Math.Min(ms, 50);
        average += (ms - average) * (ms / (220 + ms));
        if (average > BudgetMs) Pressure = Math.Min(1, Pressure + (float)(ms / 2200));
        else if (average < 12) Pressure = Math.Max(0, Pressure - (float)(ms / 4200));
        if (Pressure >= .55f) ReduceBloom = true;
        else if (Pressure <= .20f) ReduceBloom = false;
    }

    internal void Reset()
    {
        average = BudgetMs;
        Pressure = 0;
        ReduceBloom = false;
    }
}
