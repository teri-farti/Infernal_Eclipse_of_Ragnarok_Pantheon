using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ClientQA;

// Optional extension of --references in an isolated single-player save.
// Change health only. Never assign boss AI, phase numbers or animation clocks.
public sealed partial class WorldProbe
{
    private readonly string? survey = Environment.GetEnvironmentVariable("IEO_PHASE_SURVEY");
    private bool thresholdSet;
    private int lastStage = -1, stageAt, lastFrame, defeatedAt;
    private string? lastMove;
    private bool finishedSurvey;

    private void SurveyTick()
    {
        if (ticks < 180 || finishedSurvey) return;
        int age = ticks - 180;
        var player = Main.LocalPlayer;
        bool mechs = survey == "exo";
        if (age == 0) {
            observationPoint = player.Center - new Vector2(0, 770);
            Main.mapStyle = 0;
            Main.hideUI = true;
            string name = survey switch {
                "exo" => "CalamityMod/Draedon", "avatar" => "NoxusBoss/AvatarRift",
                "deity" => "NoxusBoss/NamelessDeityBoss", _ => throw new ArgumentException(survey)
            };
            NPC.NewNPC(player.GetSource_Misc("PhaseQA"), (int)observationPoint.X + 280,
                (int)observationPoint.Y - 200, ModContent.Find<ModNPC>(name).Type, Target: player.whoAmI);
            Log($"Survey {name}");
        }
        player.immune = player.immuneNoBlink = true;
        player.immuneTime = player.hurtCooldowns[ImmunityCooldownID.Bosses] = 90;
        player.statLife = player.statLifeMax2;
        player.velocity = Vector2.Zero;
        if (survey != "avatar" || age < 600) player.Center = observationPoint;
        player.fallStart = (int)(player.position.Y / 16);
        int phase = 0;
        string move = "";
        NPC? subject = null;
        if (mechs) {
            var manager = ModLoader.GetMod("WoTM").Code.GetType(
                "WoTM.Content.NPCs.ExoMechs.FightManagers.ExoMechFightStateManager", true)!;
            var stage = manager.GetProperty("CurrentPhase")!.GetValue(null);
            if (stage != null) phase = (int)stage.GetType().GetProperty("PhaseOrdering")!.GetValue(stage)!;
            if (age >= 180 && age % 60 == 0 && phase == 0 && lastStage <= 0) {
                var field = ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.World.CalamityWorld", true)!
                    .GetField("DraedonMechToSummon")!;
                field.SetValue(null, Enum.Parse(field.FieldType, "Prime"));
            }
            foreach (var n in Main.ActiveNPCs) {
                if (n.ModNPC?.Name is not ("AresBody" or "Artemis" or "Apollo" or "ThanatosHead")) continue;
                if (n.dontTakeDamage || n.life <= 1) continue;
                if (subject == null || n.life / (float)n.lifeMax < subject.life / (float)subject.lifeMax)
                    subject = n;
            }
            move = subject?.ModNPC?.Name ?? "Interlude";
        }
        else {
            foreach (var n in Main.ActiveNPCs) {
                if (n.ModNPC?.Name is not ("AvatarRift" or "AvatarOfEmptiness" or "NamelessDeityBoss")) continue;
                subject = n;
                var mod = n.ModNPC;
                bool rift = mod.Name == "AvatarRift";
                phase = rift ? 1 : (int)mod.GetType().GetProperty("CurrentPhase")!.GetValue(mod)!
                    + (survey == "avatar" ? 2 : 1);
                move = mod.GetType().GetProperty(rift ? "CurrentAttack" : "CurrentState")!.GetValue(mod)?.ToString() ?? "";
                break;
            }
        }
        int final = mechs ? 10 : survey == "avatar" ? 4 : 3;
        bool change = phase != lastStage;
        if (change) {
            stageAt = age;
            thresholdSet = false;
            if (lastStage == final && phase == 0) defeatedAt = age;
            lastStage = phase;
        }
        int elapsed = age - stageAt;
        if (change || move != lastMove || age % 300 == 0) {
            Log($"{survey} {age} P{phase} {move} hp={subject?.life} immune={subject?.dontTakeDamage} dead={player.dead}");
            lastMove = move;
        }
        if (change || age - lastFrame >= 125 || elapsed is 36 or 90 or 180) {
            lastFrame = age;
            pendingFrame = $"{survey}-{age:00000}-P{phase}";
        }
        if (!thresholdSet && subject is { dontTakeDamage: false, life: > 1 } && elapsed >= (mechs ? 475 : 710)) {
            float ratio = mechs ? phase switch { 1 or 2 => .66f, 3 or 6 => .36f, 4 or 7 or 9 => 0, _ => 1 }
                : phase == final ? 0 : .08f;
            if (!mechs && phase < final) {
                var property = subject.ModNPC.Name == "AvatarRift"
                    ? "TerminationLifeRatio" : $"Phase{phase + 1}LifeRatio";
                ratio = (float)subject.ModNPC.GetType().GetProperty(property)!.GetValue(null)! - .01f;
            }
            if (ratio == 0) {
                thresholdSet = true;
                subject.life = 0;
                subject.checkDead();
            }
            else if (ratio < 1) {
                thresholdSet = true;
                subject.life = Math.Min(subject.life, (int)(subject.lifeMax * ratio));
            }
        }
        if (phase == final && mechs && elapsed >= 560 || defeatedAt > 0 && age - defeatedAt >= 120 ||
            age > 13000 || player.dead || (phase == 0 && elapsed > 2100)) {
            finishedSurvey = true;
            Log((defeatedAt > 0 || phase == final && mechs) && !player.dead && ModLoader.Mods.Length == 90 ? "PASS" : "FAIL");
            Main.instance.Exit();
        }
    }
}
