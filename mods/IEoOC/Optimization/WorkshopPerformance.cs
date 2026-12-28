using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria.DataStructures;

namespace IEoOC.Optimization;

// Private methods are specific to the inspected Workshop releases. Other versions keep their original code.
public sealed class WorkshopPerformance : ModSystem
{
    private const BindingFlags Methods = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int eatingTicks;

    public override void PostSetupContent()
    {
        if (SafeBootGuard.Safe) return;
        WorkshopUI.Install();
        if (ModLoader.TryGetMod("MagicStorage", out var storage) && storage.Version == new Version(0, 7, 0, 11)) {
            SafeDetourManager.Add("Perf/StorageTimers", () => StorageTimers(storage));
            if (!Main.dedServ)
                foreach (string module in new[] { "UseInventoryModule", "UseInventoryNoFavoritesModule" })
                    SafeDetourManager.Add("Perf/" + module, () => StorageInventory(storage, module));
        }
        if (Main.dedServ) return;
        if (ModLoader.TryGetMod("Lights", out var lights) && lights.Version == new Version(1, 5))
            SafeDetourManager.Add("Perf/Bloom", () => Bloom(lights));
        if (ModLoader.TryGetMod("Luminance", out var luminance) && luminance.Version == new Version(1, 0, 14))
            SafeDetourManager.Add("Perf/EmptyParticleBatches", () => EmptyBatches(luminance));
        if (ModLoader.TryGetMod("RecipeBrowser", out var browser) && browser.Version == new Version(0, 12, 0, 3))
            SafeDetourManager.Add("Perf/RecipeGrid", () => RecipeGrid(browser));
    }

    public override void OnWorldUnload() => eatingTicks = 0;

