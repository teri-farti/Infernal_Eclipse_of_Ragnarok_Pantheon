namespace IEoOC.Compatibility.CrashFixes;

internal static class WorldGenTileSync
{
    internal static Action Install()
    {
        On_NetMessage.SendTileSquare_int_int_int_int_int_TileChangeType += Send;
        return () => On_NetMessage.SendTileSquare_int_int_int_int_int_TileChangeType -= Send;
    }

    private static void Send(On_NetMessage.orig_SendTileSquare_int_int_int_int_int_TileChangeType orig,
        int peer, int x, int y, int width, int height, TileChangeType change)
    {
        // StructureHelper sends entire schematics even while the world is being created.
        // No connection can consume those packets until initial section sync.
        if (Main.netMode == NetmodeID.Server && WorldAuditSystem.Generating && !Netplay.HasClients) return;
        if (Main.netMode != NetmodeID.Server) {
            orig(peer, x, y, width, height, change);
            return;
        }
        if (width <= 0 || height <= 0) return;
        long right = Math.Min((long)x + width, Main.maxTilesX);
        long bottom = Math.Min((long)y + height, Main.maxTilesY);
        x = Math.Max(0, x);
        y = Math.Max(0, y);
        if (right <= x || bottom <= y) return;
        width = (int)(right - x);
        height = (int)(bottom - y);
        for (int dx = 0; dx < width; dx += 32)
            for (int dy = 0; dy < height; dy += 32)
                orig(peer, x + dx, y + dy, Math.Min(32, width - dx), Math.Min(32, height - dy), change);
    }
}
