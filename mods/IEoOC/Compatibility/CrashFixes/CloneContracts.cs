#if IEO_BOOT
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

// These contracts apply to the exact inspected DLL only. Never mark mutable
// collections as shareable. Unknown types retain tML's own clone diagnostics.
internal static class CloneContracts
{
    internal static readonly Dictionary<string, (string Hash, (string Type, string Fields)[] Items)> Reviewed = new() {
        ["AlchemistNPCLite"] = ("886D8BB4236FA1D86F2A30C00E2F71E7D8E008F85F262B288D65CF740CE8A887", [
            ("AlchemistNPCLite.Items.Placeable.MateriaTransmutatorMK2", "Calamity"),
        ]),
        ["CalamityEntropy"] = ("9D009D33FA7329203BE2AAC08FA8727F2B9BC93A42979BAF8672F9A2EDBA1C3A", [
            ("CalamityEntropy.Content.Items.Weapons.CrossBorderPursuit", "castTarget"),
            ("CalamityEntropy.Content.Items.Weapons.DedicatedOracle", "castTarget"),
            ("CalamityEntropy.Common.VanityDisplaySys", "dummy"),
        ]),
        ["FargosSoulsModDLCRecreated"] = ("0CD4D70F5291E2DF723A36110765D88B69C055189119F8703F0370B8A3FF5202", [
            ("FargosSoulsModDLCRecreated.Items.SotS.Enchantments.DrillforgeEnchant", "SnakeProbes"),
            ("FargosSoulsModDLCRecreated.Items.SotS.Enchantments.EarthenEnchant", "Probes"),
            ("FargosSoulsModDLCRecreated.Items.SotS.Enchantments.ElementalEnchant", "Probes"),
            ("FargosSoulsModDLCRecreated.Items.SotS.Enchantments.PatchLeatherEnchant", "SnakeProbes"),
            ("FargosSoulsModDLCRecreated.Items.SotS.Enchantments.VoidspaceRangerEnchant", "SnakeProbes"),
            ("FargosSoulsModDLCRecreated.Items.SotS.Enchantments.WormwoodEnchant", "Probes"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.AuricEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.DemonShadeEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.FearmongerEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.GemTechEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.GodSlayerEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.PlaguebringerEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.PlagueReaperEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.SilvaEnchant", "calamity"),
            ("FargosSoulsModDLCRecreated.Items.Calamity.Enchantments.WulfrumEnchant", "calamity"),
        ]),
        ["FargowiltasCrossmod"] = ("27CCB2D678F5A9A8B64BDE9E3FFE0F15B2630CF4663E65F2F561D679F9575D96", [
            ("FargowiltasCrossmod.Content.Calamity.Items.Accessories.BrandoftheBrimstoneWitch", "healthOverlayHook"),
        ]),
        ["FargowiltasSouls"] = ("7FAD79D94C84A247B13CA1E9A4069D0D6EC4645F6F3C825125933E5E299CB60E", [
            ("FargowiltasSouls.Content.Items.Placables.Furniture.BoxLantern", "BoxLanternType"),
            ("FargowiltasSouls.Content.Items.Accessories.Enchantments.WizardEnchant", "wizItem"),
            ("FargowiltasSouls.Content.Patreon.Duck.ScientificRailgun", "Ammo"),
        ]),
        ["InfernalEclipseAPI"] = ("15EDB76FCFB328EA2FA8B5DFE90988CD8EC1EFD07CCAD893B75D8252D7EF7F77", [
            ("InfernalEclipseAPI.Content.Items.Other.SolynsSpellbook", "<PreDrawTooltipAction>k__BackingField"),
            ("InfernalEclipseAPI.Content.Items.Accessories.RingofTix.RingofTixGlobal", "GemDisabled"),
        ]),
        ["InfernalEclipseWeaponsDLC"] = ("5B04FF9DD2A91AF7C918563A4481098F1ED58317EADBA1760D6DB44054A41E1E", [
            ("InfernalEclipseWeaponsDLC.Content.Items.Weapons.Healer.Melee.Scythes.PlanetShaper", "catalyst calBardHealer"),
            ("InfernalEclipseWeaponsDLC.Content.Items.Accessories.Melee.BlightedBadge", "catalyst"),
        ]),
        ["NoxusBoss"] = ("A170818DFCDF3BF66FD25601679CA82FF1A5A30B54E67A564728C0D2E0072C41", [
            ("NoxusBoss.Core.Autoloaders.MusicBoxAutoloader/AutoloadableMusicBoxItem", "drawOverrideBehavior"),
            ("NoxusBoss.Core.Autoloaders.TreasureBagAutoloader/AutoloadableTreasureBag", "setDefaults lootSet"),
            ("NoxusBoss.Core.Autoloaders.SolynBooks.AutoloadableSolynBook", "<ModifyLinesAction>k__BackingField <PreDrawTooltipAction>k__BackingField"),
            ("NoxusBoss.Content.Items.PerversePurse", "<VictimIDs>k__BackingField <VictimNames>k__BackingField"),
        ]),
        ["RagnarokMod"] = ("E49A034EC479576CACD15D3EBA4C7D83267B97F8EFF386B78552678282D04484", [
            ("RagnarokMod.Items.Placeables.Paintings.FateoftheGods", "donors artists programmers otherDevelopers"),
            ("RagnarokMod.Items.HealerItems.Armor.TarragonCowl", "calamity"),
            ("RagnarokMod.Items.HealerItems.Armor.VictideHeadHealer", "calamity"),
            ("RagnarokMod.Items.HealerItems.Accessories.LeviathanHeart", "rag"),
            ("RagnarokMod.Items.BardItems.String.ScourgesFrets", "myPlayer"),
            ("RagnarokMod.Items.BardItems.String.Shredder", "myPlayer"),
            ("RagnarokMod.Items.BardItems.String.StellarRiff", "myPlayer"),
            ("RagnarokMod.Items.BardItems.String.ToxicWaves", "myPlayer"),
            ("RagnarokMod.Items.BardItems.Armor.TarragonShroud", "calamity"),
            ("RagnarokMod.Items.BardItems.Armor.VictideHeadBard", "calamity"),
        ]),
        ["Redemption"] = ("6144667FB57F6FD7AE862F8ACA05DCA51D41639E8198445508EBC63C98DB4A1B", [
            ("Redemption.Items.Weapons.PreHM.Ranged.DragonSlayersBow", "count"),
            ("Redemption.Items.Accessories.PreHM.NecklaceOfPerception", "target"),
            ("Redemption.Items.Accessories.PreHM.NecklaceOfSight", "target"),
            ("Redemption.Globals.ElementalItem", "AddElement RemoveElement"),
            ("Redemption.Globals.Items.RedeExtraTooltip", "BuffEffect ArmorBonusEffect"),
            ("Redemption.Items.WallReplacer", "itemWall"),
            ("Redemption.Items.Weapons.PreHM.Summon.BaseCruxCard", "SpiritTypes SpiritHealth SpiritDefense SpiritDamage prefix"),
        ]),
        ["SOTS"] = ("2DA4A85E74BD9AEFB66B458184B611D0B2A3E72E59EB6081422758D7399C75E2", [
            ("SOTS.Items.Tools.WallCapture", "tiles gemspark _structure"),
            ("SOTS.Items.Tools.WorldgenCapture", "tiles gemspark _structure"),
            ("SOTS.Items.Pyramid.PatchLeatherHat", "SnakeProbes"),
            ("SOTS.Items.Nature.NatureWreath", "Probes"),
            ("SOTS.Items.Invidia.VesperaMask", "Probes"),
            ("SOTS.Items.Gems.ChallengerRing", "GemDisabled ChallengerGems InvertedChallengerGems"),
        ]),
        ["ThrowerUnification"] = ("83A853018E3184B10611A15EFDB341669F6A87F19D91362701413B101B28440D", [
            ("ThrowerUnification.Content.StealthStrikes.DefaultStealthStrike", "allowedMods"),
        ]),
        ["WHummusMultiModBalancing"] = ("7F03C0B4E08CE37D6C95D7992275AD50E4434E5DC0DA4763E7F996FE31B91444", [
            ("WHummusMultiModBalancing.ReduceFlightBonus/FlightArmorNerf", "thorium"),
        ]),
        ["Daybreak"] = ("212DACCAEA21B5F59A82882CDA236A1EE43BE024D3F4C7D0A6CB24181A7ECC5F", [
            ("Daybreak.Common.Features.Models.ItemDataProviderImpl", "<DataProviders>k__BackingField"),
        ]),
        ["CalamityHunt"] = ("20F478D8F056A110CFF9597CDE25312329458996FEA59483EB47EE60F52A1DC0", [
            ("CalamityHunt.Content.Items.Misc.AuricSouls.GoozmaSoul", "heartbeatSound droneSound"),
            ("CalamityHunt.Content.Items.Misc.AuricSouls.RottenSoul", "heartbeatSound droneSound"),
            ("CalamityHunt.Content.Items.Misc.AuricSouls.YharonSoul", "heartbeatSound droneSound"),
        ]),
        ["InfernumMode"] = ("3AB23F90DA5EC9797AEA165D5D3A682F690E6DC78D1CA2093495917A125B430D", [
            ("InfernumMode.Content.Items.Accessories.SakuraBloom", "LoveSparkles memorySparkles"),
            ("InfernumMode.Content.Items.Misc.SakuraBud", "SpiritSparkles WaterSparkles"),
        ]),
        ["ContinentOfJourney"] = ("4AABDDA91275CE876A9C51A91D6D47E8F867D5462552F91A8698A83878DBFAF4", [
            ("ContinentOfJourney.Items.Extra.Midhog.MidhogChestplate", "foldedHalo"),
        ]),
        ["ImproveGame"] = ("9FC9B297B612129D126B9A4154EE43B89828D4D5034D34C50665565C3506CD29", [
            ("ImproveGame.Common.GlobalItems.ImprovePrefixItem", "Prefixs"),
            ("ImproveGame.Content.Items.SelectorItem", "_syncRunner _handle"),
            ("ImproveGame.Content.Items.CreateWand", "_cachedMaterialSources"),
            ("ImproveGame.Content.Items.LiquidWand", "CanInfiniteUse"),
            ("ImproveGame.Content.Items.SpaceWand", "_syncRunner _handle"),
        ]),
    };

    internal static void Apply(ModuleDefinition module, string owner)
    {
        foreach (var (name, names) in Reviewed[owner].Items) {
            var type = module.GetType(name) ?? throw new TypeLoadException(name);
            var copies = new List<FieldDefinition>();
            foreach (string key in names.Split(' ')) {
                var field = type.Fields.Single(f => f.Name == key && !f.IsStatic);
                string kind = field.FieldType.FullName;
                if (field.FieldType is ArrayType || kind.StartsWith("System.Collections.Generic.", StringComparison.Ordinal) ||
                    key is "prefix" or "dummy" or "wizItem" or "itemWall" or "Ammo" or "heartbeatSound" or
                        "droneSound" or "foldedHalo" or "_syncRunner" or "_handle") {
                    copies.Add(field);
                    continue;
                }
                // Loaded mods, live world entities, GPU assets and registered callbacks
                // have identities outside an individual inventory slot.
                if (kind is not ("Terraria.ModLoader.Mod" or "Terraria.NPC" or "Terraria.Player" or
                    "ThoriumMod.ThoriumPlayer" or "Microsoft.Xna.Framework.Graphics.Texture2D" or
                    "MonoMod.RuntimeDetour.Hook") && !kind.StartsWith("System.Action", StringComparison.Ordinal) &&
                    !kind.EndsWith("/PreDrawTooltipDelegate", StringComparison.Ordinal))
                    throw new InvalidProgramException(field.FullName);
                var attribute = typeof(CloneByReference).GetConstructor(Type.EmptyTypes)!;
                field.CustomAttributes.Add(new CustomAttribute(module.ImportReference(attribute)));
            }
            if (copies.Count > 0) OverrideClone(module, type, copies);
        }
    }

    private static void OverrideClone(ModuleDefinition module, TypeDefinition type, List<FieldDefinition> copies)
    {
        if (type.Methods.Any(m => m.Name == "Clone")) throw new InvalidProgramException(type.FullName);
        bool global = type.BaseType.FullName == typeof(GlobalItem).FullName;
        Type result = global ? typeof(GlobalItem) : typeof(ModItem);
        var parent = result.GetMethod("Clone", global ? [typeof(Item), typeof(Item)] : [typeof(Item)])!;
        var clone = new MethodDefinition("Clone", MethodAttributes.Public | MethodAttributes.Virtual |
            MethodAttributes.HideBySig, module.ImportReference(result));
        foreach (var p in parent.GetParameters()) clone.Parameters.Add(new(module.ImportReference(p.ParameterType)));
        type.Methods.Add(clone);
        var il = clone.Body.GetILProcessor();
        if (type.FullName == "Daybreak.Common.Features.Models.ItemDataProviderImpl") {
            // Daybreak's own NewInstance builds a new dictionary and invokes IBoundDataProvider.Clone
            // for each provider. Its CloneNewInstances override is false, so this cannot recurse.
            var create = type.Methods.Single(m => m.Name == "NewInstance");
            using var body = new ILContext(create);
            if (!new ILCursor(body).TryGotoNext(i => i.MatchStfld(type.FullName, "<DataProviders>k__BackingField") ||
                    i.MatchCall(type.FullName, "get_DataProviders") || i.MatchCallvirt(type.FullName, "get_DataProviders")) ||
                !type.Methods.Single(m => m.Name == "get_CloneNewInstances").Body.Instructions.Any(i => i.MatchLdcI4(0)))
                throw new InvalidProgramException(create.FullName);
            // Daybreak validates this attribute at load. Declare the new explicit
            // implementation and keep its runtime consistency check enabled.
            var contract = type.CustomAttributes.Single(a =>
                a.AttributeType.FullName == "Daybreak.Common.CodeAnalysis.ExpectCloneableAttribute");
            if (contract.ConstructorArguments.Single().Value is not false)
                throw new InvalidProgramException("Unexpected Daybreak clone contract");
            contract.ConstructorArguments[0] = new CustomAttributeArgument(module.TypeSystem.Boolean, true);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, create);
            il.Emit(OpCodes.Ret);
            return;
        }
        var copy = new VariableDefinition(type);
        clone.Body.Variables.Add(copy);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        if (global) il.Emit(OpCodes.Ldarg_2);
        // LiquidWand must also get the independent SelectorItem coroutine runner.
        if (type.BaseType.FullName == "ImproveGame.Content.Items.SelectorItem")
            il.Emit(OpCodes.Call, module.GetType(type.BaseType.FullName).Methods.Single(m => m.Name == "Clone"));
        else
            il.Emit(OpCodes.Call, module.ImportReference(parent));
        il.Emit(OpCodes.Castclass, type);
        il.Emit(OpCodes.Stloc, copy);
        foreach (var field in copies) {
            if (field.Name == "_handle") {
                il.Emit(OpCodes.Ldloc, copy);
                il.Emit(OpCodes.Ldflda, field);
                il.Emit(OpCodes.Initobj, field.FieldType);
                continue;
            }
            if (field.Name is "dummy" or "wizItem" or "itemWall" or "Ammo" or "heartbeatSound" or
                "droneSound" or "foldedHalo" or "prefix") {
                // Inventory lookups, draw caches and looping sounds must be reacquired
                // by the new owner. ChoosePrefix builds its own weighted table on every use.
                il.Emit(OpCodes.Ldloc, copy);
                il.Emit(OpCodes.Ldnull);
                il.Emit(OpCodes.Stfld, field);
                continue;
            }
            if (field.Name is "_syncRunner" or "_cachedMaterialSources" ||
                field.FieldType.FullName == "System.Collections.Generic.List`1<InfernumMode.Content.Rarities.Sparkles.RaritySparkle>") {
                // Reuse the exact parameterless constructor called by the declaring type.
                var ctor = type.Methods.Single(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0);
                using var body = new ILContext(ctor);
                var cursor = new ILCursor(body);
                if (!cursor.TryGotoNext(i => i.OpCode == OpCodes.Newobj &&
                        i.Operand is MethodReference { Parameters.Count: 0 } m && m.DeclaringType.FullName == field.FieldType.FullName,
                        i => i.MatchStfld(type.FullName, field.Name)))
                    throw new InvalidProgramException(field.FullName);
                il.Emit(OpCodes.Ldloc, copy);
                il.Emit(OpCodes.Newobj, (MethodReference)cursor.Next!.Operand);
                il.Emit(OpCodes.Stfld, field);
                continue;
            }
            var skip = Instruction.Create(OpCodes.Nop);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, field);
            il.Emit(OpCodes.Brfalse, skip);
            il.Emit(OpCodes.Ldloc, copy);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, field);
            if (field.FieldType is ArrayType array && array.ElementType.FullName is "System.Int32" or "System.Boolean" or "System.String") {
                il.Emit(OpCodes.Callvirt, module.ImportReference(typeof(Array).GetMethod("Clone")!));
                il.Emit(OpCodes.Castclass, field.FieldType);
            }
            else if (field.Name == "Prefixs") {
                using var body = new ILContext(type.Methods.Single(m => m.Name == "LoadData"));
                var cursor = new ILCursor(body);
                if (!cursor.TryGotoNext(i => i.MatchCall("System.Linq.Enumerable", "ToHashSet"),
                        i => i.MatchStfld(type.FullName, field.Name)))
                    throw new InvalidProgramException(field.FullName);
                il.Emit(OpCodes.Call, (MethodReference)cursor.Next!.Operand);
            }
            else {
                var constructor = field.FieldType.FullName switch {
                    "System.Collections.Generic.List`1<System.Double>" => typeof(List<double>).GetConstructor([typeof(IEnumerable<double>)]),
                    "System.Collections.Generic.HashSet`1<System.Int32>" => typeof(HashSet<int>).GetConstructor([typeof(IEnumerable<int>)]),
                    "System.Collections.Generic.HashSet`1<System.String>" => typeof(HashSet<string>).GetConstructor([typeof(IEnumerable<string>)]),
                    _ => throw new InvalidProgramException(field.FullName)
                };
                il.Emit(OpCodes.Newobj, module.ImportReference(constructor!));
            }
            il.Emit(OpCodes.Stfld, field);
            il.Append(skip);
        }
        il.Emit(OpCodes.Ldloc, copy);
        il.Emit(OpCodes.Ret);
    }
}
#endif