    private static Action StorageInventory(Mod mod, string module)
    {
        var type = mod.Code.GetType("MagicStorage.Modules." + module, true)!;
        var types = type.GetField("types", Methods)!;
        var stacks = type.GetField("stacks", Methods)!;
        var favorites = type.GetField("favorited", Methods);
        if (types.FieldType != typeof(int[]) || stacks.FieldType != typeof(int[]) ||
            module == "UseInventoryNoFavoritesModule" && favorites?.FieldType != typeof(bool[]))
            throw new InvalidProgramException("Changed storage inventory layout");
        return new ILHook(type.GetMethod("PreUpdateUI", Methods, Type.EmptyTypes)!, il => {
            var c = new ILCursor(il);
            var original = c.Next!;
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldfld, types);
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldfld, stacks);
            if (favorites == null) c.Emit(OpCodes.Ldnull);
            else {
                c.Emit(OpCodes.Ldarg_0);
                c.Emit(OpCodes.Ldfld, favorites);
            }
            c.EmitDelegate<Func<int[], int[], bool[]?, bool>>(InventoryChanged);
            c.Emit(OpCodes.Brtrue, original);
            c.Emit(OpCodes.Ret);
        }).Dispose;
    }

    // Compare against the module's own snapshot. Changes must go through its original
    // code, which builds and hands off a fresh set of affected recipes to refresh workers.
    private static bool InventoryChanged(int[] types, int[] stacks, bool[]? favorites)
    {
        var player = Main.LocalPlayer;
        if (types.Length < 98 || stacks.Length < 98 || favorites is { Length: < 98 }) return true;
        return Changed(player.inventory, 0, 58) || player.useVoidBag() && Changed(player.bank4.item, 58, 40);

        bool Changed(Item[] items, int offset, int count)
        {
            for (int i = 0; i < count; i++) {
                var item = items[i];
                int slot = i + offset;
                if (types[slot] != item.type || stacks[slot] != item.stack ||
                    favorites != null && favorites[slot] != item.favorited) return true;
            }
            return false;
        }
    }

    // StorageWorld.PostUpdateEverything only advances a delayed pickup sound. The only
    // writer is AskToEatItem(duration), which stores duration + 10 and counts down to -1.
    private static Action StorageTimers(Mod mod)
    {
        var center = mod.Code.GetType("MagicStorage.Components.TEStorageCenter", true)!;
        var ask = center.GetMethod("AskToEatItem", Methods, [typeof(int)])!;
        var update = center.GetMethod("UpdateItemEatingTime", Methods, Type.EmptyTypes)!;
        var post = mod.Code.GetType("MagicStorage.Common.Systems.StorageWorld", true)!
            .GetMethod("PostUpdateEverything", Methods, Type.EmptyTypes)!;
        var tick = (Action)typeof(WorkshopPerformance).GetMethod(nameof(StorageTick), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(center).Invoke(null, [update])!;
        var track = new ILHook(ask, il => {
            var c = new ILCursor(il);
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Action<int>>(duration => eatingTicks = Math.Max(eatingTicks, duration + 11));
        });
        try {
            var hook = new ILHook(post, il => {
                if (il.Body.Instructions.Count(i => i.MatchCallOrCallvirt(center, update.Name)) != 1)
                    throw new InvalidProgramException("Changed storage timer loop");
                var c = new ILCursor(il);
                c.EmitDelegate(tick);
                c.Emit(OpCodes.Ret);
            });
            return () => { hook.Dispose(); track.Dispose(); eatingTicks = 0; };
        }
        catch { track.Dispose(); throw; }
    }

    private static Action StorageTick<T>(MethodInfo method) where T : TileEntity
    {
        var advance = method.CreateDelegate<Action<T>>();
        return () => {
            if (eatingTicks <= 0) return;
            eatingTicks--;
            foreach (var entity in TileEntity.ByPosition.Values)
                if (entity is T center) advance(center);
        };
    }

    // Keep populated slots while hidden. Run immediately on open or recipe count change.
    // The parent Update still processes pending queries, keybinds and favorites.
    private static Action RecipeGrid(Mod mod)
    {
        var browser = mod.Code.GetType("RecipeBrowser.RecipeBrowserUI", true)!;
        var catalogue = mod.Code.GetType("RecipeBrowser.RecipeCatalogueUI", true)!;
        var instance = browser.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        var visible = browser.GetProperty("ShowRecipeBrowser", Methods)!.GetMethod!;
        var slots = catalogue.GetField("recipeSlots", Methods)!;
        var grid = catalogue.GetMethod("UpdateGrid", Methods, Type.EmptyTypes)!;
        return new ILHook(grid, il => {
            var c = new ILCursor(il);
            var original = c.Next!;
            c.Emit(OpCodes.Ldsfld, instance);
            c.Emit(OpCodes.Callvirt, visible);
            c.Emit(OpCodes.Brtrue, original);
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldfld, slots);
            c.EmitDelegate<Func<System.Collections.ICollection, bool>>(items => items.Count == Recipe.numRecipes);
            c.Emit(OpCodes.Brfalse, original);
            c.Emit(OpCodes.Ret);
        }).Dispose;
    }

    private static Action EmptyBatches(Mod mod)
    {
        var manager = mod.Code.GetType("Luminance.Core.Graphics.ParticleManager", true)!;
        return new ILHook(manager.GetMethod("DrawParticles", Methods)!, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.MatchCallvirt<SpriteBatch>("Begin"));
            c.GotoNext(i => i.OpCode == OpCodes.Ldloca_S || i.OpCode == OpCodes.Ldloca,
                i => i.Operand is MethodReference { Name: "get_Value" } m && m.DeclaringType.FullName.Contains("BlendState"));
            var pair = (VariableDefinition)c.Next!.Operand;
            var value = (MethodReference)c.Next.Next.Operand;
            c.GotoNext(MoveType.After, i => i.MatchCallvirt<SpriteBatch>("End"));
            var after = c.Next!;
            c.Index = 0;
            c.GotoNext(MoveType.After, i => i.MatchStloc(pair.Index));
            c.Emit(OpCodes.Ldloca, pair);
            c.Emit(OpCodes.Call, value);
            c.EmitDelegate<Func<System.Collections.ICollection, bool>>(items => items.Count == 0);
            c.Emit(OpCodes.Brtrue, after);
        }).Dispose;
    }

    private static int MipOffset() => AdaptiveBossPerfController.Budget.ReduceBloom ? 1 : 0;

    private static Action Bloom(Mod mod)
    {
        var owner = mod.Code.GetType("Lights.Lights", true)!;
        return new ILHook(owner.GetMethod("UseBloom", Methods)!, il => {
            // Shift all five mip accesses and both dimension calculations together.
            // Reuse the smaller targets at their native indices, never resize the world.
            var c = new ILCursor(il);
            c.GotoNext(MoveType.After, i => i.MatchCall(typeof(Math), "Clamp"));
            c.EmitDelegate<Func<int>>(MipOffset);
            c.Emit(OpCodes.Sub);
            int shifts = 0, indices = 0;
            while (c.TryGotoNext(i => i.OpCode == OpCodes.Shr)) {
                c.EmitDelegate<Func<int>>(MipOffset);
                c.Emit(OpCodes.Add);
                c.Index++;
                shifts++;
            }
            c.Index = 0;
            while (c.TryGotoNext(MoveType.After, i => i.MatchLdfld(owner, "bloomMipTargets"),
                i => i.MatchLdloc(out _))) {
                c.EmitDelegate<Func<int>>(MipOffset);
                c.Emit(OpCodes.Add);
                indices++;
            }
            if (shifts != 2 || indices != 5) throw new InvalidProgramException("Changed bloom mip chain");

            // Only the unshaded, opaque, full-size screen copy overwrites every pixel
            // unconditionally. Shader and additive passes keep their original clears.
            c.Index = 0;
            c.GotoNext(i => i.MatchLdarg(1), i => i.MatchCall<Color>("get_Black"),
                i => i.MatchCallvirt<GraphicsDevice>("Clear"), i => i.MatchLdsfld<Main>("spriteBatch"),
                i => i.MatchLdcI4(1), i => i.MatchLdsfld<BlendState>("Opaque"));
            c.RemoveRange(3);
        }).Dispose;
    }
}
