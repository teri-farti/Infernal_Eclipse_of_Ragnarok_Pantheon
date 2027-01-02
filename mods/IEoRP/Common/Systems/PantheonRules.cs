using System.Reflection;
using System.Linq.Expressions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoRP.Common.Systems;

[JITWhenModsEnabled("CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
internal static class PantheonRules
{
    private const BindingFlags Methods = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    // Bind once. Never use reflection or alter world flags inside an NPC/shot update.
    private sealed class Flag
    {
        private readonly Func<bool> read;
        private readonly Action<bool> write;
        internal Flag(Type owner, string name)
        {
            if (owner.GetProperty(name, Methods) is { } property) {
                read = property.GetMethod!.CreateDelegate<Func<bool>>();
                write = property.SetMethod!.CreateDelegate<Action<bool>>();
            }
            else {
                var field = Expression.Field(null, owner.GetField(name, Methods)!);
                var value = Expression.Parameter(typeof(bool));
                read = Expression.Lambda<Func<bool>>(field).Compile();
                write = Expression.Lambda<Action<bool>>(Expression.Assign(field, value), value).Compile();
            }
        }
        internal bool Value { get => read(); set { if (read() != value) write(value); } }
    }

    private static Flag eternity = null!, maso = null!, vanilla = null!, revenge = null!, death = null!,
        infernum = null!, ragnarok = null!, lastInfernum = null!, calVanilla = null!;

    internal static bool Infernum { get => infernum.Value; set => infernum.Value = value; }
    internal static bool Complete => eternity.Value && maso.Value && vanilla.Value && revenge.Value &&
        death.Value && Infernum && ragnarok.Value && !calVanilla.Value;

    internal static void ReleaseVanilla() => calVanilla.Value = true;

    // Called only during generation, without invoking the in-game network setters.
    internal static void SelectStandalone(bool master)
    {
        eternity.Value = maso.Value = revenge.Value = death.Value = false;
        calVanilla.Value = true;
        lastInfernum.Value = Infernum = true;
        ragnarok.Value = master;
    }

    internal static void Apply(bool enabled)
    {
        eternity.Value = maso.Value = revenge.Value = death.Value = enabled;
        lastInfernum.Value = ragnarok.Value = Infernum = enabled;
        if (enabled) vanilla.Value = true;
        calVanilla.Value = !enabled;
    }

    private static Type Find(string mod, string path) =>
        ModLoader.GetMod(mod).Code.GetType(mod + "." + path, true)!;

    internal static void Install(List<IDisposable> hooks)
    {
        var fargo = Find("FargowiltasSouls", "Core.ModeHandler");
        var save = Find("FargowiltasCrossmod", "Core.Calamity.Systems.CalDLCWorldSavingSystem");
        var update = Find("FargowiltasCrossmod", "Core.Calamity.Systems.CalDLCWorldUpdatingSystem");
        var api = Find("InfernalEclipseAPI", "Core.World.InfernalWorld");
        var manager = Find("InfernumMode", "Core.GlobalInstances.Systems.DifficultyManagementSystem");
        var world = Find("InfernumMode", "Core.GlobalInstances.Systems.WorldSaveSystem");
        eternity = new(fargo, "EternityMode");
        maso = new(fargo, "MasochistMode");
        vanilla = new(fargo, "EternityVanillaBehaviour");
        revenge = new(save, "EternityRev");
        death = new(save, "MasoDeath");
        infernum = new(world, "InfernumModeEnabled");
        lastInfernum = new(update, "InfernumStateLastFrame");
        ragnarok = new(api, "RagnarokModeEnabled");
        calVanilla = new(Find("CalamityMod", "NPCs.CalamityVanillaAIOverrideNPC"), "Enabled");

        // These checks enforce mutually exclusive modes upstream. Leave the rest of each
        // update (world events, Deviantt spawning, subworld handling) intact.
        Gate(api, "PreUpdateWorld", "get_ThereIsNoReasonDisableThis", false);
        Gate(manager, "PreUpdateWorld", "get_DisableDifficultyModes", false);
        Gate(manager, "PreUpdateWorld", "get_EmodeIsActive", false);
        Gate(update, "PreUpdateWorld", "EternityPriorityOverRev", true);
        // Keep Fargo's Calamity crossmod NPC controllers out of Ragnarok encounters.
        Gate(save, "get_E_EternityRev", "get_EternityRev", false);
        Gate(save, "get_R_EternityRev", "get_EternityRev", false);

        void Gate(Type owner, string method, string read, bool forced)
        {
            hooks.Add(new ILHook(owner.GetMethod(method, Methods)!, il => {
                var cursor = new ILCursor(il);
                int hits = 0;
                while (cursor.TryGotoNext(MoveType.After, i => i.Operand is MethodReference m && m.Name == read ||
                    i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference field && field.Name == read)) {
                    cursor.EmitDelegate<Func<bool, bool>>(original => PantheonWorld.Active ? forced : original);
                    hits++;
                }
                if (hits == 0) throw new InvalidProgramException($"{owner.Name}.{method} no longer reads {read}");
            }));
        }

        // Patch the checks at their use sites, including the native AI/frame detours.
        // A shared flag around PreAI breaks nested spawns and simultaneous encounters.
        Route(Find("InfernumMode", "Core.GlobalInstances.GlobalNPCOverrides"));
        Route(Find("InfernumMode", "Core.GlobalInstances.GlobalProjectileOverrides"));
        Route(Find("InfernumMode", "Core.ILEditingStuff.OverrideSystemHooks"));
        var overrides = ModLoader.GetMod("InfernalEclipseAPI");
        foreach (var type in overrides.GetContent<GlobalNPC>().Select(n => n.GetType())
            .Concat(overrides.GetContent<GlobalProjectile>().Select(p => p.GetType())).Distinct())
            if (type.Namespace?.StartsWith("InfernalEclipseAPI.Content.DifficultyOverrides.Vanilla", StringComparison.Ordinal) == true)
                Route(type);

        void Route(Type owner)
        {
            foreach (var method in owner.GetMethods(Methods)) {
                if (method.IsAbstract || method.ContainsGenericParameters || method.Name is "SendExtraAI" or "ReceiveExtraAI" or "ModifyNPCLoot") continue;
                var entity = method.GetParameters().FirstOrDefault(p => p.ParameterType == typeof(NPC) || p.ParameterType == typeof(Projectile));
                if (entity == null) continue;
                bool routed = false;
                var hook = new ILHook(method, il => {
                    var c = new ILCursor(il);
                    while (c.TryGotoNext(MoveType.After, i =>
                        i.Operand is MethodReference { Name: "get_CanUseCustomAIs" or "get_InfernumModeEnabled" } ||
                        i.OpCode == OpCodes.Ldsfld && i.Operand is FieldReference { Name: "RagnarokModeEnabled" })) {
                        routed = true;
                        c.EmitLdarg(entity.Position + (method.IsStatic ? 0 : 1));
                        if (entity.ParameterType == typeof(NPC)) c.EmitDelegate<Func<bool, NPC, bool>>(UseRagnarok);
                        else c.EmitDelegate<Func<bool, Projectile, bool>>(UseRagnarokShot);
                    }
                });
                if (routed) hooks.Add(hook);
                else hook.Dispose();
            }
        }
    }

    internal static bool UseRagnarok(bool enabled, NPC npc) =>
        enabled && (!PantheonWorld.Active || (npc.type >= NPCID.Count && !Fargo(npc.ModNPC?.Mod.Name)));

    private static bool UseRagnarokShot(bool enabled, Projectile projectile) =>
        enabled && (!PantheonWorld.Active || (projectile.type >= ProjectileID.Count && !Fargo(projectile.ModProjectile?.Mod.Name)));

    private static bool Fargo(string? mod) => mod is "Fargowiltas" or "FargowiltasSouls" or "FargowiltasCrossmod" or "FargosSoulsModDLCRecreated";
}
