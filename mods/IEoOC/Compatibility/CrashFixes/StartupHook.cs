#if IEO_BOOT
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria.ModLoader.Core;
using Terraria.ModLoader;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

// The CLR validates abstract members before any Mod.Load can run. This companion
// is only enabled for the tML process launched with the IEoOC profile.
internal static partial class StartupHook
{
    private static ILHook? hook, icons, entropyReference;

    public static void Initialize()
    {
        if (Assembly.GetEntryAssembly()?.GetName().Name != "tModLoader") return;
        var organizer = typeof(AssemblyManager).Assembly.GetType("Terraria.ModLoader.Core.ModOrganizer", true)!;
        entropyReference = new ILHook(organizer.GetMethod("EnsureTargetVersionsMet", BindingFlags.Static | BindingFlags.NonPublic)!,
            MatchEntropyReference);
        var load = typeof(AssemblyManager).GetNestedType("ModLoadContext", BindingFlags.NonPublic)?
            .GetMethod("LoadAssemblies", Type.EmptyTypes) ?? throw new MissingMethodException("ModLoadContext.LoadAssemblies");
        hook = new ILHook(load, il => {
            var c = new ILCursor(il);
            int sites = 0;
            while (c.TryGotoNext(MoveType.After, i => i.Operand is MethodReference {
                Name: "GetModAssembly", ReturnType.FullName: "System.Byte[]" })) {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<byte[], AssemblyLoadContext, byte[]>>(Adapt);
                sites++;
            }
            if (sites != 2) throw new InvalidProgramException("Unknown tML assembly loader");
        });
    }

    // DLC Recreated's optional Entropy adapter still declares 4.0. All 13 referenced
    // types and 8 member signatures were verified against this specific 5.0 build.
    // Remap the target of that pair for this comparison only. Keep the original
    // dependencies, version minima, file validation, and all other pairs intact.
    private static void MatchEntropyReference(ILContext il)
    {
        var c = new ILCursor(il);
        int owner = -1, mods = -1, dependency = -1;
        if (!c.TryGotoNext(MoveType.After, i => i.MatchStloc(out mods)) ||
            !c.TryGotoNext(MoveType.After, i => i.MatchLdloc(out owner), i => i.Operand is FieldReference { Name: "properties" }) ||
            !c.TryGotoNext(MoveType.After, i => i.MatchLdloca(out dependency), i => i.Operand is MethodReference { Name: "TryGetValue" }) ||
            !c.TryGotoNext(MoveType.Before, i => i.Operand is FieldReference { Name: "target" }, i => i.MatchCallvirt<Version>("get_Major") || i.MatchCall<Version>("get_Major")))
            return;
        c.Index++;
        c.EmitLdloc(owner);
        c.EmitLdloc(dependency);
        c.EmitLdloc(mods);
        c.EmitDelegate<Func<Version, object, object, System.Collections.IDictionary, Version>>((target, from, to, list) => {
            if (target.Major != 4 || target.Minor != 0) return target;
            static TmodFile? FileOf(object? local) => local?.GetType().GetField("modFile")?.GetValue(local) as TmodFile;
            if (FileOf(from) is { Name: "FargosSoulsModDLCRecreated" } dlc &&
                FileOf(to) is { Name: "CalamityEntropy" } entropy &&
                FileOf(list["IEoOC"])?.Version.ToString() == "1.7.1" &&
                Convert.ToHexString(dlc.Hash) == "7CC528FBF56BCCC7AC9B99D06A2CD3AD0F77780D" &&
                Convert.ToHexString(entropy.Hash) == "2390F7658F70610EBE46F9E287FF0393BE17EDEA")
                return entropy.Version;
            return target;
        });
    }

    private delegate Asset<Texture2D>? IconReader(TmodFile file, out string? error, string path, int size);

