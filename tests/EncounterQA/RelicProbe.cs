using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace EncounterQA;

// Run before world load, only on the disposable test servers.
public sealed class RelicProbe : ModSystem
{
    public override void PostSetupRecipes()
    {
        if (!Main.dedServ) return;
        string save = Path.GetFullPath(Main.SavePath);
        if (Environment.GetEnvironmentVariable("IEO_NETWORK_SAVE") != save &&
            Environment.GetEnvironmentVariable("IEO_TEST_SAVE") != save) return;

        var variants = ModLoader.GetMod("IEoRP").GetContent<ModItem>()
            .Where(item => item.Name.StartsWith("Infernum_", StringComparison.Ordinal))
            .ToDictionary(item => item.Type);
        if (!ModLoader.TryGetMod("InfernumMode", out var infernum)) {
            if (variants.Count != 0) throw new Exception("Infernum items loaded without Infernum");
            return;
        }

        foreach (var (id, variant) in variants) {
            var item = new Item(id);
            var tile = TileObjectData.GetTileData(item.createTile, item.placeStyle);
            if (tile is not { Width: 3, Height: 4 } ||
                TileLoader.GetItemDropFromTypeAndStyle(item.createTile, item.placeStyle) != id ||
                TileLoader.GetItemDropFromTypeAndStyle(item.createTile, 1) != id)
                throw new Exception("Invalid relic placement or drop: " + variant.FullName);
        }

        var conditions = new List<IItemDropRuleCondition>();
        var seen = new HashSet<int>();
        foreach (int npc in ContentSamples.NpcsByNetId.Keys.Where(id => id > 0)) {
            var rates = new List<DropRateInfo>();
            foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(npc, false))
                rule.ReportDroprates(rates, new DropRateInfoChainFeed(1f));
            var added = rates.Where(rate => variants.ContainsKey(rate.itemId)).ToArray();
            if (added.Length == 0) continue;
            if (added.Length != 1 || !rates.Any(rate => ContentSamples.ItemsByType[rate.itemId].master &&
                ContentSamples.ItemsByType[rate.itemId].createTile != -1))
                throw new Exception("Duplicate Infernum drop or missing original on NPC " + npc);
            seen.Add(added[0].itemId);
            conditions.Add(added[0].conditions.Single());
        }

        // These are the pinned Core / FullLight defaults, including alternate boss forms.
        if (variants.Count != 50 || seen.Count != variants.Count || conditions.Count != 55)
            throw new Exception($"Infernum coverage changed: {seen.Count}/{variants.Count}, {conditions.Count} NPCs");

        bool original = (bool)infernum.Call("GetInfernumActive");
        try {
            foreach (bool active in new[] { false, true }) {
                infernum.Call("SetInfernumActive", active);
                if (conditions.Any(c => c.CanDrop(default) != active ||
                    c.CanDrop(new DropAttemptInfo { IsInSimulation = true })))
                    throw new Exception("Infernum drop condition ignored mode or simulation");
            }
        }
        finally { infernum.Call("SetInfernumActive", original); }
        Mod.Logger.Info($"Infernum relics OK: {seen.Count} items, {conditions.Count} NPCs");
    }
}
