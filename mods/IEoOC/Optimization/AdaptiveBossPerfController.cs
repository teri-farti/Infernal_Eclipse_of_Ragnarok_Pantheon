using System;
using System.Diagnostics;
using System.Runtime;
using Microsoft.Xna.Framework;
using Terraria;

namespace IEoOC.Optimization;

internal static class AdaptiveBossPerfController
{
    internal static readonly FrameBudget Budget = new();
    private static long last;
    private static bool combat, ownsMode, adaptive;
    private static GCLatencyMode previous;
    private static int quietTicks;

    internal static void Frame(GameTime time)
    {
        if (!adaptive || Main.gameMenu || Main.gamePaused || !Main.hasFocus) { last = 0; return; }
        long now = Stopwatch.GetTimestamp();
        if (last != 0) Budget.Observe((now - last) * (1000d / Stopwatch.Frequency));
        last = now;
    }

    internal static void Tick(bool fighting, bool enabled)
    {
        if (adaptive != (fighting && enabled)) {
            adaptive = fighting && enabled;
            Budget.Reset();
            last = 0;
        }
        if (combat != fighting) {
            combat = fighting;
            if (combat) {
                quietTicks = 0;
                previous = GCSettings.LatencyMode;
                if (previous is GCLatencyMode.Interactive or GCLatencyMode.Batch) {
                    try {
                        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
                        ownsMode = GCSettings.LatencyMode == GCLatencyMode.SustainedLowLatency;
                    }
                    catch (InvalidOperationException) { } // Another component entered a no-GC region.
                }
            }
            else {
                Restore();
                quietTicks = 180;
            }
        }
        if (!combat && quietTicks > 0 && --quietTicks == 0 &&
            GCSettings.LatencyMode is GCLatencyMode.Interactive or GCLatencyMode.Batch)
            GC.Collect(0, GCCollectionMode.Optimized, blocking: false, compacting: false);
    }

    private static void Restore()
    {
        if (!ownsMode) return;
        ownsMode = false;
        if (GCSettings.LatencyMode == GCLatencyMode.SustainedLowLatency) {
            try { GCSettings.LatencyMode = previous; }
            catch (InvalidOperationException) { }
        }
    }

    internal static void Reset()
    {
        Restore();
        adaptive = combat = false;
        quietTicks = 0;
        last = 0;
        Budget.Reset();
    }
}
