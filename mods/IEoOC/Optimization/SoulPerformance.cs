using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Optimization;

// Works for modded accessory slots too. Cosmetic and inventory copies do not count.
public sealed class SoulFocusItem : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation) =>
        lateInstantiation && entity.ModItem?.FullName == "FargowiltasSouls/EternitySoul";

    public override void UpdateAccessory(Item item, Player player, bool hideVisual) =>
        player.GetModPlayer<SoulFocusPlayer>().Equipped = true;
}

public sealed class SoulFocusPlayer : ModPlayer
{
    internal bool Equipped;
    private ulong nextVolley, nextNotes;
    private uint spikeTick;
    private int spikesThisTick;

    internal bool AllowSpike(int head, int spike)
    {
        if (!Equipped || !NPC.AnyNPCs(head)) return true;
        if (spikeTick != Main.GameUpdateCount) {
            spikeTick = Main.GameUpdateCount;
            spikesThisTick = 0;
        }
        // Counts are refreshed on the next player update, so include this
        // tick's burst. Both hit and expiry can trigger this same accessory.
        if (Player.ownedProjectileCounts[spike] + spikesThisTick >= 24) return false;
        spikesThisTick++;
        return true;
    }

    public override void ResetEffects() => Equipped = false;

    internal bool AllowVolley(bool notes = false)
    {
        if (!Equipped) return true;
        ref ulong next = ref (notes ? ref nextNotes : ref nextVolley);
        if (Main.GameUpdateCount < next) return false;
        next = Main.GameUpdateCount + (notes ? 10UL : 4UL);
        return true;
    }
}

public sealed class SoulPerformance : ModSystem
{
    private const BindingFlags Methods = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public override void PostSetupContent()
    {
        if (SafeBootGuard.Safe) return;
        if (ModLoader.TryGetMod("FargosSoulsModDLCRecreated", out var oldDlc) &&
            oldDlc.Version == new Version(0, 50, 1) &&
            ModLoader.TryGetMod("CalamityMod", out var calamity) && calamity.Version == new Version(2, 2, 4)) {
            SafeDetourManager.Add("Compatibility/SoulImmunities", () => SoulImmunities(oldDlc, calamity));
            SafeDetourManager.Add("Compatibility/OmegaBlue", () => OmegaBlue(oldDlc));
        }
        if (ModLoader.TryGetMod("ThoriumMod", out var thorium) &&
            thorium.Version == new Version(1, 7, 3, 0) &&
            ModContent.TryFind<ModNPC>("CalamityMod/DevourerofGodsHead", out var head) &&
            ModContent.TryFind<ModNPC>("CalamityMod/DevourerofGodsBody", out var body) &&
            ModContent.TryFind<ModNPC>("CalamityMod/DevourerofGodsTail", out var tail)) {
            SafeDetourManager.Add("Perf/SoulFocus", () => SoulFocus(thorium, head.Type, body.Type, tail.Type));
            SafeDetourManager.Add("Perf/SoulNotes", () => SoulNotes(thorium, head.Type, body.Type, tail.Type));
        }

        if (ModLoader.TryGetMod("CalamityMod", out var cal) && cal.Version == new Version(2, 2, 4) &&
            ModContent.TryFind<ModNPC>("CalamityMod/DevourerofGodsHead", out var dog) &&
            cal.TryFind<ModProjectile>("JewelSpike", out var spike)) {
            foreach (string method in new[] { "ModifyHitNPC", "OnKill" })
                SafeDetourManager.Add("Perf/SoulSpikes/" + method, () => SoulSpikes(cal, method, dog.Type, spike.Type));
        }

        if (!Main.dedServ && ModLoader.TryGetMod("FargowiltasSouls", out var souls) &&
            souls.Version is { Major: 2, Minor: 0, Build: 0, Revision: 15 or 16 or 17 or 19 })
            SafeDetourManager.Add("Perf/SoulSkillIcons", () => SkillIcons(souls));

        if (!Main.dedServ && ModLoader.TryGetMod("InfernumMode", out var infernum) &&
            infernum.Version == new Version(2, 0, 1, 35))
            SafeDetourManager.Add("Perf/ShadowLookup", () => ShadowLookup(infernum));

        if (!Main.dedServ && ModLoader.TryGetMod("CalamityEntropy", out var entropy) &&
            (entropy.Version == new Version(4, 3) || entropy.Version == new Version(5, 0)))
            SafeDetourManager.Add("Perf/EntropyTrails", () => EntropyTrails(entropy));

        if (!Main.dedServ && ModLoader.TryGetMod("EbonianMod", out var ebonian) &&
            ebonian.Version == new Version(2, 0, 3))
            SafeDetourManager.Add("Perf/InactiveDust", () => InactiveDust(ebonian));
    }