    // Icons are used by the mod list after load. Queue the uploads instead of waiting
    // for the graphics thread twice per mod. Keep the loader's fallback for unknown data.
    private static void InstallIcons()
    {
        if (Terraria.Main.dedServ || icons != null) return;
        try {
            var method = typeof(Mod).GetMethod("Autoload", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var original = typeof(ModLoader).GetMethod("GetModIcon", BindingFlags.NonPublic | BindingFlags.Static,
                [typeof(TmodFile), typeof(string).MakeByRefType(), typeof(string), typeof(int)])!.CreateDelegate<IconReader>();
            IconReader read = (TmodFile file, out string? error, string path, int size) => {
                if (ModLoader.HasMod("IEoOC") && path is "icon.png" or "icon_small.png") {
                    try {
                        using var opened = file.Open();
                        if (QueueIcon(file, path, size) is { } icon) {
                            error = null;
                            return icon;
                        }
                    }
                    catch (Exception ex) { Log("SmallIcons", $"{file.Name}: {ex.Message}"); }
                }
                return original(file, out error, path, size);
            };
            icons = new ILHook(method, il => {
                var c = new ILCursor(il);
                int sites = 0;
                while (c.TryGotoNext(i => i.MatchCall(original.Method))) {
                    c.Remove();
                    c.EmitDelegate(read);
                    sites++;
                }
                if (sites != 2) throw new InvalidProgramException("Icon registration changed");
            });
            Log("SmallIcons", "active");
        }
        catch (Exception ex) { Log("SmallIcons", "disabled: " + ex.Message); }
    }

    private static Asset<Texture2D>? QueueIcon(TmodFile file, string path, int size)
    {
        bool small = path == "icon_small.png" && size == 30;
        // RagnarokOfRedemptionAPI ships a 24x30 thumbnail. FNA preserves its
        // aspect ratio, so use the square full-size PNG to make the required 30x30.
        string source = small && (!file.HasFile(path) || file.Name == "RagnarokOfRedemptionAPI")
            ? "icon.png" : path;
        if (source.Length == 0 || !file.HasFile(source)) return null;
        using var png = file.GetStream(source, true);
        Texture2D.TextureDataFromStreamEXT(png, out int width, out int height, out var pixels, size, size);
        if (width != size || height != size || pixels.Length != size * size * 4) return null;
        // The asynchronous reader owns the lifetime of the in-memory copy. No
        // Workshop file or archive stream is retained by the graphics queue.
        var raw = new MemoryStream(12 + pixels.Length);
        using (var writer = new BinaryWriter(raw, System.Text.Encoding.UTF8, leaveOpen: true)) {
            writer.Write(1);
            writer.Write(width);
            writer.Write(height);
            writer.Write(pixels);
        }
        raw.Position = 0;
        return Terraria.Main.Assets.CreateUntracked<Texture2D>(raw, Path.ChangeExtension(path, ".rawimg"),
            AssetRequestMode.AsyncLoad);
    }

    private static void Log(string id, string message)
    {
        string line = $"[{DateTime.UtcNow:O}] PatchId=Bootstrap/{id} {message}";
        try { File.AppendAllText(Path.Combine(Terraria.Main.SavePath, "IEoOC_Diagnostics.log"), line + "\n"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.Error.WriteLine(line); }
    }

    private static byte[] Adapt(byte[] code, AssemblyLoadContext context)
    {
        string? name = context.Name;
        if (name == "IEoOC") {
            InstallIcons();
            InstallPrefetch();
        }
        string? expected = name switch {
            "homejourfarg" => "773AD724739DCD46D0563F9AE1591B673ACFC6603F53043E45A18EBF9D475D68",
            "ColoredFargoRelics" => "1C87E022024E2619DB169FA3E0CA9460C0D3E275351921A3324629C40F3B6629",
            "WeaponOutLite" => "BD78A54F16FCA62B92F532287ED14B2B52135760DDBDEA711E90E45AA8D454AC",
            "InfernalEclipseAPI" => "15EDB76FCFB328EA2FA8B5DFE90988CD8EC1EFD07CCAD893B75D8252D7EF7F77",
            "RagnarokOfRedemptionAPI" => "5FAE86CE6974FE49F2E4A8DD1A565BBB5282CEE854ACAAE5C7EA76A2FACF652A",
            _ => name != null && CloneContracts.Reviewed.TryGetValue(name, out var item) ? item.Hash : null
        };
        if (expected == null) return code;
        var contexts = AssemblyLoadContext.All.Where(c => c.GetType() == context.GetType()).ToArray();
        bool Has(string mod, string version, string? pin = null) => contexts.Any(c => c.Name == mod &&
            c.GetType().GetField("modFile")?.GetValue(c) is TmodFile file && file.Version.ToString() == version &&
            (pin == null || Convert.ToHexString(file.Hash) == pin));
        if (!Has("IEoOC", "1.7.1") || Convert.ToHexString(SHA256.HashData(code)) != expected) return code;
        using var resolver = new DefaultAssemblyResolver();
        resolver.ResolveFailure += (_, dependency) => {
            // Cecil needs the underlying width of enum constants in dependency DLLs.
            // Use the active mod context, without loading any of its executable types.
            var source = contexts.FirstOrDefault(c => c.Name == dependency.Name);
            if (source?.GetType().GetField("modFile")?.GetValue(source) is not TmodFile file) return null;
            using var opened = file.Open();
            return AssemblyDefinition.ReadAssembly(new MemoryStream(file.GetBytes(dependency.Name + ".dll"), false),
                new ReaderParameters { AssemblyResolver = resolver });
        };
        using var module = ModuleDefinition.ReadModule(new MemoryStream(code, false), new ReaderParameters {
            AssemblyResolver = resolver
        });
        if (module.Assembly.Name.Name != name) return code;
        void Redirect(string owner, string oldName, string newName)
        {
            var t = module.GetTypeReferences().Single(t => t.Scope.Name == owner && t.FullName == owner + "." + oldName);
            int split = newName.LastIndexOf('.');
            t.Namespace = owner + "." + newName[..split];
            t.Name = newName[(split + 1)..];
        }
        bool supportedSouls = Has("FargowiltasSouls", "2.0.0.15") || Has("FargowiltasSouls", "2.0.0.16") ||
            Has("FargowiltasSouls", "2.0.0.17") || Has("FargowiltasSouls", "2.0.0.19");
        switch (name) {
            case "WeaponOutLite":
                if (Terraria.Main.dedServ || !Has(name, "2.0.2")) return code;
                try { GuardWeaponRenderer(module); }
                catch (Exception ex) {
                    Log("WeaponOutLite/ClientConfig", "disabled: " + ex.Message);
                    return code;
                }
                break;
            case "homejourfarg" when supportedSouls && (Has("Fargowiltas", "3.4.0.6") || Has("Fargowiltas", "3.4.0.7") || Has("Fargowiltas", "3.4.0.10")):
                Redirect("Fargowiltas", "Items.Tiles.CrucibleCosmosSheet", "Content.Items.Tiles.CrucibleCosmosSheet");
                foreach (var t in module.Types.Where(t => t.Namespace == "homejourfarg.Content.Items" &&
                         t.BaseType?.Name is "BaseForce" or "BaseEnchant")) {
                    Getter(t, "Texture", module.TypeSystem.String, Instruction.Create(OpCodes.Ldstr, "homejourfarg/Content/Items/" + t.Name));
                    if (t.Name == "HomewardForce")
                        Getter(t, "DrawScaleMultiplier", module.TypeSystem.Single, Instruction.Create(OpCodes.Ldc_R4, 1f));
                }
                break;
            case "ColoredFargoRelics" when supportedSouls:
                Redirect("FargowiltasSouls", "Content.Items.Placables.Relics.BaseRelic", "Content.Items.Placables.Furniture.Relics.BaseRelic");
                Redirect("FargowiltasSouls", "Content.Tiles.Relics.BaseRelic", "Content.Items.Placables.Furniture.Relics.BaseRelicTile");
                break;
            case "InfernalEclipseAPI" when supportedSouls:
                var flags = module.GetType("InfernalEclipseAPI.Core.World.FargoWorldFlagAdjustments");
                foreach (var method in flags.Methods.Where(m => m.HasBody))
                    foreach (var instruction in method.Body.Instructions)
                        if (instruction.Operand is MethodReference call &&
                            call.DeclaringType.FullName == "FargowiltasSouls.Core.Systems.WorldSavingSystem" &&
                            call.Name is "get_EternityMode" or "set_EternityMode" or "get_MasochistModeReal" or "set_MasochistModeReal") {
                            call.DeclaringType = new TypeReference("FargowiltasSouls.Core", "ModeHandler", module, call.DeclaringType.Scope);
                            call.Name = call.Name.Replace("MasochistModeReal", "MasochistMode");
                        }
                Redirect("FargowiltasSouls", "Content.Bosses.Lifelight.LifeChallenger", "Content.Bosses.Lifelight.Lifelight");
                if (Has("ThoriumMod", "1.7.3.0", "9BE1697CF11C9C11CAF7314F3288A0F018710988") &&
                    Has("WHummusMultiModBalancing", "1.6.10", "85A3AB89A7BA66FDDCF7A6FA934BC3365B14C9A0"))
                    DeduplicateSheaths(module);
                break;
            case "RagnarokOfRedemptionAPI" when Has("Redemption", "0.8.0.5090") || Has("Redemption", "0.8.0.5100"):
                AdaptElements(module);
                Redirect("Redemption", "Items.Usable.Summons.NebSummon", "Items.Usable.Summons.CosmicLocket");
                Redirect("Redemption", "Items.Weapons.HM.Melee.BlindJustice", "Items.Weapons.PostML.Melee.BlindJustice");
                break;
            default:
                if (!CloneContracts.Reviewed.ContainsKey(name!)) return code;
                break;
        }
        using var result = new MemoryStream();
        bool clone = CloneContracts.Reviewed.ContainsKey(name!);
        try {
            if (clone) CloneContracts.Apply(module, name!);
            module.Write(result);
        }
        catch (Exception ex) when (clone && name != "InfernalEclipseAPI") {
            Log("Clone/" + name, "disabled: " + ex.Message);
            return code;
        }
        if (clone) Log("Clone/" + name, "active");
        if (!clone || name == "InfernalEclipseAPI") Log(name!, "active");
        return result.ToArray();
    }

    // The title screen can still render the previous player during unload.
    // Runtime detours may already have been disposed by the time this happens.
    private static void GuardWeaponRenderer(ModuleDefinition module)
    {
        var type = module.GetType("WeaponOutLite.Common.Players.WeaponOutPlayerRenderer");
        foreach (bool getter in new[] { true, false }) {
            string method = getter ? "get_IsShowingHeldItem" : "set_IsShowingHeldItem";
            using var il = new ILContext(type.Methods.Single(m => m.Name == method));
            il.Invoke(context => {
                var c = new ILCursor(context);
                if (!c.TryGotoNext(i => i.MatchLdsfld("WeaponOutLite.WeaponOutLite", "ClientConfig")))
                    throw new InvalidProgramException(method);
                var field = (FieldReference)c.Next!.Operand;
                c.Index = 0;
                var original = c.DefineLabel();
                c.Emit(OpCodes.Ldsfld, field);
                c.Emit(OpCodes.Brtrue, original);
                if (getter) c.Emit(OpCodes.Ldc_I4_0);
                c.Emit(OpCodes.Ret);
                c.MarkLabel(original);
            });
        }
        Log("WeaponOutLite/ClientConfig", "active");
    }

    // Both mods replace the same getters without an orig delegate. Their pinned
    // implementations return identical constants (6 and 14). Leave WHummus in charge.
    private static void DeduplicateSheaths(ModuleDefinition module)
    {
        const string id = "Thorium/SheathMultipliers";
        const string type = "InfernalEclipseAPI.Core.Systems.Hooks.ILItemChanges.ThoriumItemHooks.SheathNerfHooks";
        var load = module.GetType(type)?.Methods.SingleOrDefault(m => m.Name == "Load" && !m.HasParameters);
        if (load?.HasBody != true || load.ReturnType.MetadataType != MetadataType.Void || load.Body.HasExceptionHandlers) {
            Log(id, "disabled: unexpected Load signature");
            return;
        }
        using var il = new ILContext(load);
        il.Invoke(context => {
            var c = new ILCursor(context);
            if (!c.TryGotoNext(i => i.MatchStfld(type, "leatherSheathHook")) ||
                !c.TryGotoNext(i => i.MatchStfld(type, "titanSheathHook")) ||
                !c.TryGotoNext(i => i.MatchRet())) {
                Log(id, "disabled: unexpected hook layout");
                return;
            }
            c.Index = 0;
            c.Emit(OpCodes.Ret);
            Log(id, "active owner=WHummusMultiModBalancing leather=6 titan=14");
        });
    }

    private static void AdaptElements(ModuleDefinition module)
    {
        int calls = 0, roots = 0;
        foreach (var method in module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody &&
                     m.DeclaringType.Namespace == "RagnarokOfRedemptionAPI.Content.Items.Accessories")) {
            using var il = new ILContext(method);
            il.Invoke(context => {
                var c = new ILCursor(context);
                while (c.TryGotoNext(i => i.Operand is MethodReference {
                    DeclaringType.FullName: "Redemption.Globals.ElementID", Name: "HasElementItem" or "HasElement"
                } m && m.Parameters.Count is 2 or 3 && m.Parameters[0].ParameterType.FullName == "Terraria.Item")) {
                    var old = (MethodReference)c.Next!.Operand;
                    var updated = new MethodReference("HasElement", module.TypeSystem.Boolean, old.DeclaringType);
                    foreach (var p in old.Parameters) updated.Parameters.Add(new ParameterDefinition(p.ParameterType));
                    c.MoveAfterLabels();
                    // The new overload reads Main.LocalPlayer when checkPlayerEffects is true.
                    if (old.Parameters.Count == 2) {
                        updated.Parameters.Add(new ParameterDefinition(module.TypeSystem.Boolean));
                        c.Emit(OpCodes.Ldc_I4_1);
                    }
                    c.Emit(OpCodes.Ldsfld, typeof(Terraria.Main).GetField("dedServ")!);
                    c.Emit(OpCodes.Ldc_I4_0);
                    c.Emit(OpCodes.Ceq);
                    c.Emit(OpCodes.And);
                    updated.Parameters.Add(new ParameterDefinition(module.TypeSystem.Boolean));
                    c.Emit(OpCodes.Ldc_I4_0); // ignoreRemoval
                    c.Next!.Operand = updated;
                    c.Index++;
                    calls++;
                }
                c.Index = 0;
                if (!c.TryGotoNext(i => i.MatchDup(), i => i.MatchLdcI4(1),
                        i => i.MatchStfld("Redemption.Globals.Players.BuffPlayer", "eldritchRoot"))) return;
                var field = (FieldReference)c.Next!.Next.Next.Operand;
                var player = new TypeReference("Redemption.Items.Accessories.PreHM", "EldritchRootEnchantPlayer",
                    module, field.DeclaringType.Scope);
                var template = method.Body.Instructions.Select(i => i.Operand).OfType<GenericInstanceMethod>()
                    .First(m => m.Name == "GetModPlayer" && m.Parameters.Count == 0);
                var get = new GenericInstanceMethod(template.ElementMethod);
                get.GenericArguments.Add(player);
                c.RemoveRange(3);
                c.Emit(OpCodes.Ldarg_1);
                c.Emit(OpCodes.Callvirt, get);
                c.Emit(OpCodes.Ldc_I4_1);
                c.Emit(OpCodes.Stfld, new FieldReference("Active", module.TypeSystem.Boolean, player));
                roots++;
            });
        }
        if (calls != 9 || roots != 1) throw new InvalidProgramException($"Unexpected element sites {calls}/{roots}");
    }

    private static void Getter(TypeDefinition type, string name, TypeReference result, Instruction constant)
    {
        const Mono.Cecil.MethodAttributes flags = Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Virtual |
            Mono.Cecil.MethodAttributes.HideBySig | Mono.Cecil.MethodAttributes.SpecialName;
        var method = new MethodDefinition("get_" + name, flags, result);
        method.Body.Instructions.Add(constant);
        method.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
        type.Methods.Add(method);
        type.Properties.Add(new PropertyDefinition(name, Mono.Cecil.PropertyAttributes.None, result) { GetMethod = method });
    }
}
#endif
