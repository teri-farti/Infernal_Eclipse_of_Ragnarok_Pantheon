using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Compatibility.CrashFixes;

// Match the sender's existing wire format. Keep each receiver's base call,
// branching, bit stream and assignments. A changed IL shape disables only that ID.
internal static class ExtraAIFormats
{
    internal static void Install()
    {
        void Patch(string owner, string version, string path, ILContext.Manipulator apply)
        {
            if (!ModLoader.TryGetMod(owner, out var mod) || mod.Version != Version.Parse(version)) return;
            SafeDetourManager.Add("ExtraAI/" + path.Split('.')[^1], () => {
                var type = mod.Code.GetType(owner + "." + path, true)!;
                var method = type.GetMethod("ReceiveExtraAI", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (method == null || method.GetParameters()[^1].ParameterType != typeof(BinaryReader))
                    throw new MissingMethodException(type.FullName, "ReceiveExtraAI");
                return new ILHook(method, apply).Dispose;
            });
        }

        static ILContext.Manipulator Floats(int expected = 1, string read = "ReadInt32") => il => {
            var c = new ILCursor(il);
            int found = 0;
            while (c.TryGotoNext(i => i.MatchCallvirt<BinaryReader>(read), i => i.OpCode == OpCodes.Conv_R4)) {
                c.Next!.Operand = il.Import(typeof(BinaryReader).GetMethod(nameof(BinaryReader.ReadSingle), Type.EmptyTypes)!);
                c.Index += 2;
                found++;
            }
            if (found != expected) throw new InvalidProgramException($"Expected {expected} float reads, found {found}");
        };
        static ILContext.Manipulator Integer(string read) => il => {
            var c = new ILCursor(il);
            if (!c.TryGotoNext(i => i.MatchCallvirt<BinaryReader>(read),
                i => i.Operand is Mono.Cecil.FieldReference { FieldType.FullName: "System.Int32" } && i.OpCode == OpCodes.Stfld))
                throw new InvalidProgramException("Missing integer assignment");
            c.Next!.Operand = il.Import(typeof(BinaryReader).GetMethod(nameof(BinaryReader.ReadInt32), Type.EmptyTypes)!);
        };

        Patch("CalamitySyncFix", "0.1.3.1", "Calamity.Ranged.GrapeBeerSyncGlobalProjectile", Floats());
        string entropyVersion = ModLoader.TryGetMod("CalamityEntropy", out var entropy) && entropy.Version == new Version(5, 0)
            ? "5.0" : "4.3";
        Patch("CalamityEntropy", entropyVersion, "Content.Items.Weapons.SilenceProj", Integer("ReadUInt16"));
        Patch("CalamityEntropy", entropyVersion, "Content.Items.Weapons.SilenceStealth", Integer("ReadUInt16"));
        Patch("CalamityEntropy", entropyVersion, "Content.Items.Books.EBookBaseProjectile", Floats());
        Patch("CatalystMod", "1.1.8", "Projectiles.Typeless.AstralRocksProj", Floats(2));
        Patch("ContinentOfJourney", "0.8.71.33", "NPCs.Boss_TheOverwatcher.TheOverwatcher_Minion", Floats());
        Patch("EbonianMod", "2.0.3", "NPCs.Corruption.VileSlime", Floats(3));
        Patch("HypnosMod", "1.0.6", "HypnosNPCs.AergiaNeuron", Floats(6));
        Patch("InfernumMode", "2.0.1.35", "Content.BehaviorOverrides.BossAIs.EmpressOfLight.EmpressSword", Floats());
        Patch("InfernumMode", "2.0.1.35", "Content.BehaviorOverrides.BossAIs.EmpressOfLight.LightOverloadBeam", Floats());
        string redemption = ModLoader.TryGetMod("Redemption", out var red) && red.Version == new Version(0, 8, 0, 5100)
            ? "0.8.0.5100" : "0.8.0.5090";
        Patch("Redemption", redemption, "NPCs.Templar.AnglonTemplar_DHN", Floats());
        Patch("Redemption", redemption, "NPCs.Bosses.Erhan.Erhan", Floats());
        Patch("Redemption", redemption, "NPCs.Bosses.Cleaver.OmegaCleaver", Floats(1, "ReadDouble"));
        Patch("SOTS", "0.25.1.10", "Projectiles.Chaos.ChaosArrowBloom", Floats());
        const string souls = "FargowiltasSouls";
        string build = ModLoader.TryGetMod(souls, out var fargo) && fargo.Version is { Major: 2, Minor: 0, Build: 0, Revision: 16 or 17 or 19 }
            ? fargo.Version.ToString() : "2.0.0.15";
        Patch(souls, build, "Content.Projectiles.Weapons.Minions.HallowSword", Floats(1, "Read"));
        Patch(souls, build, "Content.Projectiles.Weapons.BossWeapons.Retirang", Integer("Read"));
        Patch(souls, build, "Content.Projectiles.Accessories.Souls.NatureSporeCloud", Integer("ReadInt16"));
        Patch(souls, build, "Content.Bosses.VanillaEternity.Betsy.BetsyKoboldClone", Floats());
        // 2.0.0.16 and 2.0.0.17 already stop at CardinalSwipe on both ends.
        Patch(souls, "2.0.0.15", "Content.Bosses.VanillaEternity.SkeletronPrime.PrimeLimb", il => {
            // The sender ends at CardinalSwipe. Reading localAI here consumes the next global's data.
            var c = new ILCursor(il);
            if (!c.TryGotoNext(MoveType.After, i => i.OpCode == OpCodes.Stfld && i.Operand is Mono.Cecil.FieldReference { Name: "CardinalSwipe" }) ||
                il.Body.Instructions.Skip(c.Index).Count(i => i.MatchCallvirt<BinaryReader>("ReadSingle")) != 4 ||
                !c.Next!.MatchLdarg(1)) throw new InvalidProgramException("PrimeLimb payload changed");
            c.Emit(OpCodes.Ret);
        });
        Patch(souls, build, "Content.Bosses.CursedCoffin.FallingSandstone", il => {
            // The sender writes localAI[1] before hasBounced.
            var c = new ILCursor(il);
            if (!c.TryGotoNext(i => i.MatchLdarg(0), i => i.MatchLdarg(1),
                i => i.MatchCallvirt<BinaryReader>("ReadBoolean"), i => i.OpCode == OpCodes.Stfld && i.Operand is Mono.Cecil.FieldReference { Name: "hasBounced" }))
                throw new InvalidProgramException("Missing hasBounced");
            var block = il.Body.Instructions.Skip(c.Index).Take(4).ToArray();
            c.RemoveRange(block.Length);
            if (!c.TryGotoNext(MoveType.After, i => i.MatchCallvirt<BinaryReader>("ReadSingle"), i => i.OpCode == OpCodes.Stelem_R4))
                throw new InvalidProgramException("Missing localAI");
            foreach (var instruction in block) c.Emit(instruction.OpCode, instruction.Operand);
        });
        Patch("CalamityMod", "2.2.4", "NPCs.DevourerofGods.DevourerofGodsHead", il => {
            // Read the four frame integers before the pitch, even for an empty frame.
            var c = new ILCursor(il);
            if (!c.TryGotoNext(i => i.MatchLdarg(0), i => i.MatchLdarg(1),
                i => i.MatchCallvirt<BinaryReader>("ReadSingle"), i => i.OpCode == OpCodes.Stfld && i.Operand is Mono.Cecil.FieldReference { Name: "extrapitch" }))
                throw new InvalidProgramException("Missing extrapitch");
            var block = il.Body.Instructions.Skip(c.Index).Take(4).ToArray();
            c.RemoveRange(block.Length);
            if (!c.TryGotoNext(MoveType.After, i => i.MatchCall<Rectangle>(".ctor")))
                throw new InvalidProgramException("Missing frame");
            foreach (var instruction in block) c.Emit(instruction.OpCode, instruction.Operand);
        });
    }
}
