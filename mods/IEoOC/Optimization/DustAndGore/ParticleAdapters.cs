using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Optimization;

internal static class ParticleAdapters
{
    internal static void Install()
    {
        if (ModLoader.TryGetMod("Luminance", out var luminance))
            SafeDetourManager.Add("Visual/Luminance", () => Hook(luminance, "Luminance.Core.Graphics.Particle", "Spawn", true));
        if (ModLoader.TryGetMod("CalamityMod", out var calamity))
            SafeDetourManager.Add("Visual/Calamity", () => Hook(calamity, "CalamityMod.Particles.GeneralParticleHandler", "SpawnParticle", false));
        if (ModLoader.TryGetMod("ParticleLibrary", out var library) && library.Version == new Version(3, 2, 1, 0)) {
            SafeDetourManager.Add("Perf/ParticleLayers", () => EmptyLayers(library));
            SafeDetourManager.Add("Perf/ParticleBuffers", () => EmptyBuffers(library));
            SafeDetourManager.Add("Visual/ParticleLibrary", () => DecorativeParticles(library));
        }
    }

    // V3 walks the full backing array (up to 16384 slots per buffer in FullLight)
    // even when every slot is on the free stack. Check Count at dispatch time so
    // particles created by earlier callbacks still get their first update this tick.
    private static Action EmptyBuffers(Mod mod)
    {
        var manager = mod.Code.GetType("ParticleLibrary.Core.V3.ParticleManagerV3", true)!;
        var buffer = mod.Code.GetType("ParticleLibrary.Core.V3.Particles.ParticleBuffer`1", true)!;
        var contract = mod.Code.GetType("ParticleLibrary.Core.V3.Interfaces.IUpdatable", true)!;
        var entries = (System.Collections.IList)manager.GetField("_updateables", BindingFlags.Static | BindingFlags.NonPublic)!
            .GetValue(null)!;
        var counts = new Dictionary<object, Func<int>>(entries.Count, ReferenceEqualityComparer.Instance);
        foreach (object entry in entries) {
            var type = entry.GetType();
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != buffer) continue;
            var getter = type.GetProperty("Count", BindingFlags.Instance | BindingFlags.NonPublic)!.GetMethod!;
            counts[entry] = getter.CreateDelegate<Func<int>>(entry);
        }
        DiagnosticsLogger.Write($"ParticleLibrary V3 tracked buffers={counts.Count}");
        if (counts.Count == 0) return static () => { };
        return new ILHook(manager.GetMethod("PostUpdateDusts")!, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.MatchCallvirt(contract, "Update"));
            var update = c.Next!;
            var after = update.Next!;
            c.MoveAfterLabels();
            c.Emit(OpCodes.Dup);
            c.EmitDelegate<Func<object, bool>>(entry => !counts.TryGetValue(entry, out var count) || count() != 0);
            c.Emit(OpCodes.Brtrue, update);
            c.Emit(OpCodes.Pop);
            c.Emit(OpCodes.Br, after);
        }).Dispose;
    }

    // V3 otherwise captures and restarts the current SpriteBatch even for unregistered layers.
    private static Action EmptyLayers(Mod mod)
    {
        var type = mod.Code.GetType("ParticleLibrary.Core.V3.ParticleManagerV3", true)!;
        var render = type.GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var layers = type.GetField("_renderables", BindingFlags.Static | BindingFlags.NonPublic)!;
        var contains = layers.FieldType.GetMethod("ContainsKey", [render.GetParameters()[0].ParameterType])!;
        return new ILHook(render, il => {
            var c = new ILCursor(il);
            var original = c.Next!;
            c.Emit(OpCodes.Ldsfld, layers);
            c.Emit(OpCodes.Ldarg_1);
            c.Emit(OpCodes.Callvirt, contains);
            c.Emit(OpCodes.Brtrue, original);
            c.Emit(OpCodes.Ret);
        }).Dispose;
    }

    private static Action DecorativeParticles(Mod mod)
    {
        var owner = mod.Code.GetType("ParticleLibrary.ParticleManager", true)!;
        var particle = mod.Code.GetType("ParticleLibrary.Particle", true)!;
        var method = owner.GetMethods(BindingFlags.Static | BindingFlags.Public).Single(m =>
            m.Name == "NewParticle" && !m.IsGenericMethod && m.ReturnType == particle &&
            m.GetParameters() is { Length: 15 } p && p[0].ParameterType == typeof(Vector2) &&
            p[2].ParameterType == particle && p[4].ParameterType == typeof(Vector2) && p[14].ParameterType == typeof(bool));
        var death = particle.GetField("DeathAction")!;
        var spawn = particle.GetField("SpawnAction")!;
        return new ILHook(method, il => {
            var c = new ILCursor(il);
            var original = c.Next!;
            c.EmitDelegate<Func<bool>>(static () => VisualNoiseBudgetSystem.Budgeting);
            c.Emit(OpCodes.Brfalse, original);
            c.Emit(OpCodes.Ldarg, il.Method.Parameters[14]);
            c.Emit(OpCodes.Brtrue, original);
            c.Emit(OpCodes.Ldarg_2);
            c.Emit(OpCodes.Brfalse, original);
            foreach (var callback in new[] { spawn, death }) {
                c.Emit(OpCodes.Ldarg_2);
                c.Emit(OpCodes.Ldfld, callback);
                c.Emit(OpCodes.Brtrue, original);
            }
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<Vector2, bool>>(VisualNoiseBudgetSystem.AllowVisual);
            c.Emit(OpCodes.Brtrue, original);
            // Same result as the library's own non-important particle limit.
            c.Emit(OpCodes.Ldnull);
            c.Emit(OpCodes.Ret);
        }).Dispose;
    }

    private static Action Hook(Mod mod, string owner, string methodName, bool instance)
    {
        var type = mod.Code.GetType(owner, true)!;
        var method = type.GetMethod(methodName, BindingFlags.Public | (instance ? BindingFlags.Instance : BindingFlags.Static))
            ?? throw new MissingMethodException(owner, methodName);
        var particle = instance ? type : method.GetParameters()[0].ParameterType;
        var position = particle.GetField("Position");
        if (position?.FieldType != typeof(Vector2) || method.ReturnType != (instance ? particle : typeof(void)))
            throw new NotSupportedException(method.ToString());
        var important = particle.GetProperty("Important")?.GetMethod;
        var hook = new ILHook(method, il => {
            var c = new ILCursor(il);
            var original = c.Next!;
            c.EmitDelegate<Func<bool>>(() => VisualNoiseBudgetSystem.Budgeting);
            c.Emit(OpCodes.Brfalse, original);
            if (important?.ReturnType == typeof(bool)) {
                c.Emit(OpCodes.Ldarg_0);
                c.Emit(OpCodes.Callvirt, important);
                c.Emit(OpCodes.Brtrue, original);
            }
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldfld, position);
            c.EmitDelegate<Func<Vector2, bool>>(VisualNoiseBudgetSystem.AllowVisual);
            c.Emit(OpCodes.Brtrue, original);
            if (instance) c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ret);
        });
        return hook.Dispose;
    }
}
