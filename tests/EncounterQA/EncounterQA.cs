using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ID;

namespace EncounterQA;

// A private test mod. The runner creates a new save directory and sets the opt-in for this child only.
public sealed class EncounterQA : Mod
{
    private int attempts, received;
    private static bool IsTest => Main.dedServ && Main.worldName == "EclipseQA" && !Netplay.HasClients &&
        Environment.GetEnvironmentVariable("IEO_TEST_SAVE") == Path.GetFullPath(Main.SavePath);

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        if (!IsTest) return;
        if (reader.ReadByte() == 7) {
            attempts++;
            reader.ReadInt32(); // The test frame ends before the integer.
        }
        else received++;
    }

    internal void CheckDispatch(Mod engine)
    {
        if (NetID < 0 || ModNet.NetModCount >= 256) throw new Exception("Test requires a small server mod list");
        var dispatch = typeof(ModNet).GetMethod("HandleModPacket", BindingFlags.Static | BindingFlags.NonPublic)!
            .CreateDelegate<Action<BinaryReader, int, int>>();
        for (int i = 0; i < 7; i++) {
            // Two adjacent frames in one input stream. Only ID 7 should be quarantined.
            using var input = new BinaryReader(new MemoryStream([(byte)NetID, 7, (byte)NetID, 8, 0, 0]));
            dispatch(input, 0, 3);
            if (input.BaseStream.Position != 2) throw new Exception("Read crossed the packet boundary");
            dispatch(input, 0, 3);
            if (input.BaseStream.Position != 4) throw new Exception("Lost the following packet");
        }
        if (attempts != 5 || received != 7) throw new Exception($"Quarantine attempts={attempts} received={received}");
        engine.Call("ResetQuarantine");
        using var retry = new BinaryReader(new MemoryStream([(byte)NetID, 7]));
        dispatch(retry, 0, 3);
        if (attempts != 6) throw new Exception("Manual reset failed");
    }

    private static void CheckImmunity(Mod engine)
    {
        var arbiter = engine.Code.GetType("IEoOC.Multiplayer.CoopIFramesArbiter", true)!;
        var damage = arbiter.GetMethod("Damage", BindingFlags.Static | BindingFlags.NonPublic)!
            .CreateDelegate<Action<On_Projectile.orig_Damage, Projectile>>();
        var p = new Projectile { type = ProjectileID.WoodenArrowFriendly, friendly = true, minion = true,
            penetrate = -1, usesIDStaticNPCImmunity = true, idStaticNPCHitCooldown = 10, owner = 0 };
        var original = Projectile.perIDStaticNPCImmunity[p.type];
        int hits = 0;
        void Hit(Projectile shot)
        {
            var row = Projectile.perIDStaticNPCImmunity[shot.type];
            if (row[0] != 0) return;
            row[0] = 10;
            hits++;
        }
        void Shared(Projectile shot)
        {
            if (Projectile.perIDStaticNPCImmunity[shot.type] != original)
                throw new Exception("Changed excluded cooldown");
        }
        bool first = Main.player[0].active, second = Main.player[1].active;
        try {
            Main.player[0].active = Main.player[1].active = true;
            p.active = false;
            damage(Shared, p);
            p.active = true;
            damage(Hit, p);
            damage(Hit, p);
            p.owner = 1;
            damage(Hit, p);
            if (hits != 2 || original[0] != 0) throw new Exception("Owner cooldown was shared or bypassed");
            try { damage(_ => throw new InvalidDataException(), p); }
            catch (InvalidDataException) { }
            if (Projectile.perIDStaticNPCImmunity[p.type] != original) throw new Exception("Leaked immunity row");
            Main.player[1].active = false;
            damage(Shared, p);
            Main.player[1].active = true;
            p.minion = false;
            p.DamageType = DamageClass.Ranged;
            damage(Shared, p);
        }
        finally {
            Main.player[0].active = first;
            Main.player[1].active = second;
        }
    }

    private static void CheckPoolsAndPriority(Mod engine, NPC boss)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var pool = engine.Code.GetType("IEoOC.Optimization.ProjectileDustPool", true)!;
        var trail = pool.GetMethod("RentTrail", flags)!.CreateDelegate<Func<Vector2[]>>();
        var dust = pool.GetMethod("RentDust", flags)!.CreateDelegate<Func<int[]>>();
        var giveBack = pool.GetMethod("Return", flags)!.CreateDelegate<Action<Vector2[], int[]>>();
        var points = trail();
        var slots = dust();
        points[^1] = Vector2.One;
        slots[^1] = 123;
        giveBack(points, slots);
        if (trail().Any(p => p != Vector2.Zero) || dust().Any(i => i != 0))
            throw new Exception("Stale visual buffer");
        pool.GetMethod("Clear", flags)!.Invoke(null, null);

        var queue = engine.GetContent<ModSystem>().Single(s => s.Name == "PrioritySyncQueue");
        queue.PreUpdateEntities();
        bool Deferred(int message, int slot) => queue.HijackSendData(-1, message, -1, -1,
            Terraria.Localization.NetworkText.Empty, slot, 0, 0, 0, 0, 0, 0);
        for (int i = 0; i < 100; i++)
            if (Deferred(MessageID.SyncNPC, boss.whoAmI)) throw new Exception("Boss deferred");
        var npc = Main.npc[1];
        npc.SetDefaults(NPCID.Bunny);
        npc.active = true;
        npc.Center = Vector2.Zero;
        if (!Deferred(MessageID.SyncNPC, 1)) throw new Exception("Distant critter not deferred");
        npc.SetDefaults(NPCID.Angler);
        npc.active = true;
        if (Deferred(MessageID.SyncNPC, 1) || Deferred(MessageID.SyncItem, 0))
            throw new Exception("Quest NPC or loot deferred");
        npc.active = false;
    }

    private static void CheckSnapshots(Mod engine)
    {
        string world = Main.ActiveWorldFileData.Path;
        string folder = Path.Combine(Main.SavePath, "Worlds", "IEoOC_Snapshots", "EclipseQA");
        static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        static string Pair(string file) => Hash(file) + Hash(Path.ChangeExtension(file, ".twld"));
        var before = Pair(world);
        var jobs = Enumerable.Range(1, 7).Select(i => (Task<bool>)engine.Call("Snapshot", "QA/" + i)).ToArray();
        Terraria.IO.WorldFile.SaveWorld(false);
        if (!Task.WaitAll(jobs, 30000) || jobs.Any(task => !task.Result))
            throw new Exception("Capture failed during save");
        var after = Pair(world);
        if (before == after) throw new Exception("Save did not update the test world");
        var completed = Directory.GetDirectories(folder, "snapshot-*");
        if (completed.Length != 5 || Directory.EnumerateDirectories(folder, ".partial-*").Any())
            throw new Exception("Snapshot rotation failed");
        foreach (var dir in completed) {
            var pair = Pair(Path.Combine(dir, Path.GetFileName(world)));
            if (pair != before && pair != after) throw new Exception("Inconsistent snapshot");
        }
    }

    public sealed class Probe : ModSystem
    {
        public override void PostWorldLoad()
        {
            if (!IsTest) return;
            var file = Path.Combine(Main.SavePath, "result.txt");
            try {
                var rp = ModLoader.GetMod("IEoRP");
                var oc = ModLoader.GetMod("IEoOC");
                ((EncounterQA)Mod).CheckDispatch(oc);
                File.WriteAllText(file, "Packet boundaries, quarantine and reset OK\n");
                Player player = Main.player[0];
                player.active = true;
                player.dead = false;
                player.statLife = 500;
                player.Center = new Vector2(15000, 6000);
                var core = new Item(rp.Find<ModItem>("PantheonEclipseCore").Type);
                var recipe = Main.recipe.Take(Recipe.numRecipes).Single(r => !r.Disabled && r.createItem.type == core.type);
                if (core.consumable || recipe.requiredItem is not [{ type: ItemID.LunarBar, stack: 20 }] ||
                    recipe.requiredTile is not [TileID.LunarCraftingStation] || recipe.Conditions.Count != 0)
                    throw new Exception("Unexpected Pantheon summon requirements");
                bool downed = NPC.downedMoonlord;
                try {
                    NPC.downedMoonlord = false;
                    if (core.ModItem.CanUseItem(player)) throw new Exception("Early Pantheon summon");
                    NPC.downedMoonlord = true;
                    if (!core.ModItem.CanUseItem(player)) throw new Exception("Blocked post-Moon Lord summon");
                }
                finally { NPC.downedMoonlord = downed; }
                File.AppendAllText(file, "Reusable vanilla recipe and Moon Lord gate OK\n");
                CheckProfiles(rp, oc, player, file);
                int count = 0, peak = 0;
                foreach (var retired in new[] { "Cinder", "Tide", "Astral" }) {
                    if (rp.TryFind<ModNPC>(retired + "Anchor", out _) || rp.TryFind<ModItem>(retired + "Key", out _))
                        throw new Exception("Retired encounter still registered: " + retired);
                }
                {
                    const string key = "PantheonBoss";
                    var n = Main.npc[0];
                    n.SetDefaults(rp.Find<ModNPC>(key).Type);
                    n.whoAmI = 0;
                    n.active = true;
                    n.target = 0;
                    n.Center = player.Center - new Vector2(0, 320);
                    {
                        CheckPoolsAndPriority(oc, n);
                        File.AppendAllText(file, "Buffers and priority under load OK\n");
                        CheckImmunity(oc);
                        File.AppendAllText(file, "Owner cooldown, ranged bypass and exception cleanup OK\n");
                    }
                    float[] gates = [1f, .75f, .50f, .25f, .05f];
                    var start = player.Center;
                    for (int phase = 1; phase <= gates.Length; phase++) {
                        n.life = (int)(n.lifeMax * gates[phase - 1]);
                        int previous = count;
                        int first = phase switch { 1 => 228, 5 => 0, _ => 60 };
                        int sets = 0, last = 0, finalShots = 0, afterShield = 0, wavePeak = 0;
                        int interval = new[] { 0, 114, 101, 88, 76, 65 }[phase];
                        for (int tick = 1; tick <= (phase == 5 ? 1460 : first + 8 * interval - 1); tick++) {
                            if (phase == 1 && tick is > 240 and <= 540) player.Center += new Vector2(22, -6);
                            if (phase == 1 && tick == 650 || phase == 5 && tick == 910) player.Center = start;
                            if (phase == 5 && tick == 680) player.Center = start + new Vector2(6400, 1200);
                            n.ModNPC.AI();
                            n.position += n.velocity;
                            if (n.ai[1] != tick || n.ai[0] != phase)
                                throw new Exception($"Travel reset phase {phase} at tick {tick}");
                            if ((phase == 1 && tick == 540 || phase == 5 && tick == 865) &&
                                (Vector2.Distance(player.Center, new Vector2(n.ai[2], n.ai[3])) > 180 ||
                                 n.Distance(player.Center) > 2400))
                                throw new Exception("Keeper left behind during free flight");
                            if (phase == 5 && (n.dontTakeDamage != (tick < 1200) || n.ai[1] != tick))
                                throw new Exception("Survival time or shield mismatch " + tick);
                            if (phase != 5 && n.dontTakeDamage != (tick < first))
                                throw new Exception($"Shield mismatch in phase {phase} at {tick}");
                            int concurrent = 0, spawned = 0;
                            foreach (var bolt in Main.ActiveProjectiles) {
                                if (bolt.ModProjectile?.Mod != rp) continue;
                                concurrent++;
                                if (bolt.timeLeft == 260) {
                                    if (bolt.ModProjectile.CanDamage() != false) throw new Exception("Unsafe telegraph");
                                    using var packet = new MemoryStream();
                                    using var writer = new BinaryWriter(packet);
                                    bolt.ModProjectile.SendExtraAI(writer);
                                    int warning = packet.GetBuffer()[3];
                                    bool curtain = packet.GetBuffer()[2] == 1;
                                    if (curtain) {
                                        if (phase != 5 || warning != 18) throw new Exception("Incorrect curtain notice");
                                        finalShots++;
                                        if (tick > 1200) afterShield++;
                                    }
                                    else {
                                        spawned++;
                                        int notice = 54 - 4 * phase;
                                        if (warning < notice || warning > notice + 16) throw new Exception("Incorrect notice");
                                    }
                                    bolt.timeLeft -= warning;
                                    if (bolt.ModProjectile.CanDamage() == false) throw new Exception("Inactive attack");
                                    packet.Position = 0;
                                    bolt.ModProjectile.ReceiveExtraAI(new BinaryReader(packet));
                                    if (bolt.timeLeft != 260 || bolt.ModProjectile.CanDamage() != false)
                                        throw new Exception("Lost telegraph on reconnect");
                                    using var roundTrip = new MemoryStream();
                                    bolt.ModProjectile.SendExtraAI(new BinaryWriter(roundTrip));
                                    if (!packet.ToArray().SequenceEqual(roundTrip.ToArray()))
                                        throw new Exception("Lost motion parameters on reconnect");
                                    count++;
                                }
                                bolt.ModProjectile.AI();
                                bolt.timeLeft--;
                            }
                            if (tick <= first && concurrent > 0 || concurrent > (phase == 5 ? 220 : 24))
                                throw new Exception($"Unsafe prelude or density in phase {phase} at {tick}: {concurrent}");
                            if (spawned > 0) {
                                if (last > 0 && Math.Abs(tick - last - interval) > 7)
                                    throw new Exception($"Unexpected cadence in phase {phase} at {tick}");
                                last = tick;
                                sets++;
                            }
                            wavePeak = Math.Max(wavePeak, concurrent);
                            peak = Math.Max(peak, concurrent);
                        }
                        if (phase == 5 && (afterShield < 100 || finalShots < 700 || wavePeak < 60))
                            throw new Exception($"Final barrage missing: {afterShield}/{finalShots}/{wavePeak}");
                        if (count == previous || sets != (phase == 5 ? 23 : 8))
                            throw new Exception("Missing attacks in " + key + phase);
                        var state = ((int Phase, Rectangle Arena, int Timer, bool Transition))oc.Call("GetPhase", n);
                        if (n.ai[0] != phase || !float.IsFinite(n.velocity.LengthSquared()) || n.dontTakeDamage ||
                            state.Phase != phase || state.Arena.IsEmpty || state.Transition || state.Timer <= 0)
                            throw new Exception($"{key} phase {phase} failed with {state}");
                        File.AppendAllText(file, $"{key} {state} strikes={sets} peak={wavePeak} final={finalShots} exposed={afterShield}\n");
                    }
                    int soul = rp.Find<ModItem>("SoulOfTheInfernalPantheon").Type;
                    int bag = rp.Find<ModItem>("PantheonBag").Type;
                    int Rewards() => Main.item.Count(x => x.active && (x.type == bag || x.type == soul));
                    int before = Rewards();
                    n.life = 0;
                    n.checkDead();
                    for (int tick = 1; tick <= 143; tick++) {
                        if (!n.active || n.life != 1 || !n.dontTakeDamage || Rewards() != before ||
                            Main.projectile.Any(p => p.active && p.ModProjectile?.Mod == rp))
                            throw new Exception($"Unsafe collapse on tick {tick}");
                        n.ModNPC.AI();
                    }
                    if (n.active || Rewards() != before + 1)
                        throw new Exception($"Keeper death active={n.active} rewards={Rewards() - before}");
                    File.AppendAllText(file, "Collapse complete, single reward and no remaining projectiles\n");
                }
                var item = new Item(rp.Find<ModItem>("EclipseScepter").Type);
                if (item.shoot != rp.Find<ModProjectile>("SolarCrescent").Type)
                    throw new Exception("Missing scepter projectile");
                var stats = ((string, string, float, int Damage, string[]))rp.Call("ClassStats", player, item);
                if (stats.Damage <= 0) throw new Exception("Class conversion failed");
                player.GetDamage(DamageClass.Generic) += .42f;
                var preview = ((float Raw, float Applied))oc.Call("DamagePreview", player, item);
                if (Math.Abs(preview.Raw - .42f) > .00001f || Math.Abs(preview.Applied - .28f) > .00001f)
                    throw new Exception($"Damage preview {preview}");
                File.AppendAllText(file, $"Damage preview {preview.Raw:P0} -> {preview.Applied:P0}\n");
                if (peak is < 60 or > 220 || Main.projectile.Any(p => p.active && p.ModProjectile?.Mod == rp))
                    throw new Exception("Excessive concurrency or stale projectiles " + peak);
                File.AppendAllText(file, $"Peak projectiles {peak}\n");
                player.active = false;
                CheckSnapshots(oc);
                File.AppendAllText(Path.Combine(Main.SavePath, "IEoOC_Diagnostics.log"),
                    @"C:\Users\ProbeWin\Worlds /Users/ProbeMac/Worlds /home/ProbeLinux/Worlds" + "\n");
                oc.Call("Report");
                File.AppendAllText(file, "Seven captures, concurrent save and five retained pairs OK\n");
                File.AppendAllText(file, $"PASS bolts={count}\n");
            }
            catch (Exception ex) { File.AppendAllText(file, "FAIL " + ex); }
            finally {
                Main.player[0].active = false;
                Main.OnTickForThirdPartySoftwareOnly += StopServer;
            }
        }

        private static void CheckProfiles(Mod rp, Mod oc, Player player, string file)
        {
            // Use the real server config and provider without changing any config file.
            var type = oc.Code.GetType("IEoOC.Configs.RebalanceConfig", true)!;
            var config = type.GetProperty("Current", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            var field = type.GetField("Balance")!;
            var saved = field.GetValue(config);
            var second = Main.player[1];
            second.active = true;
            second.dead = second.ghost = false;
            second.Center = player.Center + new Vector2(180, 0);
            try {
                foreach (string profile in new[] { "RelaxedCrossmod", "PantheonStandard", "TrueInfernal" }) {
                    field.SetValue(config, Enum.Parse(field.FieldType, profile));
                    if ((string)oc.Call("Profile") != profile) throw new Exception("Profile mismatch");
                    var npc = Main.npc[0];
                    npc.SetDefaults(rp.Find<ModNPC>("PantheonBoss").Type);
                    npc.whoAmI = npc.target = 0;
                    npc.active = true;
                    npc.Center = player.Center - new Vector2(0, 320);
                    for (int tick = 1; tick <= 408; tick++) {
                        npc.ModNPC.AI();
                        if (tick == 228 && npc.dontTakeDamage) throw new Exception("Intro never ended");
                    }
                    if (npc.target != 1) throw new Exception("Alive players did not rotate");
                    int size = Main.projectile.Count(p => p.active && p.ModProjectile?.Mod == rp);
                    // This probe holds both opening salvos at the start of their warnings.
                    if (size is < 2 or > 27)
                        throw new Exception($"Incorrect opening volley {profile}: {size}");
                    int minimum = int.MaxValue;
                    foreach (var shot in Main.ActiveProjectiles) {
                        if (shot.ModProjectile?.Mod != rp) continue;
                        using var data = new MemoryStream();
                        shot.ModProjectile.SendExtraAI(new BinaryWriter(data));
                        minimum = Math.Min(minimum, data.GetBuffer()[3]);
                    }
                    if (minimum != (profile == "RelaxedCrossmod" ? 60 : 50))
                        throw new Exception("Opening notice " + profile);
                    using var bytes = new MemoryStream();
                    npc.ModNPC.SendExtraAI(new BinaryWriter(bytes));
                    var clone = new NPC();
                    clone.SetDefaults(npc.type);
                    Array.Copy(npc.ai, clone.ai, npc.ai.Length);
                    bytes.Position = 0;
                    clone.ModNPC.ReceiveExtraAI(new BinaryReader(bytes));
                    using var check = new MemoryStream();
                    clone.ModNPC.SendExtraAI(new BinaryWriter(check));
                    if (!bytes.ToArray().SequenceEqual(check.ToArray()) || clone.dontTakeDamage)
                        throw new Exception("Boss state did not survive round trip");
                    npc.life = 0;
                    if (npc.ModNPC.CheckDead() || npc.life != (int)(npc.lifeMax * .75f))
                        throw new Exception("Burst skipped the first health gate");
                    npc.ModNPC.AI();
                    if (npc.ai[0] != 2 || !npc.dontTakeDamage ||
                        Main.projectile.Any(p => p.active && p.ModProjectile?.Mod == rp))
                        throw new Exception("Unsafe transition");
                    npc.active = false;
                    File.AppendAllText(file, $"{profile} opening={size} target rotation, ExtraAI and burst gate OK\n");
                }
            }
            finally {
                field.SetValue(config, saved);
                second.active = false;
            }
        }

        private static void StopServer()
        {
            Main.OnTickForThirdPartySoftwareOnly -= StopServer;
            Netplay.Disconnect = true;
        }

        public override void Unload() => Main.OnTickForThirdPartySoftwareOnly -= StopServer;
    }
}
