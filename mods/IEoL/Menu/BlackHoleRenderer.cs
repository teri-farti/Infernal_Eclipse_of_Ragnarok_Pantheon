using System.Diagnostics;
using IEoL.Core;

namespace IEoL.Menu;

internal static class BlackHoleRenderer
{
    private static long last;
    internal static bool ShouldRender()
    {
        var caps = GraphicsCapabilities.Read();
        if (caps.Fps <= 0) return false;
        long now = Stopwatch.GetTimestamp();
        if (now - last < Stopwatch.Frequency / caps.Fps) return false;
        last = now;
        return true;
    }

    internal static void Reset() => last = 0;
}
