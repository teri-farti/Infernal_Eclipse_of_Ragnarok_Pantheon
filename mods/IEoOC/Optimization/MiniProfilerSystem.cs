using System.Diagnostics;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Optimization;

internal static class MiniProfilerSystem
{
    private sealed class Sample(string name)
    {
        internal readonly string Name = name;
        internal long Update, Draw;
        internal double AvgUpdate, AvgDraw;
        internal int Projectiles;
    }

    private static readonly Dictionary<Mod, Sample> Samples = new();
    private static readonly Stack<IDisposable> Hooks = new();
    private static readonly FrameMetrics Metrics = new();
    private static readonly Sample?[] leaders = new Sample[5];
    internal static bool Active => Hooks.Count != 0;
    private static int frames;
    private static long last;
    private static uint lastTick;

    internal static void Start()
    {
        if (Active || Main.dedServ) return;
        try {
            foreach (var m in ModLoader.Mods) Samples[m] = new(m.Name);
            var assembly = typeof(Mod).Assembly;
            foreach (var loader in new[] { typeof(NPCLoader), typeof(ProjectileLoader), typeof(ItemLoader),
                assembly.GetType("Terraria.ModLoader.PlayerLoader", true)!,
                assembly.GetType("Terraria.ModLoader.SystemLoader", true)! }) {
                foreach (var method in loader.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)) {
                    if (method.ContainsGenericParameters || method.GetMethodBody() == null ||
                        !(method.Name.Contains("Update") || method.Name.Contains("Draw") ||
                        method.Name is "AI" or "PreAI" or "PostAI" or "ResetEffects" or "ModifyInterfaceLayers" or
                            "ModifyWeaponDamage" or "ModifyTooltips" or "FrameEffects" or "HoldItem")) continue;
                    bool draw = method.Name.Contains("Draw") || method.Name == "ModifyInterfaceLayers";
                    Hooks.Push(new ILHook(method, il => Instrument(il, draw)));
                }
            }
            MiniProfilerHUD.Attach(Hooks);
            Main.OnPostDraw += FinishFrame;
        }
        catch (Exception ex) { Stop(); DiagnosticsLogger.Write("Profiler: " + ex); }
    }

    // Instrument the actual virtual dispatch. A GlobalProjectile attached to someone
    // else's projectile is charged to its own mod, including calls on vanilla entities.
    private static void Instrument(ILContext il, bool draw)
    {
        var c = new ILCursor(il);
        var start = new VariableDefinition(il.Import(typeof(long)));
        var receiver = new VariableDefinition(il.Import(typeof(ModType)));
        il.Body.Variables.Add(start);
        il.Body.Variables.Add(receiver);
        while (c.TryGotoNext(i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference m &&
            m.DeclaringType.Namespace == "Terraria.ModLoader" &&
            m.DeclaringType.Name is "ModNPC" or "ModProjectile" or "GlobalNPC" or "GlobalProjectile" or
                "ModSystem" or "ModPlayer" or "GlobalItem" or "ModItem" &&
            !m.Name.StartsWith("get_", StringComparison.Ordinal) && !m.ContainsGenericParameter)) {
            var call = (MethodReference)c.Next!.Operand;
            // Keep ref parameters and return values intact on the evaluation stack.
            var args = new VariableDefinition[call.Parameters.Count];
            c.MoveAfterLabels();
            for (int i = args.Length - 1; i >= 0; i--) {
                args[i] = new VariableDefinition(call.Parameters[i].ParameterType);
                il.Body.Variables.Add(args[i]);
                c.Emit(OpCodes.Stloc, args[i]);
            }
            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Stloc, receiver);
            foreach (var arg in args) c.Emit(OpCodes.Ldloc, arg);
            c.EmitDelegate<Func<long>>(Stopwatch.GetTimestamp);
            c.Emit(OpCodes.Stloc, start);
            c.Index++;
            c.Emit(OpCodes.Ldloc, start);
            c.Emit(OpCodes.Ldloc, receiver);
            c.EmitDelegate<Action<long, ModType>>(draw ? EndDraw : EndUpdate);
        }
    }

    private static void EndDraw(long at, ModType instance)
    {
        long dt = Stopwatch.GetTimestamp() - at;
        if (instance.Mod is { } mod && Samples.TryGetValue(mod, out var s)) s.Draw += dt;
    }

    private static void EndUpdate(long at, ModType instance)
    {
        long dt = Stopwatch.GetTimestamp() - at;
        if (instance.Mod is { } mod && Samples.TryGetValue(mod, out var s)) s.Update += dt;
    }

    private static void FinishFrame(GameTime time)
    {
        if (Main.gameMenu || !Main.hasFocus || Main.gamePaused) { last = 0; return; }
        long now = Stopwatch.GetTimestamp();
        if (last == 0) {
            Metrics.Reset(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            last = now;
            lastTick = Main.GameUpdateCount;
            frames = 0;
            foreach (var s in Samples.Values) s.Draw = s.Update = 0;
            return;
        }
        double ms = (now - last) * (1000d / Stopwatch.Frequency);
        last = now;
        frames++;
        if (!Metrics.Add(ms)) return;
        Metrics.SampleGc(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        uint ticks = unchecked(Main.GameUpdateCount - lastTick);
        lastTick = Main.GameUpdateCount;
        foreach (var s in Samples.Values) {
            s.AvgDraw = s.Draw * (1000d / Stopwatch.Frequency) / frames;
            s.AvgUpdate = s.Update * (1000d / Stopwatch.Frequency) / Math.Max(1u, ticks);
            s.Draw = s.Update = s.Projectiles = 0;
        }
        frames = MiniProfilerHUD.Count = 0;
        foreach (var p in Main.ActiveProjectiles) {
            MiniProfilerHUD.Count++;
            if (p.ModProjectile is { } mp && Samples.TryGetValue(mp.Mod, out var s)) s.Projectiles++;
        }
        Rank(MiniProfilerHUD.Top, 0);
        Rank(MiniProfilerHUD.Update, 1);
        Rank(MiniProfilerHUD.DrawRows, 2);
        MiniProfilerHUD.SetMetrics(Metrics);
        MiniProfilerHUD.Refresh();
    }

    private static void Rank((string Mod, double UpdateMs, double DrawMs, int Projectiles)[] rows, int mode)
    {
        double Cost(Sample s) => mode == 1 ? s.AvgUpdate : mode == 2 ? s.AvgDraw : s.AvgUpdate + s.AvgDraw;
        Array.Clear(leaders);
        foreach (var s in Samples.Values) {
            int i = 0;
            while (i < leaders.Length && leaders[i] is { } other && Cost(other) >= Cost(s)) i++;
            if (i == leaders.Length) continue;
            for (int j = leaders.Length - 1; j > i; j--) leaders[j] = leaders[j - 1];
            leaders[i] = s;
        }
        for (int i = 0; i < rows.Length; i++)
            rows[i] = leaders[i] is { } s ? (s.Name, s.AvgUpdate, s.AvgDraw, s.Projectiles) : ("—", 0, 0, 0);
    }

    internal static void Stop()
    {
        Main.OnPostDraw -= FinishFrame;
        while (Hooks.TryPop(out var hook)) {
            try { hook.Dispose(); }
            catch (Exception ex) { DiagnosticsLogger.Write("Profiler detach: " + ex); }
        }
        Samples.Clear();
        Array.Clear(leaders);
        MiniProfilerHUD.Clear();
        last = frames = 0;
    }
}
