using System.Diagnostics;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using IEoOC.Diagnostics;

namespace IEoOC.Optimization;

internal static class MiniProfilerSystem
{
    private sealed class Sample
    {
        internal long Update, Draw;
        internal double AvgUpdate, AvgDraw;
        internal int Projectiles;
    }

    private static readonly Dictionary<string, Sample> Samples = new();
    private static readonly Stack<IDisposable> Hooks = new();
    internal static bool Active => Hooks.Count != 0;
    private static int frames;

    internal static void Start()
    {
        if (Active || Main.dedServ) return;
        try {
            foreach (var m in ModLoader.Mods) Samples[m.Name] = new();
            foreach (var loader in new[] { typeof(NPCLoader), typeof(ProjectileLoader) })
                foreach (var method in loader.GetMethods(BindingFlags.Static | BindingFlags.Public)
                    .Where(m => m.Name is "AI" or "PreAI" or "PostAI" or "PreDraw" or "PostDraw"))
                    Attach(method, null);
            // Instrument only actual overrides. No permanent Update, Draw or stopwatch callbacks.
            var seen = new HashSet<MethodInfo>();
            foreach (var system in ModContent.GetContent<ModSystem>()) {
                foreach (var method in system.GetType().GetMethods()) {
                    if (!method.IsVirtual || method.DeclaringType == typeof(ModSystem) ||
                        method.GetBaseDefinition().DeclaringType != typeof(ModSystem) ||
                        !(method.Name.Contains("Update") || method.Name.Contains("Draw")) || !seen.Add(method)) continue;
                    Attach(method, system.Mod.Name);
                }
            }
            Main.OnPostDraw += FinishFrame;
            MiniProfilerHUD.Attach(Hooks);
        }
        catch (Exception ex) { Stop(); DiagnosticsLogger.Write("Profiler: " + ex); }
    }

    private static void Attach(MethodInfo method, string? system)
    {
        bool draw = method.Name.Contains("Draw");
        Hooks.Push(new ILHook(method, il => {
            var c = new ILCursor(il);
            var start = new VariableDefinition(il.Import(typeof(long)));
            il.Body.Variables.Add(start);
            c.EmitDelegate<Func<long>>(Stopwatch.GetTimestamp);
            c.Emit(OpCodes.Stloc, start);
            while (c.TryGotoNext(MoveType.Before, i => i.OpCode == OpCodes.Ret)) {
                c.MoveAfterLabels();
                c.Emit(OpCodes.Ldloc, start);
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Action<long, object>>((at, entity) => {
                    var name = system ?? (entity as NPC)?.ModNPC?.Mod.Name ?? (entity as Projectile)?.ModProjectile?.Mod.Name;
                    if (name == null || !Samples.TryGetValue(name, out var sample)) return;
                    long elapsed = Stopwatch.GetTimestamp() - at;
                    if (draw) sample.Draw += elapsed;
                    else sample.Update += elapsed;
                });
                c.Index++;
            }
        }));
    }

    private static void FinishFrame(GameTime time)
    {
        if (Main.gameMenu || ++frames < 30) return;
        foreach (var s in Samples.Values) {
            double factor = 1000d / Stopwatch.Frequency / frames;
            s.AvgDraw = .6 * s.AvgDraw + .4 * s.Draw * factor;
            s.AvgUpdate = .6 * s.AvgUpdate + .4 * s.Update * factor;
            s.Draw = s.Update = s.Projectiles = 0;
        }
        frames = 0;
        MiniProfilerHUD.Count = 0;
        foreach (var p in Main.ActiveProjectiles) {
            MiniProfilerHUD.Count++;
            if (p.ModProjectile is { } mp && Samples.TryGetValue(mp.Mod.Name, out var s)) s.Projectiles++;
        }
        MiniProfilerHUD.Top = Samples.OrderByDescending(row => row.Value.AvgDraw + row.Value.AvgUpdate)
            .Take(5).Select(row => (row.Key, row.Value.AvgUpdate, row.Value.AvgDraw, row.Value.Projectiles)).ToArray();
        MiniProfilerHUD.Refresh();
    }

    internal static void Stop()
    {
        Main.OnPostDraw -= FinishFrame;
        while (Hooks.TryPop(out var hook)) {
            try { hook.Dispose(); }
            catch (Exception ex) { DiagnosticsLogger.Write("Profiler detach: " + ex); }
        }
        Samples.Clear();
        MiniProfilerHUD.Top = [];
        MiniProfilerHUD.Count = 0;
        MiniProfilerHUD.Clear();
        frames = 0;
    }
}
