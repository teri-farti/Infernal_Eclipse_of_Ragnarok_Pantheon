using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.UI;

namespace EncounterQA;

// Isolated loopback test. No test hooks are registered outside the runner's profile.
public sealed class NetworkProbe : ModSystem
{
    private readonly string folder = Environment.GetEnvironmentVariable("IEO_NETWORK_SAVE") ?? "";
    private readonly string role = Environment.GetEnvironmentVariable("IEO_NETWORK_ROLE") ?? "";
    private readonly string repairDir = Environment.GetEnvironmentVariable("IEO_REPAIR_DIR") ?? "";
    private readonly bool reconnect = Environment.GetEnvironmentVariable("IEO_RECONNECT") == "1";
    private int repairStep;
    private bool enabled, started, joined, reload, boss, diff, snapshot, flyladSeen;
    private int frames, ticks;
    private Mod engine = null!;
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private void Log(string message) => File.AppendAllText(Path.Combine(folder, "mp.txt"), message + "\n");

    public override void PostSetupContent()
    {
        enabled = folder.Length > 0 && Path.GetFullPath(Main.SavePath) == Path.GetFullPath(folder) &&
            (role == "server" ? Main.dedServ : !Main.dedServ && role is "Alpha" or "Beta");
        if (!enabled) return;
        if (typeof(Mod).Assembly.GetType("Terraria.ModLoader.Logging")?
                .GetProperty("LogPath", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is string log)
            File.WriteAllText(Path.Combine(folder, Main.dedServ ? "server-log.txt" : "client-log.txt"), Path.GetFileName(log));
        engine = ModLoader.GetMod("IEoOC");
        if (Main.dedServ) Main.OnTickForThirdPartySoftwareOnly += Server;
        else Main.OnPostDraw += Connect;
    }

    public override void Unload()
    {
        if (!enabled) return;
        if (Main.dedServ) Main.OnTickForThirdPartySoftwareOnly -= Server;
        else Main.OnPostDraw -= Connect;
    }

    private void Command(string args)
    {
        var caller = (CommandCaller)Activator.CreateInstance(typeof(Mod).Assembly.GetType(
            "Terraria.ModLoader." + (Main.dedServ ? "Console" : "Chat") + "CommandCaller", true)!, true)!;
        engine.GetContent<ModCommand>().Single(c => c.Command == "ieooc")
            .Action(caller, "ieooc " + args, args.Split(' '));
    }

    private Point hole, occupied;
    private ushort original, replacement;

    // Files coordinate the test only. Both clients read the actual tiles from their own worlds.
    private bool RepairWithClients()
    {
        bool Both(string state) => File.Exists(Path.Combine(repairDir, "Alpha." + state)) &&
            File.Exists(Path.Combine(repairDir, "Beta." + state));
        if (repairStep == 0 && Both("online")) {
            var tile = Main.tile[hole.X, hole.Y];
            tile.HasTile = false;
            foreach (var p in Main.ActivePlayers) {
                foreach (var cell in new[] { hole, occupied }) {
                    NetMessage.SendSection(p.whoAmI, Netplay.GetSectionX(cell.X), Netplay.GetSectionY(cell.Y));
                    NetMessage.SendTileSquare(p.whoAmI, cell.X, cell.Y, 1, 1);
                }
            }
            var path = Path.Combine(repairDir, "cells");
            File.WriteAllText(path + ".tmp", $"{hole.X} {hole.Y} {original} {occupied.X} {occupied.Y} {replacement}");
            File.Move(path + ".tmp", path);
            Log("damage sent");
            repairStep++;
        }
        else if (repairStep == 1 && Both("damaged")) {
            Log("both saw damage");
            Command("repair dungeon");
            repairStep++;
        }
        else if (repairStep == 2 && Both("restored")) {
            Log("both saw repair");
            return true;
        }
        return false;
    }

    private void ObserveRepair()
    {
        if (repairStep == 0) {
            File.WriteAllText(Path.Combine(repairDir, role + ".online"), "");
            repairStep++;
        }
        if (repairStep == 1) {
            var path = Path.Combine(repairDir, "cells");
            if (!File.Exists(path)) return;
            var values = File.ReadAllText(path).Split(' ').Select(int.Parse).ToArray();
            hole = new(values[0], values[1]);
            original = (ushort)values[2];
            occupied = new(values[3], values[4]);
            replacement = (ushort)values[5];
            repairStep++;
        }
        if (repairStep >= 4) return;
        var cell = Main.tile[hole.X, hole.Y];
        var other = Main.tile[occupied.X, occupied.Y];
        if (!other.HasTile || other.TileType != replacement) return;
        if (repairStep == 2 && !cell.HasTile) {
            Log($"saw damage {hole} preserved {occupied}");
            File.WriteAllText(Path.Combine(repairDir, role + ".damaged"), "");
            repairStep++;
        }
        else if (repairStep == 3 && cell.HasTile && cell.TileType == original) {
            Log($"saw repair {hole} preserved {occupied}");
            File.WriteAllText(Path.Combine(repairDir, role + ".restored"), "");
            repairStep++;
        }
    }

    private void PrepareRepair(string key)
    {
        var world = engine.Code.GetType("IEoOC.Compatibility.WorldGen.WorldAuditSystem")!;
        var map = world.GetField("Map", Flags)!.GetValue(null)!;
        var zones = (System.Collections.IDictionary)map.GetType().GetField("Zones",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map)!;
        var zone = zones[key]!;
        var area = (Rectangle)zone.GetType().GetProperty("Bounds")!.GetValue(zone)!;
        var room = Rectangle.Intersect(area, new Rectangle(area.Center.X - 29, area.Center.Y - 19, 59, 39));
        for (int x = room.Left; x < room.Right; x++) for (int y = room.Top; y < room.Bottom; y++) {
            var tile = Main.tile[x, y];
            if (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileFrameImportant[tile.TileType] ||
                tile.HasActuator || tile.RedWire || tile.BlueWire || tile.YellowWire || tile.GreenWire ||
                tile.LiquidAmount > 0 || tile.TileColor != PaintID.None || tile.WallColor != PaintID.None) continue;
            if (hole == Point.Zero) {
                hole = new Point(x, y);
                original = tile.TileType;
                tile.HasTile = false;
            }
            else {
                occupied = new Point(x, y);
                replacement = tile.TileType == TileID.WoodBlock ? TileID.Stone : TileID.WoodBlock;
                tile.TileType = replacement;
                return;
            }
        }
        throw new InvalidOperationException("No pair of test cells for " + key);
    }

    private void CheckExtraAI()
    {
        void RoundTrip(string name, Action<BinaryWriter> send, Func<byte[]> pack, Action<byte[]> receive,
            Action<bool> set, int length)
        {
            byte[] Payload()
            {
                using var stream = new MemoryStream();
                using var writer = new BinaryWriter(stream);
                send(writer);
                return stream.ToArray();
            }

            set(true);
            byte[] expected = Payload();
            var frame = pack();
            set(false);
            if (expected.Length != length || Payload().SequenceEqual(expected))
                throw new InvalidDataException("Invalid fixture " + name);
            receive(frame);
            if (!Payload().SequenceEqual(expected)) throw new InvalidDataException("Field mismatch " + name);
            Log($"extra AI {name} {length} bytes OK");
        }

        const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var cleaver = new NPC();
        cleaver.SetDefaults(ModLoader.GetMod("Redemption").Find<ModNPC>("OmegaCleaver").Type);
        var blade = cleaver.ModNPC;
        RoundTrip("OmegaCleaver", blade.SendExtraAI, () => NPCLoader.WriteExtraAI(cleaver),
            data => NPCLoader.ReceiveExtraAI(cleaver, data), populated => {
                blade.GetType().GetField("rot", fields)!.SetValue(blade, populated ? -4.25f : 0f);
                blade.GetType().GetField("repeat", fields)!.SetValue(blade, populated ? 7 : 0);
            }, 8);
        var flylad = new NPC();
        flylad.SetDefaults(ModLoader.GetMod("EbonianMod").Find<ModNPC>("Flylad").Type);
        var modNPC = flylad.ModNPC;
        RoundTrip("Flylad", modNPC.SendExtraAI, () => NPCLoader.WriteExtraAI(flylad),
            data => NPCLoader.ReceiveExtraAI(flylad, data), populated => {
                var type = modNPC.GetType();
                var state = type.GetField("state", fields)!;
                state.SetValue(modNPC, Enum.ToObject(state.FieldType, populated ? 1 : 0));
                type.GetField("counter", fields)!.SetValue(modNPC, populated ? 3.75f : 0f);
                type.GetField("timer", fields)!.SetValue(modNPC, populated ? 17.25f : 0f);
                type.GetField("maxVelocity", fields)!.SetValue(modNPC, populated ? -2.125f : 0f);
            }, 16);
        foreach (var name in new[] { "Acceptance", "LifelightEnvironmentStar", "LifeRunespearExplosion", "LifeTpTelegraph",
            "HallowSword", "Retirang", "Retiglaive", "FallingSandstone", "NatureSporeCloud" }) {
            var owner = ModLoader.GetMod(name == "Acceptance" ? "ContinentOfJourney" : "FargowiltasSouls");
            var shot = new Projectile();
            shot.SetDefaults(owner.Find<ModProjectile>(name).Type);
            var modShot = shot.ModProjectile;
            RoundTrip(name, modShot.SendExtraAI, () => ProjectileLoader.WriteExtraAI(shot),
                data => ProjectileLoader.ReceiveExtraAI(shot, data), populated => {
                    float value = populated ? -2.125f : 0f;
                    void Set(string field, object data) => modShot.GetType().GetField(field, fields)!.SetValue(modShot, data);
                    switch (name) {
                        case "Acceptance": Set("ai4", value); break;
                        case "HallowSword": shot.localAI[0] = value; Set("SlashPosRot", -value); break;
                        case "Retirang" or "Retiglaive":
                            Set("AfterShotTimer", populated ? 313 : 0);
                            Set("AfterShotVelocity", new Vector2(value, -value));
                            break;
                        case "FallingSandstone":
                            shot.localAI[1] = value; Set("hasBounced", populated); Set("opacityLerp", populated ? 31 : 0);
                            break;
                        case "NatureSporeCloud": Set("Target", populated ? 145 : 0); break;
                        default: shot.localAI[0] = value; break;
                    }
                }, name switch { "Retirang" or "Retiglaive" => 12, "HallowSword" => 8, "FallingSandstone" => 9, _ => 4 });
        }
    }

    private void CheckPantheonMode(bool activate)
    {
        if (!ModLoader.HasMod("InfernalEclipseAPI")) return;
        var cal = ModLoader.GetMod("CalamityMod").Code;
        var modes = cal.GetType("CalamityMod.Systems.DifficultyModeSystem", true)!;
        var list = ((System.Collections.IEnumerable)modes.GetField("Difficulties")!.GetValue(null)!).Cast<object>();
        var choice = list.Single(d => d.GetType().Name == "PantheonDifficulty");
        var switchMode = cal.GetType("CalamityMod.UI.ModeIndicator.ModeIndicatorUI", true)!.GetMethod("SwitchToDifficulty")!;
        var rp = ModLoader.GetMod("IEoRP");
        var rules = rp.Code.GetType("IEoRP.Common.Systems.PantheonRules", true)!;
        var world = rp.GetContent<ModSystem>().Single(s => s.Name == "PantheonWorld");
        bool Complete() => (bool)rules.GetProperty("Complete", Flags)!.GetValue(null)!;
        if (activate) {
            switchMode.Invoke(null, [choice, true]);
            var tag = new Terraria.ModLoader.IO.TagCompound();
            world.SaveWorldData(tag);
            if (!tag.GetBool("PantheonDifficulty") || !Complete()) throw new Exception("Pantheon save failed");
            switchMode.Invoke(null, [list.Single(d => d.GetType().Name == "MasterDifficulty"), true]);
            if (Complete() || modes.GetProperty("GetCurrentDifficulty")!.GetValue(null) == choice)
                throw new Exception("Pantheon exit failed");
            world.LoadWorldData(tag);
            world.PostWorldLoad();
        }
        if (!Complete() || !Main.masterMode || modes.GetProperty("GetCurrentDifficulty")!.GetValue(null) != choice)
            throw new Exception("Incomplete Pantheon difficulty on " + role);
        var useRagnarok = rules.GetMethod("UseRagnarok", Flags)!.CreateDelegate<Func<bool, NPC, bool>>();
        foreach (var (type, expected) in new[] {
            ((int)NPCID.EyeofCthulhu, false), ((int)NPCID.EaterofWorldsBody, false),
            (ModLoader.GetMod("FargowiltasSouls").Find<ModNPC>("MutantBoss").Type, false),
            (ModLoader.GetMod("CalamityMod").Find<ModNPC>("Crabulon").Type, true),
            (rp.Find<ModNPC>("PantheonBoss").Type, true) }) {
            var sample = ContentSamples.NpcsByNetId[type];
            if (useRagnarok(true, sample) != expected || useRagnarok(false, sample))
                throw new Exception("Unexpected boss priority for " + type);
        }
        Log("Pantheon priority and modes OK " + role);
    }

    private void Server()
    {
        if (Main.worldName != "NetworkQA") return;
        if (++ticks == 120) {
            if (ModLoader.HasMod("EbonianMod")) CheckExtraAI();
            if (ModLoader.TryGetMod("Clamity", out var clamity)) {
                var global = clamity.GetContent<GlobalProjectile>().Single(g => g.Name == "ClamityGlobalProjectile");
                global.OnHitNPC(new Projectile { owner = Main.maxPlayers }, new NPC(), default, 0);
                Log("ownerless Clamity hit OK");
            }
            if (ModLoader.TryGetMod("InfernalEclipseAPI", out var api)) {
                var global = api.GetContent<GlobalNPC>().Single(g => g.Name == "WarMachineStatScaling");
                global.SetDefaults(new NPC());
                Log("WarMachine clone OK");
            }
            try { CheckPantheonMode(true); }
            catch (Exception ex) { Log("FAIL Pantheon activation " + ex); return; }
            Log("ready " + engine.Call("WorldAudit"));
            Command("diff");
            string key = ModLoader.HasMod("Redemption") ? "lab" : "dungeon";
            PrepareRepair(key);
            Command("repair " + key);
        }
        if (ticks == 420) {
            try { CheckPantheonMode(false); }
            catch (Exception ex) { Log("FAIL Pantheon persistence " + ex); return; }
            var cell = Main.tile[hole.X, hole.Y];
            var other = Main.tile[occupied.X, occupied.Y];
            if (!cell.HasTile || cell.TileType != original || !other.HasTile || other.TileType != replacement)
                throw new InvalidOperationException($"Repair failed for {hole} or overwrote {occupied}");
            Log($"restored {hole} preserved {occupied}");
            Log("report " + engine.Call("Report"));
        }
        if (ticks % 30 != 0) return;
        if (File.Exists(Path.Combine(folder, "stop"))) {
            Netplay.Disconnect = true;
            return;
        }
        // Server-side Player.active may become true while the second client is
        // still joining. Wait for both clients' first in-world update.
        if (boss || !File.Exists(Path.Combine(folder, "clients-ready")) ||
            !Main.player.Any(p => p.active && p.name == "Alpha") ||
            !Main.player.Any(p => p.active && p.name == "Beta")) return;
        if (repairDir.Length > 0 && !RepairWithClients()) return;
        var target = Main.player.First(p => p.active && p.name == "Alpha");
        if (ModLoader.TryGetMod("EbonianMod", out var ebonian)) {
            int flylad = NPC.NewNPC(target.GetSource_Misc("NetworkQA"), (int)target.Center.X + 260,
                (int)target.Center.Y - 150, ebonian.Find<ModNPC>("Flylad").Type);
            if (flylad >= Main.maxNPCs) throw new InvalidOperationException("No Flylad slot");
            NetMessage.SendData(MessageID.SyncNPC, number: flylad);
        }
        int slot = NPC.NewNPC(target.GetSource_Misc("NetworkQA"), (int)target.Center.X,
            (int)target.Center.Y - 320, ModLoader.GetMod("IEoRP").Find<ModNPC>("PantheonBoss").Type,
            Target: target.whoAmI);
        if (slot >= Main.maxNPCs) return;
        Main.npc[slot].netUpdate = true;
        boss = true;
        Log("two clients, boss slot " + slot);
    }

    private void Connect(GameTime time)
    {
        Main.instance.Window.Title = $"[QA / {role}] Automated test · Не играть";
        if (!Main.gameMenu) return;
        if (joined) {
            Log("FAIL " + role + " left the test world");
            Main.OnPostDraw -= Connect;
            return;
        }
        var state = Main.MenuUI?.CurrentState;
        if (!reload && state?.GetType().Name == "UIServerModsDifferMessage") {
            // Exercise the same reload callback tML offers to the local player.
            reload = true;
            Log("tML parity reload");
            var action = (Action)state.GetType().GetField("_continueButtonAction",
                BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(state)!;
            action();
            return;
        }
        if (started || Main.menuMode != 0 || ++frames < 12) return;
        started = true;
        var player = new Player { name = role, statLife = 500, statLifeMax = 500 };
        var file = PlayerFileData.CreateAndSave(player);
        var loaded = Player.GetFileData(file.Path, false);
        if (loaded.Player == null || loaded.Player.name != role || loaded.Player.loadStatus != 0) {
            Log("FAIL character load " + loaded.Player?.loadStatus);
            return;
        }
        loaded.SetAsActive();
        Netplay.ListenPort = int.Parse(Environment.GetEnvironmentVariable("IEO_PORT")!);
        Netplay.ServerPassword = Environment.GetEnvironmentVariable("IEO_PASSWORD")!;
        Main.autoPass = true;
        Netplay.SetRemoteIP("127.0.0.1");
        Main.menuMode = 10;
        Log("connecting " + role + " mods=" + ModLoader.Mods.Length);
        Netplay.StartTcpClient();
    }

    private void ExerciseHit(NPC target)
    {
        bool summon = role == "Alpha";
        int index = Projectile.NewProjectile(Main.LocalPlayer.GetSource_Misc("NetworkQA"),
            target.Center, Vector2.Zero, summon ? ProjectileID.Bullet : ProjectileID.WoodenArrowFriendly,
            120, 0, Main.myPlayer);
        if (index >= Main.maxProjectiles) return;
        var shot = Main.projectile[index];
        shot.DamageType = summon ? DamageClass.Summon : DamageClass.Ranged;
        shot.minion = summon;
        if (summon) {
            shot.penetrate = -1;
            shot.usesIDStaticNPCImmunity = true;
            shot.idStaticNPCHitCooldown = 10;
        }
        int before = target.life;
        shot.Damage();
        int after = target.life;
        if (summon) shot.Damage();
        Log($"hit {role} tick={target.ai[1]} damage={before - after} repeated={after - target.life}");
        if (shot.active) shot.Kill();
    }

    private void CheckRedemptionNotice()
    {
        if (!ModLoader.TryGetMod("Redemption", out var mod)) return;
        var system = mod.GetContent<ModSystem>().Single(s => s.GetType().FullName == "Redemption.RedeSystem");
        var type = mod.Code.GetType("Redemption.RedeConfigClient", true)!;
        var config = type.GetField("Instance", Flags)!.GetValue(null)!;
        var setting = type.GetField("DisableMPWarning")!;
        var saved = setting.GetValue(config);
        // Probe the real layer publisher with a private list, even for an
        // existing client whose local config still has the notice enabled.
        try {
            string[] names = ["Smart Cursor Targets", "Laser Ruler", "Invasion Progress Bars",
                "Map / Minimap", "Resource Bars", "Info Accessories Bar", "Hotbar", "Player Chat",
                "Ruler", "Interface Logic 4", "Inventory", "Mouse Text"];
            var layers = names.Select(n => (GameInterfaceLayer)new LegacyGameInterfaceLayer(
                "Vanilla: " + n, static () => true)).ToList();
            setting.SetValue(config, false);
            system.ModifyInterfaceLayers(layers);
            if (layers.Any(l => l.Name == "Redemption: MP Warning") ||
                !layers.Any(l => l.Name == "Vanilla: Player Chat"))
                Log("FAIL Redemption multiplayer HUD");
            else Log($"Redemption MP notice absent, chat present, saved opt-out={saved}");
        }
        catch (Exception ex) { Log("FAIL Redemption multiplayer HUD " + ex); }
        finally { setting.SetValue(config, saved); }
    }

    private int modeStep;
    private ulong nextSwitch;

    private void ExerciseDifficultyRequest()
    {
        if (role != "Alpha" || reconnect || modeStep == 3 || !ModLoader.HasMod("InfernalEclipseAPI")) return;
        if (modeStep == 0 && !File.Exists(Path.Combine(folder, "test-switch"))) return;
        if (Main.GameUpdateCount < nextSwitch) return;
        var cal = ModLoader.GetMod("CalamityMod").Code;
        var modes = cal.GetType("CalamityMod.Systems.DifficultyModeSystem", true)!;
        var current = modes.GetProperty("GetCurrentDifficulty")!.GetValue(null)!.GetType().Name;
        if (modeStep == 1 && current != "MasterDifficulty") return;
        if (modeStep == 2) {
            if (current != "PantheonDifficulty") return;
            CheckPantheonMode(false);
            Log("Pantheon client switch confirmed");
            modeStep++;
            return;
        }
        string target = modeStep == 0 ? "MasterDifficulty" : "PantheonDifficulty";
        var list = ((System.Collections.IEnumerable)modes.GetField("Difficulties")!.GetValue(null)!).Cast<object>();
        var choice = list.Single(d => d.GetType().Name == target);
        cal.GetType("CalamityMod.UI.ModeIndicator.ModeIndicatorUI", true)!
            .GetMethod("SwitchToDifficulty")!.Invoke(null, [choice, true]);
        Log($"requested {target} from {current}");
        modeStep++;
        nextSwitch = Main.GameUpdateCount + 75;
    }

    public override void PostUpdateEverything()
    {
        if (!enabled || Main.netMode != NetmodeID.MultiplayerClient || Main.gameMenu ||
            !Main.LocalPlayer.active || Main.worldName != "NetworkQA") return;
        Main.LocalPlayer.immune = true;
        Main.LocalPlayer.immuneTime = 120;
        Main.LocalPlayer.hurtCooldowns[ImmunityCooldownID.Bosses] = 120;
        if (repairDir.Length > 0) ObserveRepair();
        if (!joined) {
            joined = true;
            try { CheckPantheonMode(false); }
            catch (Exception ex) { Log("FAIL Pantheon sync " + ex); return; }
            CheckRedemptionNotice();
            Log("joined " + role + " mods=" + ModLoader.Mods.Length);
            for (int i = 0; i < 10; i++) Command("diff");
        }
        try { ExerciseDifficultyRequest(); }
        catch (Exception ex) { modeStep = 3; Log("FAIL Pantheon client switch " + ex); }
        if (!diff && engine.Code.GetType("IEoOC.Commands.DiffCommand")!.GetField("Last", Flags)!
            .GetValue(null) is string { Length: > 0 } report) {
            diff = true;
            Log("diff " + report);
        }
        foreach (var n in Main.ActiveNPCs) {
            if (!flyladSeen && n.ModNPC?.FullName == "EbonianMod/Flylad") {
                flyladSeen = true;
                Log("Flylad received");
            }
            // Only probe damage after the actual shield opens, including on repeat attempts.
            if (n.ModNPC?.FullName != "IEoRP/PantheonBoss" || n.ai[0] < 1 || n.dontTakeDamage) continue;
            if (!boss) {
                boss = true;
                Log("combat " + engine.Call("GetPhase", n));
                if (!reconnect) ExerciseHit(n);
            }
            if (snapshot) return;
            var live = ((int Phase, Rectangle Arena, int Timer, bool Transition))engine.Call("GetSnapshot", n.whoAmI);
            if (live.Phase <= 0 || live.Arena.IsEmpty || live.Timer <= 0) return;
            var bolts = Main.projectile.Where(p => p.active && p.ModProjectile?.FullName == "IEoRP/EclipseBolt").ToArray();
            if (bolts.Length == 0) return;
            snapshot = true;
            // Encounter.GetPhase truncates the subpixel player center when it builds the arena.
            // Emit the same integer coordinates even when the local decimal separator is a comma.
            Log($"snapshot {live} ai={n.ai[0]},{n.ai[1]},{(int)n.ai[2]},{(int)n.ai[3]} bolts={bolts.Length} " +
                $"unique={bolts.Select(p => (p.owner, p.identity)).Distinct().Count()}");
        }
    }
}
