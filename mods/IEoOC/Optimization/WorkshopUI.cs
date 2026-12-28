using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria.UI;

namespace IEoOC.Optimization;

internal static class WorkshopUI
{
    private delegate bool Lookup(string name, out Mod? mod);

    internal static void Install()
    {
        if (ModLoader.TryGetMod("AlchemistNPCLite", out var alchemist) && alchemist.Version == new Version(1, 9, 9)) {
            foreach (string method in new[] { "ResetEffects", "UpdateEquips" })
                SafeDetourManager.Add("Perf/Alchemist/" + method, () => CacheLookups(alchemist, method));
        }
        if (Main.dedServ || !ModLoader.TryGetMod("ImproveGame", out var improve) || improve.Version != new Version(1, 8, 3)) return;
        SafeDetourManager.Add("Perf/ChestUsers", () => ChestUsers(improve));
        SafeDetourManager.Add("Perf/LayerOrder", () => LayerOrder(improve));
    }

    private static Action CacheLookups(Mod mod, string name)
    {
        var player = mod.Code.GetType("AlchemistNPCLite.AlchemistNPCLitePlayer", true)!;
        return new ILHook(player.GetMethod(name, Type.EmptyTypes)!, il => {
            int matches = 0;
            var c = new ILCursor(il);
            while (c.TryGotoNext(i => i.MatchLdstr(out _), i => i.MatchLdloca(out _),
                i => i.MatchCall(typeof(ModLoader), nameof(ModLoader.TryGetMod)))) {
                string key = (string)c.Next!.Operand;
                bool found = ModLoader.TryGetMod(key, out var cached);
                c.Index += 2;
                c.MoveAfterLabels();
                c.Remove();
                c.EmitDelegate<Lookup>((string actual, out Mod? result) => {
                    if (actual != key) return ModLoader.TryGetMod(actual, out result);
                    result = cached;
                    return found;
                });
                matches++;
            }
            if (matches == 0) throw new InvalidProgramException("Changed Alchemist mod lookup");
        }).Dispose;
    }

    private static Action ChestUsers(Mod mod)
    {
        var grid = mod.Code.GetType("ImproveGame.UI.ExtremeStorage.StorageGrids", true)!;
        var chests = new HashSet<int>(Main.maxPlayers);
        return new ILHook(grid.GetMethod("Update", [typeof(GameTime)])!, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.MatchNewobj<HashSet<int>>(), i => i.MatchStsfld(grid, "ChestsThatBeingUsedCache"));
            c.MoveAfterLabels();
            c.Remove();
            // The original Hide guard and player scan remain authoritative, including
            // multiplayer opens, disconnects and chest changes within the same tick.
            c.EmitDelegate<Func<HashSet<int>>>(() => { chests.Clear(); return chests; });
        }).Dispose;
    }

    private static Action LayerOrder(Mod mod)
    {
        var manager = mod.Code.GetType("ImproveGame.UIFramework.EventTriggerManager", true)!;
        var trigger = mod.Code.GetType("ImproveGame.UIFramework.EventTrigger", true)!;
        var update = manager.GetMethod("UpdateUI", BindingFlags.Public | BindingFlags.Static, [typeof(GameTime)])!;
        var dispatch = (Action<GameTime>)typeof(WorkshopUI).GetMethod(nameof(BuildDispatch), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(trigger).Invoke(null, [manager])!;
        return new ILHook(update, il => {
            if (!il.Body.Instructions.Any(i => i.MatchCall(typeof(Enumerable), "OrderBy")))
                throw new InvalidProgramException("Changed ImproveGame event order");
            var c = new ILCursor(il);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate(dispatch);
            c.Emit(OpCodes.Ret);
        }).Dispose;
    }

    private static Action<GameTime> BuildDispatch<T>(Type manager) where T : class
    {
        var focus = manager.GetProperty("FocusUIElement")!.SetMethod!.CreateDelegate<Action<UIElement?>>();
        var current = manager.GetProperty("CurrentEventTrigger")!.SetMethod!.CreateDelegate<Action<T>>();
        var layers = manager.GetProperty("LayersPriority")!.GetMethod!.CreateDelegate<Func<List<string>>>();
        var handlers = manager.GetProperty("EventTriggerInstances")!.GetMethod!.CreateDelegate<Func<Dictionary<string, List<T>>>>();
        var update = typeof(T).GetMethod("Update", [typeof(GameTime)])!.CreateDelegate<Action<T, GameTime>>();
        var order = Comparer<T>.Default;
        var scratch = new List<T>(32);
        return time => {
            focus(null);
            var map = handlers();
            foreach (var layer in layers()) {
                if (!map.TryGetValue(layer, out var events)) continue;
                // Make a stable snapshot before callbacks. Triggers may reorder themselves
                // during Update and the original OrderBy preserves equal-priority order.
                scratch.Clear();
                foreach (var item in events) {
                    int i = scratch.Count;
                    scratch.Add(item);
                    while (i > 0 && order.Compare(scratch[i - 1], item) > 0) {
                        scratch[i] = scratch[i - 1];
                        i--;
                    }
                    scratch[i] = item;
                }
                foreach (var item in scratch) {
                    current(item);
                    if (item != null) update(item, time);
                }
            }
            scratch.Clear();
        };
    }
}
