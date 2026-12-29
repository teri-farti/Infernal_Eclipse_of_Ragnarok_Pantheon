using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ClientQA;

// Runs only in the runner's disposable .wld/.twld pair, never the active profile.
public sealed partial class WorldProbe
{
    private readonly bool references = Environment.GetEnvironmentVariable("IEO_REFERENCE_FIGHTS") == "1";
    private string? pendingFrame;
    private static readonly string[] Fights = {
        "CalamityMod/DevourerofGodsHead", "CalamityMod/AresBody",
        "NoxusBoss/NamelessDeityBoss", "NoxusBoss/AvatarOfEmptiness"
    };
    private int observed, confirmed;
    private Vector2 observationPoint;

    private void ReferenceTick()
    {
        if (survey != null) {
            SurveyTick();
            return;
        }
        // Replay the actual mod publishers without simulating a connection
        // failure or touching a live network session. Vault also logs a WARN.
        if (ticks == 125) {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            ModLoader.GetMod("InfernumMode").Code.GetType(
                "InfernumMode.Core.GlobalInstances.Players.MultiplayerWarningPlayer", true)!
                .GetProperty("DisplayMessageTimer", flags)!.SetValue(null, 1);
            ModLoader.GetMod("InnoVault").Code.GetType("InnoVault.GameSystem.VaultLoadingProgress", true)!
                .GetMethod("EmitTimeoutWarning", flags)!.Invoke(null, null);
            Log("Replayed Infernum and VaultNet entry notices");
        }
        if (ticks == 240) pendingFrame = "entry";
        if (ticks < 300) return;
        const int length = 1650;
        int index = (ticks - 300) / length, age = (ticks - 300) % length;
        if (index >= Fights.Length) {
            if (index == Fights.Length && age == 0) {
                Log($"Observed {confirmed}/{Fights.Length} encounters, ticks={ticks}");
                Log(confirmed == Fights.Length && ModLoader.Mods.Length == 90 ? "PASS" : "FAIL");
                Main.instance.Exit();
            }
            return;
        }
        var player = Main.LocalPlayer;
        if (ticks == 300) {
            observationPoint = player.Center - new Vector2(0, 960);
            Main.mapStyle = 0;
        }
        // Keep the fight near the surface to exercise off-map positional audio.
        Main.hideUI = age >= 260;
        player.immune = true;
        player.immuneTime = 90;
        player.immuneNoBlink = true;
        player.hurtCooldowns[ImmunityCooldownID.Bosses] = 90;
        player.statLife = player.statLifeMax2;
        player.velocity = Vector2.Zero;
        player.Center = observationPoint;
        player.fallStart = (int)(player.position.Y / 16);
        if (age == 0) {
            observed = 0;
            var boss = ModContent.Find<ModNPC>(Fights[index]);
            bossSlot = NPC.NewNPC(player.GetSource_Misc("ReferenceQA"), (int)player.Center.X + 280,
                (int)player.Center.Y - 230, boss.Type, Target: player.whoAmI);
            Log($"Spawn {Fights[index]} slot={bossSlot} at {player.Center}");
        }
        if (age >= 1500) {
            if (age == 1500) {
                if (observed >= 3) confirmed++;
                foreach (var n in Main.ActiveNPCs)
                    if (!n.townNPC && !n.friendly) n.active = false;
                foreach (var p in Main.ActiveProjectiles)
                    if (!p.friendly) p.active = false;
            }
            return;
        }
        if (age is 60 or 180 or 330 or 470 or 625 or 740 or 790 or 870 or 940 or 1020 or 1110 or 1260 or 1420) {
            var n = Main.npc[bossSlot];
            var key = Fights[index].Split('/')[1];
            if (age >= 1020 && n.active && n.ModNPC?.Name == key && !player.dead) observed++;
            Log($"{key} {age} active={n.active} state={n.ModNPC?.Name} offset={n.Center - player.Center} dead={player.dead} projectiles={Main.projectile.Count(p => p.active && p.hostile)}");
            pendingFrame = $"{key}-{age:0000}";
        }
    }
}
