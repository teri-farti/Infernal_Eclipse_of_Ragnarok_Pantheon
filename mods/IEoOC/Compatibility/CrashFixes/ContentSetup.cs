using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Compatibility.CrashFixes;

// Install before the affected Load/PostSetupContent callbacks. Only adapt the known call shapes.
internal static class ContentSetup
{
    internal static void Install()
    {
        if (ModLoader.TryGetMod("ImproveGame", out var improve) && improve.Version == new Version(1, 8, 3))
            SafeDetourManager.Add("MaterialSetup", () => {
                var setup = improve.Code.GetType("ImproveGame.Content.Functions.Construction.MaterialCore", true)!
                    .GetMethod("PostSetupContent")!;
                // Item.SetDefaults touches other mods' registries. Finish indexing on the
                // loader thread before tML advances into recipe setup or unloads content.
                return new ILHook(setup, il => {
                    var c = new ILCursor(il);
                    c.GotoNext(i => i.MatchNewobj<System.Threading.Thread>(),
                        i => i.MatchCallvirt<System.Threading.Thread>(nameof(System.Threading.Thread.Start)));
                    c.MoveAfterLabels();
                    c.RemoveRange(2);
                    c.Emit(OpCodes.Callvirt, typeof(System.Threading.ThreadStart).GetMethod("Invoke")!);
                }).Dispose;
            });

        if (Main.dedServ && ModLoader.TryGetMod("FixedAchievements", out var achievements) &&
            achievements.Version == new Version(1, 5, 2))
            SafeDetourManager.Add("Server/SteamStats", () => {
                var store = achievements.GetType().GetMethod("TryStoreStats", Type.EmptyTypes);
                if (store == null || store.ReturnType != typeof(void)) throw new MissingMethodException("TryStoreStats");
                // The Steam user stats API is a client service.
                return new ILHook(store, il => new ILCursor(il).Emit(OpCodes.Ret)).Dispose;
            });

        if (Main.dedServ && ModLoader.TryGetMod("InfernumMode", out var infernum) &&
            infernum.Version == new Version(2, 0, 1, 35))
            SafeDetourManager.Add("Server/InfernumHeadTexture", () => {
                var call = infernum.GetType().GetMethod(nameof(Mod.Call), [typeof(object[])])!;
                if (call.DeclaringType != infernum.GetType()) throw new MissingMethodException("Infernum.Call");
                return new ILHook(call, il => {
                    var c = new ILCursor(il);
                    var original = c.Next!;
                    c.Emit(OpCodes.Ldarg_1);
                    // A Texture2D request has no Value on a dedicated server. Skip only this
                    // invalid visual registration. Intro objects are still needed by other mods.
                    c.EmitDelegate<Func<object[], bool>>(args => args is ["RegisterBossBarPhaseInfo", int, _, null]);
                    c.Emit(OpCodes.Brfalse, original);
                    c.Emit(OpCodes.Ldnull);
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });

        if (ModLoader.TryGetMod("ModOfRedemptionElementalDamageCrossMod", out var redemption) &&
            redemption.Version == new Version(1, 1, 1) && ModLoader.TryGetMod("CalamityBardHealer", out var bard))
            SafeDetourManager.Add("ElementalArmor", () => {
                var type = redemption.Code.GetType(redemption.Name +
                    ".Content.CalamityAddons.CalamityBardHealer.ArmorElementsCalamityBardHealer", true)!;
                var find = type.GetMethod("GetItemType", BindingFlags.Static | BindingFlags.NonPublic, [typeof(string)])!;
                return new Hook(find, (Func<Func<string, int>, string, int>)((orig, name) => {
                    if (bard.TryFind<ModItem>(name, out var item)) return item.Type;
                    string owner = name.StartsWith("Intergelactic", StringComparison.Ordinal) ? "CatalystMod" : "CalamityMod";
                    if (ModLoader.TryGetMod(owner, out var mod) && mod.TryFind<ModItem>(name, out item)) return item.Type;
                    DiagnosticsLogger.Write("Optional armor unavailable: " + name);
                    return -1;
                })).Dispose;
            });

        if (ModLoader.TryGetMod("SOTS", out var sots) && sots.Version == new Version(0, 25, 1, 9) &&
            (ModLoader.HasMod("InfernalEclipseAPI") || ModLoader.HasMod("RagnarokOfRedemptionAPI"))) {
            // Call creates a new array without the command before each parser. Adapt that copy only.
            const string prefix = "SOTS.Items.Furniture.Functional.";
            SafeDetourManager.Add("SotsHerb", () => {
                var parse = sots.Code.GetType(prefix + "HydroponicsHerbSystem", true)!
                    .GetMethod("ParseNewHerb", BindingFlags.Static | BindingFlags.NonPublic, [typeof(object[])])!;
                return new ILHook(parse, il => {
                    var c = new ILCursor(il);
                    c.Emit(OpCodes.Ldarg_0);
                    c.EmitDelegate<Action<object[]>>(args => {
                        if (args is [int, int, int, short dust, float, float, float]) args[3] = (int)dust;
                    });
                }).Dispose;
            });
            SafeDetourManager.Add("SotsOre", () => {
                var ore = sots.Code.GetType(prefix + "MineralariumTE+OreType", true)!;
                var parse = ore.GetMethod("ParseNewOre", BindingFlags.Static | BindingFlags.Public, [typeof(object[])])!;
                var condition = ore.GetNestedType("SpawnCondition", BindingFlags.Public | BindingFlags.NonPublic)!;
                if (condition.GetMethod("Invoke", Type.EmptyTypes)?.ReturnType != typeof(bool))
                    throw new MissingMethodException("SpawnCondition.Invoke");
                return new ILHook(parse, il => {
                    var c = new ILCursor(il);
                    c.Emit(OpCodes.Ldarg_0);
                    c.EmitDelegate<Action<object[]>>(args => {
                        // Retain the live progression predicate when converting to the SOTS delegate.
                        if (args is [int, int, float weight, Func<bool> enabled]) {
                            args[2] = (double)weight;
                            args[3] = Delegate.CreateDelegate(condition, enabled, nameof(Func<bool>.Invoke));
                        }
                    });
                }).Dispose;
            });
        }

        if (ModLoader.TryGetMod("CalamityMod", out var calamity) && calamity.Version == new Version(2, 2, 4)) {
            if (ModLoader.TryGetMod("Fargowiltas", out var fargo) && fargo.Version == new Version(3, 4, 0, 3))
                SafeDetourManager.Add("FargoStats", () => {
                    var method = calamity.Code.GetType("CalamityMod.WeakReferenceSupport", true)!
                        .GetMethod("FargosSupport", BindingFlags.NonPublic | BindingFlags.Static)!;
                    return new ILHook(method, il => {
                        var c = new ILCursor(il);
                        foreach (var key in new[] { "RogueDamage", "RogueCritical" }) {
                            c.GotoNext(i => i.MatchLdstr("AddStat"));
                            c.GotoNext(i => i.MatchCallvirt<Mod>(nameof(Mod.Call)));
                            c.Remove();
                            c.EmitDelegate<Func<Mod, object[], object?>>((target, args) => {
                                if (target != fargo || args is not ["AddStat", int, Func<string> text])
                                    return target.Call(args);
                                // Fargo 3.4 separates category, stat name, value provider and formatted text.
                                return target.Call("AddStat", "Combat", key, (Func<object>)(() => text()),
                                    text, calamity.Name, -1f);
                            });
                        }
                    }).Dispose;
                });
            if (ModLoader.TryGetMod("FargowiltasCrossmod", out var cross) && cross.Version == new Version(1, 3))
                SafeDetourManager.Add("FargoSeafood", () => {
                    var method = cross.Code.GetType("FargowiltasCrossmod.Core.Calamity.Systems.CalDLCCompatibilityMisc", true)!
                        .GetMethod("PostSetupContent")!;
                    return new ILHook(method, il => {
                        var c = new ILCursor(il);
                        c.GotoNext(i => i.MatchLdstr("SeaFood"));
                        c.Next!.Operand = "Seafood";
                    }).Dispose;
                });
        }
    }
}
