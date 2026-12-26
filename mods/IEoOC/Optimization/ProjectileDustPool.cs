namespace IEoOC.Optimization;

// Own only temporary data. Never retain or replace a live engine entity or a network slot.
internal static class ProjectileDustPool
{
    private static readonly Stack<Vector2[]> Trails = new();
    private static readonly Stack<int[]> DustSlots = new();
    internal static Vector2[] RentTrail() => Trails.TryPop(out var a) ? a : new Vector2[Main.maxProjectiles];
    internal static int[] RentDust() => DustSlots.TryPop(out var a) ? a : new int[Main.maxDust];
    internal static void Return(Vector2[] positions, int[] dust)
    {
        Array.Clear(positions);
        Array.Clear(dust);
        if (Trails.Count < 4) Trails.Push(positions);
        if (DustSlots.Count < 4) DustSlots.Push(dust);
    }
    internal static void Clear() { Trails.Clear(); DustSlots.Clear(); }
}
