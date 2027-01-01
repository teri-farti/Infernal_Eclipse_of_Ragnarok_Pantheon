using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria.DataStructures;
using Terraria.WorldBuilding;

namespace IEoOC.Compatibility.CrashFixes;

internal static class WorldPlacements
{
    internal static void Install()
    {
        if (ModLoader.TryGetMod("Redemption", out var red) && red.Version is { Major: 0, Minor: 8, Build: 0, Revision: 5090 or 5100 }) {
            SafeDetourManager.Add("WorldGen/GathicDecals", () => InstallGathic(red));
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

    private static Action InstallGathic(Mod red)
    {
        var type = red.Code.GetType("Redemption.WorldGeneration.RedeGen", true)!;
        var place = type.GetMethod("<ModifyWorldGenTasks>b__32_9", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var filter = new ILHook(place, il => {
            // The upstream snow test covers 30x30. Each of the two remaining
            // pieces extends the footprint by another 30 tiles to the right.
            int x = -1, y = -1;
            var c = new ILCursor(il);
            if (!c.TryGotoNext(i => i.OpCode == OpCodes.Blt || i.OpCode == OpCodes.Blt_S,
                    i => i.MatchLdloca(out _), i => i.MatchLdloc(out x), i => i.MatchConvR4(),
                    i => i.MatchLdloc(out y), i => i.MatchConvR4(), i => i.MatchCall<Vector2>(".ctor"),
                    i => i.MatchLdstr("WorldGeneration/IceDecalR")) ||
                x < 0 || y < 0 || c.Next!.Operand is not ILLabel retry ||
                !il.Body.Instructions.Any(i => i.MatchLdstr("WorldGeneration/IceDecalL")))
                throw new InvalidProgramException("Unknown ice decal retry loop");
            c.Index++;
            c.Emit(OpCodes.Ldloc, il.Body.Variables[x]);
            c.Emit(OpCodes.Ldloc, il.Body.Variables[y]);
            c.EmitDelegate<Func<int, int, bool>>(GathicSite);
            c.Emit(OpCodes.Brfalse, retry);
        });
        try {
            var order = new ILHook(type.GetMethod("ModifyWorldGenTasks")!, il => {
                var c = new ILCursor(il);
                if (!c.TryGotoNext(i => i.MatchLdstr("Icy Ancient Decal")) ||
                    !c.TryGotoNext(i => i.MatchRet()) || c.Next != il.Body.Instructions.Last())
                    throw new InvalidProgramException("Unknown ice decal registration");
                c.MoveAfterLabels();
                c.Emit(OpCodes.Ldarg_1);
                c.EmitDelegate<Action<List<GenPass>>>(tasks => {
                    if (!WorldProtectionConfig.Current.ProtectStructures) return;
                    int ice = tasks.FindIndex(p => p.Name == "Icy Ancient Decal");
                    int dungeon = tasks.FindIndex(p => p.Name == "Dungeon");
                    if (ice < 0 || ice >= dungeon) return;
                    // Keep the original pass object and weight. Place after the dungeon
                    // so the existing bounded retry loop can choose another ice patch.
                    var pass = tasks[ice];
                    tasks.RemoveAt(ice);
                    tasks.Insert(dungeon, pass);
                    DiagnosticsLogger.Write("PatchId=WorldGen/GathicDecals placed after Dungeon");
                });
            });
            return () => { order.Dispose(); filter.Dispose(); };
        }
        catch { filter.Dispose(); throw; }
    }

    private static bool GathicSite(int x, int y)
    {
        if (!WorldAuditSystem.Generating || !WorldProtectionConfig.Current.ProtectStructures) return true;
        var area = new Rectangle(x - 2, y - 2, 94, 34);
        if (!WorldAuditSystem.Map.Free(area, "gathic")) return false;
        for (int i = area.Left; i < area.Right; i++)
            for (int j = area.Top; j < area.Bottom; j++) {
                var tile = Main.tile[i, j];
                if (tile.HasTile && Main.tileDungeon[tile.TileType] || Main.wallDungeon[tile.WallType]) return false;
            }
        return !Main.chest.Any(chest => chest != null && area.Intersects(new Rectangle(chest.x, chest.y, 2, 2)));
    }
}
