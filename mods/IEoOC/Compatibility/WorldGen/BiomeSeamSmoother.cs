namespace IEoOC.Compatibility.WorldGen;

internal static class BiomeSeamSmoother
{
    internal static void Run()
    {
        var areas = WorldAuditSystem.Map.Zones.Values.Where(z => z.Status != ZoneStatus.Missing).ToArray();
        foreach (var zone in areas.Where(z => z.Priority <= 50)) {
            var r = zone.Bounds;
            foreach (int side in new[] { -1, 1 }) {
                int edge = side < 0 ? r.Left : r.Right - 1;
                for (int d = 2; d <= 8; d++)
                    for (int y = r.Top; y < r.Bottom; y++) {
                        int x = edge + side * d;
                        if (!Terraria.WorldGen.InWorld(x, y, 12) || areas.Any(a => a.Bounds.Contains(x, y))) continue;
                        var t = Main.tile[x, y];
                        if (t.WallType != WallID.None || t.HasActuator || t.RedWire || t.GreenWire || t.BlueWire || t.YellowWire) continue;
                        if (t.HasTile && t.TileType is TileID.Stone or TileID.Dirt or TileID.Mud or TileID.Ash &&
                            !Main.tile[x, y - 1].HasTile && Main.tile[x, y + 1].HasTile) {
                            bool left = Main.tile[x - 1, y].HasTile, right = Main.tile[x + 1, y].HasTile;
                            if (left != right) t.Slope = left ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight;
                        }
                        if (t.HasTile || t.LiquidAmount == 0 || Main.tile[x, y - 1].LiquidAmount > 0) continue;
                        var lower = Main.tile[x, y + 1];
                        var a = Main.tile[x - 1, y];
                        var b = Main.tile[x + 1, y];
                        if (!lower.HasTile && lower.LiquidAmount == 0 && a.LiquidAmount == 0 && b.LiquidAmount == 0 ||
                            lower.HasTile && a.HasTile && b.HasTile) t.LiquidAmount = 0;
                    }
            }
        }
    }
}
