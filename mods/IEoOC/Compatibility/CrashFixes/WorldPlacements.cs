using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria.DataStructures;

namespace IEoOC.Compatibility.CrashFixes;

internal static class WorldPlacements
{
    internal static void Install()
    {
        if (ModLoader.TryGetMod("Redemption", out var red) && red.Version == new Version(0, 8, 0, 5080)) {
            if (ModLoader.TryGetMod("RagnarokOfRedemptionAPI", out var bridge)) {
                // This system replaces the entire vanilla Redemption pass. Only patch its final
                // origin, shared by the sea and fallback branches, before WorldUtils.Gen.
                SafeDetourManager.Add("WorldGen/RagnarokLab", () => {
                    if (bridge.Version != new Version(0, 3)) throw new NotSupportedException(bridge.Version.ToString());
                    var method = bridge.Code.GetType("RagnarokOfRedemptionAPI.Content.WorldGeneration.LabUnderSunkenSea", true)!
                        .GetMethod("PlaceLab", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    var field = red.Code.GetType("Redemption.WorldGeneration.RedeGen", true)!.GetField("LabPoint")!;
                    if (field.FieldType != typeof(Point16) || !field.IsStatic) throw new MissingFieldException("LabPoint");
                    return new ILHook(method, il => {
                        var c = new ILCursor(il);
                        int index = -1;
                        if (!c.TryGotoNext(i => i.MatchLdloc(out index), i => i.MatchLdcI4(289), i => i.MatchLdcI4(217)) ||
                            index < 0 || il.Body.Variables[index].VariableType.FullName != typeof(Point).FullName ||
                            !il.Body.Instructions.Any(i => i.MatchLdstr("LabVector")))
                            throw new InvalidProgramException("Unknown Ragnarok lab origin");
                        c.Index++;
                        c.EmitDelegate<Func<Point, Point>>(p => {
                            var r = WorldAuditSystem.Plan("lab", new(p.X, p.Y, 289, 217),
                                (int)Main.rockLayer, Main.maxTilesY - 220, null);
                            // 0.3 tries to assign the obsolete LabVector through reflection.
                            field.SetValue(null, new Point16(r.X, r.Y));
                            return r.Location;
                        });
                        c.Emit(OpCodes.Dup);
                        c.Emit(OpCodes.Stloc, il.Body.Variables[index]);
                    }).Dispose;
                });
            }
            else {
                SafeDetourManager.Add("WorldGen/RedemptionLab", () => {
                    var method = red.Code.GetType("Redemption.WorldGeneration.RedeGen+<>c", true)!
                        .GetMethod("<ModifyWorldGenTasks>b__32_13", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    return new ILHook(method, il => {
                        // Rewrite the single origin before liquid clearing, LabPoint and both Place calls.
                        var c = new ILCursor(il);
                        if (!c.TryGotoNext(MoveType.After, i => i.MatchCall<Point16>(".ctor")) ||
                            !il.Body.Instructions.Any(i => i.MatchLdcI4(289)) || !il.Body.Instructions.Any(i => i.MatchLdcI4(217)) ||
                            !il.Body.Instructions.Any(i => i.MatchStsfld("Redemption.WorldGeneration.RedeGen", "LabPoint")))
                            throw new InvalidProgramException("Unknown lab placement");
                        var origin = il.Body.Variables.Single(v => v.VariableType.FullName == typeof(Point16).FullName);
                        c.Emit(OpCodes.Ldloc, origin);
                        c.EmitDelegate<Func<Point16, Point16>>(p => {
                            var r = WorldAuditSystem.Plan("lab", new(p.X, p.Y, 289, 217), (int)Main.rockLayer,
                                Main.UnderworldLayer, null);
                            return new Point16(r.X, r.Y);
                        });
                        c.Emit(OpCodes.Stloc, origin);
                    }).Dispose;
                });
            }
        }

        if (!ModLoader.TryGetMod("InfernumMode", out var infernum) || infernum.Version != new Version(2, 0, 1, 35) ||
            !ModLoader.TryGetMod("CalamityMod", out var cal) || cal.Version != new Version(2, 2, 4)) return;
        SafeDetourManager.Add("WorldGen/BlossomGarden", () => {
            var type = infernum.Code.GetType("InfernumMode.Content.WorldGeneration.BlossomGarden", true)!;
            var jungle = type.GetMethod("CheckJungle")!.CreateDelegate<Func<Point, bool>>();
            var size = cal.Code.GetType("CalamityMod.Schematics.SchematicManager", true)!
                .GetMethod("GetSchematicArea")!.CreateDelegate<Func<string, Vector2?>>();
            return new ILHook(type.GetMethod("Generate")!, il => {
                var c = new ILCursor(il);
                int local = -1;
                if (!c.TryGotoNext(i => i.MatchLdloc(out local),
                        i => i.MatchCall("InfernumMode.Core.GlobalInstances.Systems.WorldSaveSystem", "set_BlossomGardenCenter")) ||
                    local < 0 || !il.Body.Instructions.Skip(c.Index).Any(i => i.MatchLdstr("BlossomGarden")))
                    throw new InvalidProgramException("Unknown garden origin");
                c.Index++;
                c.EmitDelegate<Func<Point, Point>>(p => {
                    if (size("BlossomGarden") is not Vector2 dimensions) return p;
                    int w = (int)dimensions.X, h = (int)dimensions.Y;
                    var r = WorldAuditSystem.Plan("blossom", new(p.X - w / 2, p.Y - h / 2, w, h),
                        (int)Main.worldSurface + 150, Main.UnderworldLayer,
                        a => jungle(new(a.Left, a.Top)) && jungle(new(a.Right, a.Top)) &&
                            jungle(new(a.Left, a.Bottom)) && jungle(new(a.Right, a.Bottom)) &&
                            jungle(new(a.Center.X, a.Top)) && jungle(new(a.Center.X, a.Bottom)));
                    return r.Center;
                });
                c.Emit(OpCodes.Dup);
                c.Emit(OpCodes.Stloc, il.Body.Variables[local]);
            }).Dispose;
        });
    }
}
