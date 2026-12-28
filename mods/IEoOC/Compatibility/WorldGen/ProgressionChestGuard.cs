namespace IEoOC.Compatibility.WorldGen;

internal static class ProgressionChestGuard
{
    private static readonly HashSet<int> Watch = new(), Seen = new();
    private static readonly Dictionary<int, int> Altars = new();
    private static readonly HashSet<int> Existing = new();

    internal static void Clear() { Watch.Clear(); Seen.Clear(); Altars.Clear(); Existing.Clear(); }

    internal static readonly string[] Sources = ["CalamityMod", "ThoriumMod", "SOTS", "Redemption", "InfernumMode", "NoxusBoss",
            "FargowiltasSouls", "ContinentOfJourney", "EbonianMod", "Consolaria", "Clamity", "CalamityEntropy",
            "CatalystMod", "WoTM", "CalamityHunt"];

    internal static void Start()
    {
        // Only compensate content known to have been generated. Never grant unearned boss drops.
        foreach (var item in ModContent.GetContent<ModItem>()) {
            if (!Sources.Contains(item.Mod.Name)) continue;
            if (new[] { "Key", "Sigil", "Summon", "Altar", "Keystone", "Access", "Beacon", "Shrine", "Tablet" }
                .Any(part => item.Name.Contains(part, StringComparison.OrdinalIgnoreCase))) Watch.Add(item.Type);
            if (item.Item.createTile > -1 && (item.Name.Contains("Altar") || item.Name.Contains("Keystone")))
                Altars[item.Item.createTile] = item.Type;
        }
    }

    internal static void Observe()
    {
        if (!WorldProtectionConfig.Current.ChestGuard) return;
        foreach (var chest in Main.chest) {
            if (chest == null || !Terraria.WorldGen.InWorld(chest.x, chest.y) ||
                !Main.tile[chest.x, chest.y].HasTile || !Main.tileContainer[Main.tile[chest.x, chest.y].TileType]) continue;
            foreach (var item in chest.item)
                if (item != null && item.stack > 0 && Watch.Contains(item.type)) Seen.Add(item.type);
        }
    }

    internal static void Tile(int type, bool final)
    {
        if (Altars.TryGetValue(type, out int item)) (final ? Existing : Seen).Add(item);
    }

    internal static void Finish()
    {
        foreach (var chest in Main.chest) {
            if (chest == null || !Terraria.WorldGen.InWorld(chest.x, chest.y) || !Main.tile[chest.x, chest.y].HasTile ||
                !Main.tileContainer[Main.tile[chest.x, chest.y].TileType]) continue;
            foreach (var item in chest.item)
                if (item != null && item.stack > 0) Existing.Add(item.type);
        }
        Seen.ExceptWith(Existing);
        if (Seen.Count == 0) return;
        foreach (var batch in Seen.Order().Chunk(Chest.maxItems)) {
            int id = FindSpace();
            if (id < 0) { GenPassTimingLogger.Log("No safe chest site: " + string.Join(",", batch)); return; }
            var chest = Main.chest[id];
            chest.name = DiffCommand.Text("SafetyChest");
            for (int i = 0; i < batch.Length; i++) {
                chest.item[i].SetDefaults(batch[i]);
                Existing.Add(batch[i]);
                GenPassTimingLogger.Log($"Recovered {chest.item[i].ModItem?.FullName} at {chest.x},{chest.y}");
            }
        }
    }

    private static int FindSpace()
    {
        for (int d = 5; d <= 100; d++) foreach (int side in new[] { -1, 1 }) {
            int x = Main.spawnTileX + d * side;
            for (int y = Main.spawnTileY - 25; y <= Main.spawnTileY + 25; y++) {
                if (!Terraria.WorldGen.InWorld(x, y, 10) || Main.tile[x, y].HasTile || Main.tile[x + 1, y].HasTile ||
                    !Terraria.WorldGen.SolidTile(x, y + 1) || !Terraria.WorldGen.SolidTile(x + 1, y + 1)) continue;
                var site = new Rectangle(x, y - 1, 2, 3);
                if (Main.tile[x, y - 1].HasTile || Main.tile[x + 1, y - 1].HasTile ||
                    Main.tile[x, y].LiquidAmount > 0 || Main.tile[x + 1, y].LiquidAmount > 0 ||
                    Main.tile[x, y - 1].LiquidAmount > 0 || Main.tile[x + 1, y - 1].LiquidAmount > 0 ||
                    !WorldAuditSystem.Map.Free(site, "safety-chest") ||
                    !Terraria.WorldBuilding.GenVars.structures.CanPlace(site, 2)) continue;
                int id = Terraria.WorldGen.PlaceChest(x, y);
                if (id >= 0) return id;
            }
        }
        return -1;
    }
}
