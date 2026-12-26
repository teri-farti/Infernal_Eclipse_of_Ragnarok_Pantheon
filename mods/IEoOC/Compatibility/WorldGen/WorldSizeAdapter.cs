using System;

namespace IEoOC.Compatibility.WorldGen;

internal static class WorldSizeAdapter
{
    internal static int Padding(int width, int height, int requested) =>
        (int)Math.Round(Math.Max(requested, 0) * Math.Clamp(Math.Min(width / 8400d, height / 2400d), .25, 1));
    internal static double Crowding(int width, int height, int contentMods) =>
        width <= 0 || height <= 0 ? double.PositiveInfinity :
        (1_500_000d + Math.Max(0, contentMods) * 215_000d) / ((double)width * height);
}
