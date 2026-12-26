using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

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
                foreach (var key in new[] { "PantheonBoss", "CinderAnchor", "TideAnchor", "AstralAnchor" }) {
                    var n = Main.npc[0];
                    n.SetDefaults(rp.Find<ModNPC>(key).Type);
                    n.whoAmI = 0;
                    n.active = true;
                    n.target = 0;
                    n.Center = player.Center - new Vector2(0, 320);
                    int phases = key == "PantheonBoss" ? 4 : 3;
                    for (int phase = 1; phase <= phases; phase++) {
                        n.life = (int)(n.lifeMax * (1f - (phase - 1f) / phases)) - 1;
                        for (int tick = 0; tick < 200; tick++) n.ModNPC.AI();
                        var state = ((int Phase, Rectangle Arena, int Timer, bool Transition))oc.Call("GetPhase", n);
                        if (n.ai[0] != phase || !float.IsFinite(n.velocity.LengthSquared()) || n.dontTakeDamage ||
                            state.Phase != phase || state.Arena.IsEmpty || state.Transition || state.Timer <= 0)
                            throw new Exception($"{key} phase {phase} failed with {state}");
                        File.AppendAllText(file, $"{key} {state}\n");
                    }
                    n.ModNPC.OnKill();
                    n.active = false;
                }
                var item = new Item(rp.Find<ModItem>("EclipseScepter").Type);
                var stats = ((string, string, float, int Damage, string[]))rp.Call("ClassStats", player, item);
                if (stats.Damage <= 0) throw new Exception("Class conversion failed");
                int count = 0;
                foreach (var bolt in Main.ActiveProjectiles) {
                    if (bolt.ModProjectile?.Mod != rp) continue;
                    if (bolt.ModProjectile.CanDamage() != false) throw new Exception("Unsafe telegraph");
                    bolt.timeLeft = 180;
                    if (bolt.ModProjectile.CanDamage() == false) throw new Exception("Inactive attack");
                    count++;
                    bolt.active = false;
                }
                if (count == 0) throw new Exception("No projectiles");
                File.AppendAllText(file, $"PASS bolts={count}\n");
            }
            catch (Exception ex) { File.AppendAllText(file, "FAIL " + ex); }
            finally {
                Main.player[0].active = false;
                Main.OnTickForThirdPartySoftwareOnly += StopServer;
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
