using System;

namespace IEoOC.Compatibility.WorldGen;

internal static class WorldSizeAdapter
{
    internal static int Padding(int width, int height, int requested) =>
        (int)Math.Round(Math.Max(requested, 0) * Math.Clamp(Math.Min(width / 8400d, height / 2400d), .25, 1));
    // Estimate space in the usable central strata after oceans, underworld,
    // protected landmarks and margins. Do not warn on vanilla-only Small.
    internal static bool Crowded(int width, int height, double estimate) =>
        width < 8400 && height < 2400 && estimate >= .40;

    internal static double Crowding(int width, int height, int contentMods) =>
        width <= 0 || height <= 0 ? double.PositiveInfinity :
        (1_500_000d + Math.Max(0, contentMods) * 215_000d) / ((double)width * height);
}
