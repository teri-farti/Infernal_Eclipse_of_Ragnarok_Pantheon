using System.Reflection;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Optimization;

internal static class AmbienceGuard
{
    private static long nextLog;

    internal static void Install()
    {
        if (Main.dedServ) return;
        if (ModLoader.TryGetMod("TerrariaAmbience", out var ambience)) {
            const string type = "TerrariaAmbience.Content.AmbientAndMore.AmbientHandler";
            Guard(ambience, type, "Update");
            // Optional biome lookups can leave null entries. Keep checking the
            // other biomes, including SOTS, Journey, Redemption and Ebonian.
            SafeDetourManager.Add("AmbienceBiomes", () => {
                var update = ambience.Code.GetType(type, true)!.GetMethod("Update", Type.EmptyTypes)!;
                return new ILHook(update, il => {
                    var c = new ILCursor(il);
                    while (c.TryGotoNext(i => i.MatchCall(typeof(Enumerable), nameof(Enumerable.Any)) &&
                        i.Operand is Mono.Cecil.GenericInstanceMethod m && m.GenericArguments[0].FullName == typeof(ModBiome).FullName &&
                        m.Parameters.Count == 2)) {
                        c.Remove();
                        c.EmitDelegate<Func<IEnumerable<ModBiome>, Func<ModBiome, bool>, bool>>(AnyBiome);
                    }
                }).Dispose;
            });
        }
        if (ModLoader.TryGetMod("TerrariaAmbienceAPI", out var api))
            Guard(api, "TerrariaAmbienceAPI.Common.ModAmbience", "INTERNAL_Update");
    }

    private static bool AnyBiome(IEnumerable<ModBiome> biomes, Func<ModBiome, bool> active)
    {
        if (biomes == null) return false;
        if (biomes is IList<ModBiome> list) {
            for (int i = 0; i < list.Count; i++)
                if (list[i] is { } biome && active(biome)) return true;
            return false;
        }
        foreach (var biome in biomes)
            if (biome != null && active(biome)) return true;
        return false;
    }

    private static void Guard(Mod mod, string type, string name)
    {
        SafeDetourManager.Add(mod.Name + "/AudioGuard", () => {
            var method = mod.Code.GetType(type, true)!.GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes);
            if (method?.ReturnType != typeof(void)) throw new MissingMethodException(type, name);
            return new Hook(method, (Action<Action<object>, object>)Update).Dispose;
        });
    }

    // Isolate only the optional ambient callback, never Main.Update or a game AI hook.
    private static void Update(Action<object> orig, object handler)
    {
        if (Main.dedServ) return;
        try { orig(handler); }
        catch (NullReferenceException ex) {
            if (Environment.TickCount64 < nextLog) return;
            nextLog = Environment.TickCount64 + 30000;
            DiagnosticsLogger.Write($"Skipped invalid ambience frame in {handler.GetType().Name}: {ex}");
        }
    }
}
