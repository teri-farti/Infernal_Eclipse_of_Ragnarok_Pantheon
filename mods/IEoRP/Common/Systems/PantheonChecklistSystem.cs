using System.Reflection;

namespace IEoRP.Common.Systems;

public sealed class PantheonChecklistSystem : ModSystem
{
    private int? previousUnlocks;
    public override void OnWorldUnload() => previousUnlocks = null;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ) return;
        if (Main.gameMenu || !Main.LocalPlayer.active || Main.GameUpdateCount % 15 != 0) return;
        int unlocked = (NPC.downedBoss3 ? 1 : 0) | (NPC.downedPlantBoss ? 2 : 0) |
            (NPC.downedAncientCultist ? 4 : 0) | (NPC.downedMoonlord ? 8 : 0);
        for (int i = 0; i < CrossModRefs.Active.Count; i++)
            if (PantheonProgressionSystem.Defeated.Contains(CrossModRefs.Active[i].Mod)) unlocked |= 16 << i;
        if (previousUnlocks is int old && (unlocked & ~old) != 0) EclipsePanel.Cue("TierUnlock");
        previousUnlocks = unlocked;
    }

    internal static IEnumerable<(string Mod, int Trophy, int Seal, bool HasTrophy, bool HasSeal, bool Defeated)> Rows(Player player)
    {
        var owned = new HashSet<int>();
        foreach (var storage in new[] { player.inventory, player.bank.item, player.bank2.item, player.bank3.item, player.bank4.item })
            foreach (var item in storage) if (!item.IsAir) owned.Add(item.type);
        foreach (var source in CrossModRefs.Active)
            yield return (source.Mod, source.TrophyType, source.Seal, owned.Contains(source.TrophyType),
                owned.Contains(source.Seal), PantheonProgressionSystem.Defeated.Contains(source.Mod));
    }

    internal static bool Open(int id)
    {
        if (Main.dedServ || id <= 0 || id >= ItemLoader.ItemCount || !ModLoader.TryGetMod("RecipeBrowser", out var browser)) return false;
        // The installed RecipeBrowser.Call exposes category/filter registration only.
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        try {
            object? Instance(string type) => browser.Code.GetType("RecipeBrowser." + type)?.GetField("instance", flags)?.GetValue(null);
            var ui = Instance("RecipeBrowserUI");
            var list = Instance("RecipeCatalogueUI");
            var slot = list?.GetType().GetField("queryItem", flags)?.GetValue(list);
            var replace = slot?.GetType().GetMethod("ReplaceWithFake", flags, [typeof(int)]);
            var show = ui?.GetType().GetProperty("ShowRecipeBrowser", flags);
            if (replace == null || show?.CanWrite != true || ui == null) return false;
            var tabs = ui.GetType().GetField("tabController", flags)?.GetValue(ui);
            tabs?.GetType().GetMethod("SetPanel", [typeof(int)])?.Invoke(tabs, [0]);
            // The first click may precede Recipe Browser's first UI update.
            // ReplaceWithFake indexes categories[0] even when the list is still null.
            var shared = Instance("SharedUI");
            var categories = shared?.GetType().GetField("categories", flags);
            if (categories != null && categories.GetValue(shared) == null) {
                shared!.GetType().GetMethod("Update", flags, Type.EmptyTypes)?.Invoke(shared, null);
                if (categories.GetValue(shared) is not System.Collections.ICollection { Count: > 0 }) return false;
            }
            replace.Invoke(slot, [id]);
            show.SetValue(ui, true);
            return true;
        }
        catch (Exception ex) { browser.Logger.Warn("Pantheon query: " + ex.GetBaseException().Message); return false; }
    }

    // Boss Checklist 2.2.4 collects LogBoss during PostSetupContent, then
    // sorts and indexes records in AddRecipes. Only change the sort weight.
    public override void AddRecipeGroups()
    {
        if (!ModLoader.TryGetMod("BossChecklist", out var log) ||
            !TryFind<ModNPC>("NoxusBoss", "NamelessDeityBoss", out var final)) return;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic;
        try {
            var tracker = log.Code.GetType("BossChecklist.BossChecklist", true)!
                .GetField("bossTracker", flags | BindingFlags.Static)?.GetValue(null);
            var entries = tracker?.GetType().GetField("SortedEntries", flags | BindingFlags.Instance)?
                .GetValue(tracker) as System.Collections.IEnumerable;
            var info = log.Code.GetType("BossChecklist.EntryInfo", true)!;
            var ids = info.GetField("npcIDs", flags | BindingFlags.Instance);
            var weight = info.GetField("progression", flags | BindingFlags.Instance);
            if (entries == null || ids == null || weight?.FieldType != typeof(float))
                throw new MissingMemberException("BossChecklist entry layout");
            object? deity = null;
            float last = 0;
            foreach (object entry in entries) {
                if (ids.GetValue(entry) is List<int> list && list.Contains(final.Type)) {
                    if (deity != null) throw new InvalidDataException("Multiple Nameless Deity records");
                    deity = entry;
                }
                else if (weight.GetValue(entry) is float score && float.IsFinite(score))
                    last = Math.Max(last, score);
            }
            if (deity == null) throw new MissingMemberException("Nameless Deity record");
            // Mutant uses 100,000,000f, where adding 1 still yields the same float.
            var value = Math.Max((float)weight.GetValue(deity)!, MathF.BitIncrement(last));
            if (!float.IsFinite(value)) throw new InvalidDataException("Invalid final boss sort weight");
            weight.SetValue(deity, value);
            Mod.Logger.Info($"BossChecklist final: {final.FullName} progression={value} previousMax={last}");
        }
        catch (Exception ex) { Mod.Logger.Warn("BossChecklist order: " + ex.GetBaseException().Message); }
    }

    internal static void RegisterBosses(Mod mod)
    {
        if (!ModLoader.TryGetMod("BossChecklist", out var checklist)) return;
        float[] order = [30f, 6.9f, 12.9f, 17.9f];
        int[] keys = [ItemType<PantheonEclipseCore>(), ItemType<CinderKey>(), ItemType<TideKey>(), ItemType<AstralKey>()];
        foreach (int i in Enumerable.Range(0, 4)) {
            int type = PantheonProgressionSystem.BossTypes[i];
            var info = new Dictionary<string, object> { ["spawnItems"] = keys[i] };
            if (i == 0) info["collectibles"] = new List<int> { ItemType<PantheonTrophy>(), ItemType<PantheonRelic>() };
            try {
                checklist.Call("LogBoss", mod, NPCLoader.GetNPC(type).Name, order[i],
                    (Func<bool>)(() => PantheonProgressionSystem.Downed(i)), type, info);
            }
            catch (Exception ex) { mod.Logger.Warn("BossChecklist: " + ex.GetBaseException().Message); }
        }
    }
}
