namespace IEoOC.Diagnostics;

internal static class WorldSizeWarningUI
{
    internal static double Estimate(int width, int height) =>
        WorldSizeAdapter.Crowding(width, height, WorldAuditSystem.Enabled.Select(s => s.ModName).Distinct().Count());
}
