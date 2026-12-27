using MonoMod.RuntimeDetour;
using System.Threading;

namespace IEoOC.Compatibility.CrashFixes;

internal static class TileFrameGuard
{
    [ThreadStatic] private static HashSet<(int X, int Y, int Type)>? path;
    private static int reported;

    internal static void Install()
    {
        int shadowType = ModContent.TryFind<ModTile>("ContinentOfJourney", "ShadowChest", out var chest)
            ? chest.Type : -1;
        SafeDetourManager.Add("TileFrame", () => {
            var check = typeof(TileLoader).GetMethod(nameof(TileLoader.CheckModTile),
                [typeof(int), typeof(int), typeof(int)])!;
            var hook = new Hook(check, (Action<Action<int, int, int>, int, int, int>)Guard);
            return hook.Dispose;
        });

        void Guard(Action<int, int, int> orig, int x, int y, int type)
        {
            if (type < TileID.Count || Terraria.WorldGen.destroyObject) { orig(x, y, type); return; }
            if (!Terraria.WorldGen.InWorld(x, y)) return;
            if (WorldAuditSystem.Generating && type == shadowType) {
                // ShadowWallPass temporarily removes support tiles while placing the room.
                var t = Main.tile[x, y];
                if (t.HasTile && t.TileType == shadowType && t.TileFrameX >= 0 && t.TileFrameY >= 0 &&
                    Chest.FindChest(x - t.TileFrameX / 18 % 2, y - t.TileFrameY / 18 % 2) >= 0) return;
            }

            // CheckModTile reframes neighbours even if a mod vetoes destruction.
            // Break only the current recursive chain, never suppress later independent checks.
            var stack = path ??= new();
            var key = (x, y, type);
            if (stack.Count >= 64 || !stack.Add(key)) {
                if (Interlocked.Increment(ref reported) <= 8)
                    DiagnosticsLogger.Write($"Stopped recursive framing of {TileLoader.GetTile(type)?.FullName} at {x},{y} depth={stack.Count}");
                return;
            }
            try { orig(x, y, type); }
            finally { stack.Remove(key); }
        }
    }
}
