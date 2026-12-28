using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace ClientQA;

public sealed class WorldProbe : ModSystem
{
    private readonly string folder = Environment.GetEnvironmentVariable("IEO_SOLO_SAVE") ?? "";
    private int frames, ticks;
    private bool started;
    private void Log(string message) => File.AppendAllText(Path.Combine(folder, "solo.txt"), message + "\n");

    public override void PostSetupContent()
    {
        if (Main.dedServ || folder.Length == 0 || Path.GetFullPath(Main.SavePath) != Path.GetFullPath(folder)) return;
        if (typeof(Mod).Assembly.GetType("Terraria.ModLoader.Logging")?
                .GetProperty("LogPath", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is string log)
            File.WriteAllText(Path.Combine(folder, "client-log.txt"), Path.GetFileName(log));
        Main.OnPostDraw += Frame;
    }

    public override void Unload() => Main.OnPostDraw -= Frame;

    private void Frame(GameTime time)
    {
        Main.instance.Window.Title = "[QA / SoloQA] Automated test · Не играть";
        if (started || !Main.gameMenu || Main.menuMode != 0 || ++frames < 30) return;
        started = true;
        var file = PlayerFileData.CreateAndSave(new Player { name = "SoloQA", statLifeMax = 500, statLife = 500 });
        Player.GetFileData(file.Path, false).SetAsActive();
        WorldFile.GetAllMetadata(Path.Combine(folder, "Worlds", "SoloQA.wld"), false).SetAsActive();
        Log($"Loading mods={ModLoader.Mods.Length}");
        Main.menuMode = 10;
        WorldGen.playWorld();
    }

    public override void PostUpdateEverything()
    {
        if (!started || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || !Main.LocalPlayer.active) return;
        if (++ticks != 300) return;
        int core = ModLoader.GetMod("IEoRP").Find<ModItem>("PantheonEclipseCore").Type;
        var recipes = Main.recipe.Take(Recipe.numRecipes).Where(r => !r.Disabled && r.createItem.type == core).ToArray();
        int seals = recipes.Length == 1 ? recipes[0].requiredItem.Count(i =>
            i.ModItem?.Mod.Name == "IEoRP" && i.ModItem.Name.EndsWith("Seal", StringComparison.Ordinal)) : -1;
        Log((string)ModLoader.GetMod("IEoOC").Call("WorldAudit"));
        Log($"recipes={recipes.Length} seals={seals} ticks={ticks}");
        try {
            var item = new Item(ModLoader.GetMod("SOTS").Find<ModItem>("ChallengerRing").Type);
            var copy = item.Clone();
            CheckArray(item.ModItem, copy.ModItem, "GemDisabled");
            var global = ModLoader.GetMod("Redemption").GetContent<GlobalItem>().Single(g => g.Name == "ElementalItem");
            CheckArray(global, global.Clone(item, copy), "AddElement");
            foreach (var (mod, name, field) in new[] {
                ("Daybreak", "ItemDataProviderImpl", "<DataProviders>k__BackingField"),
                ("ImproveGame", "ImprovePrefixItem", "Prefixs")
            }) {
                var instance = ModLoader.GetMod(mod).GetContent<GlobalItem>().Single(g => g.Name == name);
                CheckSeparate(instance, instance.Clone(item, copy), field);
            }
            foreach (var (mod, name, field) in new[] {
                ("ImproveGame", "LiquidWand", "CanInfiniteUse"),
                ("ImproveGame", "SpaceWand", "_syncRunner"),
                ("ImproveGame", "CreateWand", "_cachedMaterialSources"),
                ("InfernumMode", "SakuraBloom", "LoveSparkles")
            }) {
                var source = new Item(ModLoader.GetMod(mod).Find<ModItem>(name).Type);
                var clone = source.Clone();
                CheckSeparate(source.ModItem, clone.ModItem, field);
                if (name == "LiquidWand") CheckSeparate(source.ModItem, clone.ModItem, "_syncRunner");
            }
            var badIcons = ModLoader.Mods.Where(m => m.Name is not ("ModLoader" or "ClientQA") &&
                (m.SmallModIcon?.IsLoaded != true || m.SmallModIcon.Value.Width != 30 || m.SmallModIcon.Value.Height != 30 ||
                 m.ModIcon?.IsLoaded != true || m.ModIcon.Value.Width != 80 || m.ModIcon.Value.Height != 80)).ToArray();
            if (badIcons.Length > 0) throw new InvalidDataException("Icons " + string.Join(", ", badIcons.Select(m => m.Name)));
            Log("verified both icon sizes");
            foreach (int i in new[] { 12, 13, 14, 24, 25, 55, 225, 226, 227, 277, 278, 279 }) {
                Main.instance.LoadBackground(i);
                if (Main.backgroundWidth[i] <= 0 || Main.backgroundHeight[i] <= 0)
                    throw new InvalidDataException("Uninitialized background dimensions " + i);
            }
            Log("verified 12 background sizes");
            CheckWeaponOutUnload();
            if (seals == 13 && ModLoader.Mods.Length == 90) Log("PASS");
        }
        catch (Exception ex) { Log("FAIL " + ex); }
        Main.instance.Exit();
    }

    private void CheckWeaponOutUnload()
    {
        var code = ModLoader.GetMod("WeaponOutLite").Code;
        var field = code.GetType("WeaponOutLite.WeaponOutLite", true)!
            .GetField("ClientConfig", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        var renderer = code.GetType("WeaponOutLite.Common.Players.WeaponOutPlayerRenderer", true)!;
        var visible = renderer.GetProperty("IsShowingHeldItem")!;
        ModPlayer? player = null;
        foreach (var m in Main.LocalPlayer.ModPlayers)
            if (m.GetType() == renderer) { player = m; break; }
        if (player == null) throw new InvalidDataException("Missing WeaponOutLite renderer");
        object config = field.GetValue(null) ?? throw new InvalidDataException("No WeaponOutLite config in game");
        bool before = (bool)visible.GetValue(player)!;
        try {
            field.SetValue(null, null);
            visible.SetValue(player, true);
            if ((bool)visible.GetValue(player)!) throw new InvalidDataException("Weapon drawn after unload");
        }
        finally { field.SetValue(null, config); }
        if (before != (bool)visible.GetValue(player)!) throw new InvalidDataException("Weapon state changed");
        Log("WeaponOutLite null config during unload OK");
    }

    private void CheckSeparate(object source, object copy, string name)
    {
        var type = source.GetType();
        while (type != null) {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) { type = type.BaseType; continue; }
            if (field.GetValue(copy) == null || ReferenceEquals(field.GetValue(source), field.GetValue(copy)))
                throw new InvalidDataException(name);
            Log($"independent clone {source.GetType().Name}.{name}");
            return;
        }
        throw new MissingFieldException(name);
    }

    private void CheckArray(object source, object copy, string name)
    {
        var field = source.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        if (field.GetValue(source) is not bool[] a || field.GetValue(copy) is not bool[] b ||
            ReferenceEquals(a, b) || !a.SequenceEqual(b)) throw new InvalidDataException(name);
        Log($"independent clone {source.GetType().Name}.{name}");
    }
}
