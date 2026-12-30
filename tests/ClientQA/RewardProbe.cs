using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;
using Terraria.Localization;

namespace ClientQA;

internal static class RewardProbe
{
    internal static void Verify(Action<string> log)
    {
        Mod mod = ModLoader.GetMod("IEoRP");
        int Id(string name) => mod.Find<ModItem>(name).Type;
        var weapons = new List<string> { "EclipseScepter", "Meridian", "Parallax", "WatcherStaff", "CoronaDisc" };
        if (ModLoader.HasMod("ThoriumMod")) weapons.AddRange(["AstralLyre", "Solace"]);
        if (ModLoader.HasMod("CalamityMod")) weapons.Add("UmbraFang");
        if (ModLoader.HasMod("Redemption")) weapons.Add("EclipseOrrery");
        if (ModLoader.HasMod("SOTS")) weapons.Add("Eventide");
        string[] pieces = ["ZenithVisor", "ZenithPlate", "ZenithTreads"];
        var armor = pieces.Select(name => new Item(Id(name))).ToArray();
        if (armor[0].headSlot < 1 || armor[1].bodySlot < 1 || armor[2].legSlot < 1 ||
            !armor[0].ModItem.IsArmorSet(armor[0], armor[1], armor[2]) ||
            armor[0].ModItem.IsArmorSet(armor[0], armor[1], new Item()))
            throw new Exception("Invalid Zenith equip slots or set");

        foreach (var name in weapons) {
            Item item = new(Id(name));
            if (item.damage <= 0 || item.shoot <= ProjectileID.None || item.DamageType == DamageClass.Default)
                throw new Exception("Missing weapon stats for " + name);
            Projectile shot = new();
            shot.SetDefaults(item.shoot);
            if (!shot.friendly || shot.hostile || shot.DamageType == DamageClass.Default)
                throw new Exception("Invalid shot for " + name);
            log($"Weapon {item.Name} {item.DamageType.FullName} -> {shot.DamageType.FullName}");
        }

        void CheckPool(IEnumerable<IItemDropRule> rules, bool normal)
        {
            var rates = new List<DropRateInfo>();
            foreach (var rule in rules) rule.ReportDroprates(rates, new DropRateInfoChainFeed(1));
            void Check(string name, float expected)
            {
                var entries = rates.Where(x => x.itemId == Id(name) &&
                    (!normal || x.conditions?.Any(c => c is Conditions.NotExpert) == true)).ToList();
                if (entries.Count != 1 || Math.Abs(entries[0].dropRate - expected) > .0001f)
                    throw new Exception($"Invalid reward {name}, normal={normal}, rates={string.Join(",", entries.Select(x => x.dropRate))}");
            }
            foreach (var name in weapons) Check(name, 1f / weapons.Count);
            foreach (var name in pieces) Check(name, 1f / pieces.Length);
            Check("SoulOfTheInfernalPantheon", 1f);
        }
        CheckPool(Main.ItemDropsDB.GetRulesForNPCID(mod.Find<ModNPC>("PantheonBoss").Type, false), true);
        CheckPool(Main.ItemDropsDB.GetRulesForItemID(Id("PantheonBag")), false);

        foreach (var pool in new[] { weapons.ToArray(), pieces }) {
            foreach (string name in pool) {
                var others = pool.Where(x => x != name).Select(Id).ToHashSet();
                if (!Main.recipe.Take(Recipe.numRecipes).Any(r => r.createItem.type == Id(name) &&
                    r.requiredTile.Contains(TileID.LunarCraftingStation) && r.requiredItem.Count == 1 &&
                    r.acceptedGroups.Any(g => RecipeGroup.recipeGroups[g].ValidItems.SetEquals(others))))
                    throw new Exception("No one-for-one exchange for " + name);
                if (Language.GetTextValue($"Mods.IEoRP.Items.{name}.DisplayName").StartsWith("Mods."))
                    throw new Exception("Missing name " + name);
            }
        }
        log($"Keeper rewards OK weapons={weapons.Count} armor={pieces.Length} classic+bag exchanges OK");
        Capture(weapons.Select(Id).ToArray(), armor, Id("PantheonRelic"));
        if (Environment.GetEnvironmentVariable("IEO_COMPARE_ICONS") == "1" &&
            ModLoader.TryGetMod("CalamityMod", out var calamity)) {
            string[] names = ["Exoblade", "HeavenlyGale", "Celestus", "CosmicImmaterializer", "SubsumingVortex",
                "Photoviscerator", "ProvidenceRelic", "YharonRelic", "CalamitasRelic", "StormWeaverRelic"];
            Capture(names.Select(name => calamity.Find<ModItem>(name).Type).ToArray(), armor, Id("PantheonRelic"), true);
        }
    }

