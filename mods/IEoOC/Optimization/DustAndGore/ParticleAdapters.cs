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
