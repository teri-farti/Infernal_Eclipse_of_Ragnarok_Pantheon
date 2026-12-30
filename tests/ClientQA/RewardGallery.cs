using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace ClientQA;

public sealed partial class WorldProbe
{
    private static readonly string[] Arsenal = ["Meridian", "Parallax", "EclipseScepter", "WatcherStaff",
        "CoronaDisc", "UmbraFang", "AstralLyre", "Solace", "EclipseOrrery", "Eventide"];
    private int fired;
    private int placed;
    private bool setActive;
    private bool watcherActive;

    // Only reached on the explicitly opted-in, unattended disposable world.
    private void RewardTick(Player player, Mod pack)
    {
        int x = Main.spawnTileX, y = Main.spawnTileY - 38;
        player.Bottom = new Vector2(x * 16, y * 16);
        player.velocity = Vector2.Zero;
        Item Get(string name) => new(pack.Find<ModItem>(name).Type);
        if (ticks == 1) {
            fired = placed = 0;
            setActive = false;
            Main.mapStyle = 0;
            Main.time = 15000;
            Main.dayTime = true;
            player.armor[0] = Get("ZenithVisor");
            player.armor[1] = Get("ZenithPlate");
            player.armor[2] = Get("ZenithTreads");
            for (int i = 0; i < Arsenal.Length; i++) player.inventory[i] = Get(Arsenal[i]);
            for (int u = -10; u <= 10; u++) Main.tile[x+u, y].ResetToType(TileID.ObsidianBrick);
            foreach (var (name, left) in new[] { ("PantheonRelic", x-7), ("Infernum_IEoRP_PantheonRelic", x+4) }) {
                int tile = Get(name).createTile;
                var origin = TileObjectData.GetTileData(tile, 0).Origin;
                WorldGen.PlaceTile(left + origin.X, y - 4 + origin.Y, tile, true, true, player.whoAmI);
                if (Main.tile[left, y-4].TileType != tile) throw new InvalidDataException("Failed to place " + name);
                Log("Placed " + name);
                placed++;
            }
        }
        if (ticks == 100) {
            if (string.IsNullOrEmpty(player.setBonus)) throw new InvalidDataException("Set bonus missing");
            Log("Armor " + player.setBonus);
            setActive = true;
        }
        int index = (ticks - 120) / 42;
        if (ticks >= 120 && index < Arsenal.Length && (ticks - 120) % 42 == 0) {
            player.selectedItem = index;
            var weapon = player.inventory[index];
            if (!weapon.ModItem.CanUseItem(player)) throw new InvalidDataException("Can't use " + weapon.Name);
            var shot = new Terraria.DataStructures.EntitySource_ItemUse_WithAmmo(player, weapon,
                weapon.useAmmo == AmmoID.Arrow ? ItemID.WoodenArrow : ItemID.None);
            Vector2 speed = new Vector2(.92f, -.39f) * weapon.shootSpeed;
            if (weapon.ModItem.Shoot(player, shot, player.Center, speed, weapon.shoot, weapon.damage, weapon.knockBack))
                Projectile.NewProjectile(shot, player.Center, speed, weapon.shoot, weapon.damage, weapon.knockBack, player.whoAmI);
            int count = 0;
            foreach (var p in Main.ActiveProjectiles)
                if (p.owner == player.whoAmI && p.type == weapon.shoot) count++;
            if (count < 1) throw new InvalidDataException("Missing projectile for " + weapon.Name);
            Log($"{weapon.Name} {weapon.DamageType.FullName} projectiles={count}");
            fired++;
        }
        if (ticks >= 120 && index < Arsenal.Length && (ticks - 120) % 42 == 11) pendingFrame = Arsenal[index];
        if (ticks == 555) {
            player.inventory[0].TurnToAir();
            player.selectedItem = 0;
            Main.GameZoomTarget = 1.8f;
        }
        if (ticks == 575) {
            int pact = pack.Find<ModBuff>("WatchersPact").Type;
            watcherActive = player.HasBuff(pact) && player.ownedProjectileCounts[pack.Find<ModProjectile>("SunWatcher").Type] > 0;
            player.ClearBuff(pact);
        }
        if (ticks == 620) pendingFrame = "relics";
        if (ticks == 645) {
            // Exercise the standalone gold sheet in the same disposable client.
            pack.Code.GetType("IEoRP.Core.CrossModRefs", true)!.GetField("Relic", Hidden)!.SetValue(null, null);
        }
        if (ticks == 675) pendingFrame = "gold";
        if (ticks == 705) {
            Log(fired == Arsenal.Length && placed == 2 && setActive && watcherActive
                ? "PASS" : $"FAIL fired={fired} placed={placed} set={setActive} watcher={watcherActive}");
            Main.instance.Exit();
        }
    }
}