    private static void Capture(int[] weapons, Item[] armor, int relic, bool compare = false)
    {
        var device = Main.instance.GraphicsDevice;
        var previous = device.GetRenderTargets();
        using var target = new RenderTarget2D(device, 980, 380, false, SurfaceFormat.Color, DepthFormat.None,
            0, RenderTargetUsage.PreserveContents);
        var batch = Main.spriteBatch;
        try {
            device.SetRenderTarget(target);
            device.Clear(new Color(16, 11, 33));
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            try {
                var pixel = TextureAssets.MagicPixel.Value;
                void Icon(int type, int x, int y, float scale)
                {
                    Main.instance.LoadItem(type);
                    var sprite = TextureAssets.Item[type].Value;
                    Rectangle frame = Main.itemAnimations[type]?.GetFrame(sprite) ?? sprite.Bounds;
                    if (compare) scale = Math.Min(2f, 124f / Math.Max(frame.Width, frame.Height));
                    batch.Draw(sprite, new Vector2(x, y), frame, Color.White, 0, frame.Size() * .5f, scale, 0, 0);
                }
                for (int i = 0; i < weapons.Length; i++) {
                    int x = 340 + (i % 5) * 140, y = 110 + i / 5 * 160;
                    batch.Draw(pixel, new Rectangle(x - 64, y - 68, 128, 136), new Color(40, 29, 65));
                    batch.Draw(pixel, new Rectangle(x - 18, y + 67, 36, 2), new Color(221, 147, 67));
                    Icon(weapons[i], x, y, 1.5f);
                }
                Icon(relic, 132, 108, 2.5f);
                for (int i = 0; i < armor.Length; i++) Icon(armor[i].type, 54 + i * 78, 286, 2);
            }
            finally { batch.End(); }
        }
        finally { device.SetRenderTargets(previous); }
        using (var stream = File.Create(Path.Combine(Main.SavePath, compare ? "ReferenceInventory.png" : "KeeperRewards.png")))
            target.SaveAsPng(stream, target.Width, target.Height);

        if (ModLoader.HasMod("CalamityMod")) return;
        try {
            device.SetRenderTarget(target);
            device.Clear(new Color(30, 26, 48));
            var dummy = new Player { isDisplayDollOrInanimate = true, direction = 1 };
            for (int slot = 0; slot < 3; slot++) dummy.armor[slot] = armor[slot];
            dummy.head = armor[0].headSlot;
            dummy.body = armor[1].bodySlot;
            dummy.legs = armor[2].legSlot;
            dummy.PlayerFrame();
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            try {
                int[] poses = [0, 1, 3, 5, 9, 14];
                for (int i = 0; i < poses.Length; i++) {
                    dummy.bodyFrame.Y = 56 * poses[i];
                    dummy.legFrame.Y = poses[i] < 5 ? 0 : 56 * poses[i];
                    Main.PlayerRenderer.DrawPlayer(Main.Camera, dummy,
                        Main.screenPosition + new Vector2(70 + 160 * i, 246), 0, Vector2.Zero, 0, 4);
                }
            }
            finally { batch.End(); }
        }
        finally { device.SetRenderTargets(previous); }
        using var file = File.Create(Path.Combine(Main.SavePath, "Zenith.png"));
        target.SaveAsPng(file, target.Width, target.Height);
    }
}