    private static Action SoulFocus(Mod thorium, int head, int body, int tail)
    {
        // Each critical hit on a segment starts a three-shot volley with four
        // updates per shot. Share the trigger across this worm's segments only.
        var type = thorium.Code.GetType("ThoriumMod.ThoriumPlayer", true)!;
        var method = type.GetMethod("HandleInfernoLordsFocusOnHit", Methods)!;
        return new ILHook(method, il => {
            var c = new ILCursor(il);
            c.GotoNext(MoveType.After, i => i.Operand is FieldReference { Name: "Crit" },
                i => i.OpCode == OpCodes.Brfalse || i.OpCode == OpCodes.Brfalse_S);
            var exit = (ILLabel)c.Prev!.Operand;
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<ModPlayer, NPC, bool>>((owner, target) =>
                (target.type != head && target.type != body && target.type != tail) ||
                owner.Player.GetModPlayer<SoulFocusPlayer>().AllowVolley());
            c.Emit(OpCodes.Brfalse, exit);
        }).Dispose;
    }

    private static Action SoulNotes(Mod thorium, int head, int body, int tail)
    {
        // Preserve the two debuffs, the original projectile hit, and all later
        // accessory checks. Only the secondary volleys use the shared timer.
        var type = thorium.Code.GetType("ThoriumMod.Projectiles.Bard.BardProjectile", true)!;
        return new ILHook(type.GetMethod("OnHitNPC", Methods)!, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.Operand is FieldReference { Name: "accMixtape" });
            c.GotoNext(MoveType.After, i => i.MatchLdloc(8), i => i.OpCode == OpCodes.Beq);
            var exit = (ILLabel)c.Prev!.Operand;
            if (il.Body.Variables[0].VariableType.FullName != typeof(Player).FullName ||
                exit.Target?.Next?.Operand is not FieldReference { Name: "setJester" })
                throw new InvalidProgramException("Changed Thorium note volley");
            c.Emit(OpCodes.Ldloc_0);
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<Player, NPC, bool>>((player, target) =>
                (target.type != head && target.type != body && target.type != tail) ||
                player.GetModPlayer<SoulFocusPlayer>().AllowVolley(notes: true));
            c.Emit(OpCodes.Brfalse, exit);
        }).Dispose;
    }

    private static Action SoulSpikes(Mod mod, string method, int head, int spike)
    {
        // JewelSpike uses static immunity shared by all spikes. Hundreds at
        // one position compete for the same ten-tick hit window.
        var type = mod.Code.GetType("CalamityMod.Projectiles.CalamityGlobalProjectile", true)!;
        return new ILHook(type.GetMethod(method, Methods)!, il => {
            var c = new ILCursor(il);
            c.GotoNext(MoveType.After, i => i.Operand is FieldReference { Name: "JewelSpikeSpawned" },
                i => i.OpCode == OpCodes.Brtrue || i.OpCode == OpCodes.Brtrue_S);
            var exit = (ILLabel)c.Prev!.Operand;
            if (method == "OnKill")
                c.GotoNext(MoveType.After, i => i.Operand is FieldReference { Name: "CannotProc" },
                    i => i.Operand is ILLabel branch && branch.Target == exit.Target);
            if (il.Body.Variables[0].VariableType.FullName != typeof(Player).FullName || !c.Next!.MatchLdloc(0))
                throw new InvalidProgramException("Changed Calamity spike trigger");
            c.Emit(OpCodes.Ldloc_0);
            c.EmitDelegate<Func<Player, bool>>(player => player.GetModPlayer<SoulFocusPlayer>().AllowSpike(head, spike));
            c.Emit(OpCodes.Brfalse, exit);
        }).Dispose;
    }

    private static Action SkillIcons(Mod mod)
    {
        // The HUD constructs a default item for each visible icon, re-running
        // every GlobalItem.SetDefaults hook each frame. Keep private display
        // copies only. Never hand a mutable inventory item to the UI.
        var type = mod.Code.GetType("FargowiltasSouls.Content.UI.ActiveSkills.UIBaseActiveSkillBox", true)!;
        var icons = new Dictionary<int, Item>();
        return new ILHook(type.GetMethod("DrawItem", Methods)!, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.MatchLdcI4(1), i => i.MatchLdcI4(0),
                i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference ctor &&
                    ctor.DeclaringType.FullName == typeof(Item).FullName && ctor.Parameters.Count == 3);
            c.RemoveRange(3);
            c.EmitDelegate<Func<int, Item>>(id => {
                if (!icons.TryGetValue(id, out var item) || item.type != id || item.stack != 1 || item.prefix != 0)
                    icons[id] = item = new Item(id, 1, 0);
                return item;
            });
        }).Dispose;
    }

    private static Action ShadowLookup(Mod mod)
    {
        // The original helper walks every attached GlobalProjectile twice
        // per frame just to test for this one type. Preserve the actual draws.
        var type = mod.Code.GetType("InfernumMode.Common.Graphics.ScreenEffects.ShadowIllusionDrawSystem", true)!;
        var method = type.GetMethod("<DrawShadowProjectiles>g__hasInfernumGlobalProj|19_0",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var global = mod.GetContent<GlobalProjectile>().Single(g =>
            g.GetType().FullName == "InfernumMode.Core.GlobalInstances.GlobalProjectileOverrides");
        return new Hook(method, (Func<Projectile, bool>)(p => p.TryGetGlobalProjectile(global, out _))).Dispose;
    }

    private static Action EntropyTrails(Mod mod)
    {
        // Entropy 4.3 and 5.0 shift three lists on every extra update. Its own projectiles
        // can read them directly. For foreign shots the only readers are the
        // Lightning, vdtype and zypArrow render paths. Never skip the AI itself.
        var type = mod.Code.GetType("CalamityEntropy.Common.EGlobalProjectile", true)!;
        return new ILHook(type.GetMethod("PreAI", Methods)!, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.MatchLdarg(1), i => i.Operand is MethodReference { Name: "Entropy" },
                i => i.Operand is FieldReference { Name: "odp" });
            int start = c.Index;
            c.GotoNext(MoveType.After, i => i.Operand is FieldReference { Name: "odp2" },
                i => i.MatchLdcI4(0), i => i.Operand is MethodReference { Name: "RemoveAt" });
            var after = c.Next!;
            if (after.Next?.Next?.Operand is not FieldReference { Name: "Lightning" })
                throw new InvalidProgramException("Changed Entropy history");
            c.Index = start;
            var record = c.Next!;
            foreach (string field in new[] { "Lightning", "zypArrow" }) {
                c.Emit(OpCodes.Ldarg_0);
                c.Emit(OpCodes.Ldfld, type.GetField(field, Methods)!);
                c.Emit(OpCodes.Brtrue, record);
            }
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldfld, type.GetField("vdtype", Methods)!);
            c.Emit(OpCodes.Ldc_I4_0);
            c.Emit(OpCodes.Bge, record);
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<Projectile, bool>>(p => p.ModProjectile?.Mod == mod);
            c.Emit(OpCodes.Brfalse, after);
        }).Dispose;
    }

    private static Action InactiveDust(Mod mod)
    {
        // Seven DrawAll methods run for each of the 6000 dust slots. All
        // reject inactive particles, but BlurDust allocates before the check.
        var type = mod.Code.GetType("EbonianMod.Common.Detours.DrawDetours", true)!;
        var method = type.GetMethod("DrawAdditiveDusts", Methods | BindingFlags.Static)!;
        return new ILHook(method, il => {
            var c = new ILCursor(il);
            c.GotoNext(MoveType.After, i => i.OpCode == OpCodes.Ldelem_Ref, i => i.MatchStloc(3));
            int start = c.Index;
            for (int i = 0; i < 7; ++i)
                c.GotoNext(MoveType.After, x => x.MatchLdarg(0), x => x.MatchLdloc(3),
                    x => x.Operand is MethodReference { Name: "DrawAll" });
            c.GotoNext(i => i.MatchLdloc(2), i => i.MatchLdcI4(1), i => i.OpCode == OpCodes.Add);
            var next = c.Next!;
            c.Index = start;
            c.Emit(OpCodes.Ldloc_3);
            c.Emit(OpCodes.Ldfld, typeof(Dust).GetField(nameof(Dust.active))!);
            c.Emit(OpCodes.Brfalse, next);
        }).Dispose;
    }

    private static Action OmegaBlue(Mod dlc)
    {
        // Both branches already assign omegaBlueSet directly. Only the redundant
        // legacy call logs a warning every tick on Calamity 2.2.4.
        var type = dlc.Code.GetType("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.OmegaBlueEnchant", true)!;
        return new ILHook(type.GetMethod("UpdateAccessory", Methods)!, il => {
            var c = new ILCursor(il);
            int sites = 0;
            while (c.TryGotoNext(MoveType.After, i => i.OpCode == OpCodes.Stfld &&
                i.Operand is FieldReference { Name: "omegaBlueSet" })) {
                int from = c.Index;
                if (!c.TryGotoNext(i => i.MatchLdstr("SetSetBonus")) || c.Index != from + 5)
                    throw new InvalidProgramException("Changed Omega Blue setter");
                c.GotoNext(i => i.MatchLdstr("omegablue"));
                c.GotoNext(MoveType.After, i => i.Operand is MethodReference { Name: "Call" },
                    i => i.OpCode == OpCodes.Pop);
                int length = c.Index - from;
                if (length != 22) throw new InvalidProgramException($"Changed Omega Blue call ({length})");
                c.Index = from;
                c.RemoveRange(length);
                sites++;
            }
            if (sites != 2) throw new InvalidProgramException("Changed Omega Blue branches");
        }).Dispose;
    }

    private static Action SoulImmunities(Mod dlc, Mod calamity)
    {
        var type = dlc.Code.GetType("FargosSoulsModDLCRecreated.ShogunArmorPlayerNew", true)!;
        var method = type.GetMethod("PostUpdateMiscEffects", Methods)!;
        return new ILHook(method, il => {
            var c = new ILCursor(il);
            // The DLC uses Mod.Find inside 21 consecutive immunity writes. Two
            // removed buffs throw every tick and skip all subsequent effects.
            // Resolve once after content setup. Keep the active guard, vanilla
            // immunities and the two armor calls exactly as supplied by the DLC.
            int sites = 0;
            while (c.TryGotoNext(i => i.MatchLdarg(0),
                i => i.Operand is MethodReference { Name: "get_Player" },
                i => i.MatchLdfld<Player>("buffImmune"), i => i.MatchLdloc(0),
                i => i.OpCode == OpCodes.Ldstr, i => i.Operand is MethodReference { Name: "Find" },
                i => i.Operand is MethodReference { Name: "get_Type" },
                i => i.MatchLdcI4(1), i => i.OpCode == OpCodes.Stelem_I1)) {
                string name = (string)il.Body.Instructions[c.Index + 4].Operand;
                if (calamity.TryFind<ModBuff>(name, out var buff)) {
                    c.Index += 3;
                    c.RemoveRange(4);
                    c.Emit(OpCodes.Ldc_I4, buff.Type);
                    c.Index += 2;
                }
                else if (name is "GlacialState" or "FabsolVodkaBuff") c.RemoveRange(9);
                else throw new MissingMemberException("Unexpected Calamity buff " + name);
                sites++;
            }
            if (sites != 21) throw new InvalidProgramException($"Changed immunity list ({sites})");
        }).Dispose;
    }
}
