using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace SubworldQA;

public sealed class ProbeRoom : Subworld
{
    public override int Width => 1200;
    public override int Height => 800;
    public override List<GenPass> Tasks => [new PassLegacy("Test room", (progress, config) => {
        Main.worldSurface = 350;
        Main.rockLayer = 480;
        Main.spawnTileX = 600;
        Main.spawnTileY = 280;
        for (int x = 500; x < 700; x++) {
            var tile = Main.tile[x, 280];
            tile.HasTile = true;
            tile.TileType = TileID.Stone;
        }
    })];
}

public sealed class ReturnProbe : ModSystem
{
    private readonly string folder = Environment.GetEnvironmentVariable("IEO_SUBWORLD_SAVE") ?? "";
    private int step, frames;
    private string inventory = "";
    private static string Inventory() => string.Join("|", Main.LocalPlayer.inventory.Select(
        item => $"{item.type}/{item.stack}/{item.prefix}"));
    private void Log(string message) => File.AppendAllText(Path.Combine(folder, "result.txt"), message + "\n");

    public override void PostSetupContent()
    {
        if (!Main.dedServ && folder.Length > 0 && Path.GetFullPath(Main.SavePath) == Path.GetFullPath(folder))
            Main.OnPostDraw += Frame;
    }

    public override void Unload() => Main.OnPostDraw -= Frame;

    private void Frame(GameTime time)
    {
        try {
            if (step == 0) {
                if (!Main.gameMenu || Main.menuMode != 0 || ++frames < 30) return;
                var file = PlayerFileData.CreateAndSave(new Player { name = "Explorer", statLifeMax = 500, statLife = 500 });
                Player.GetFileData(file.Path, false).SetAsActive();
                WorldFile.GetAllMetadata(Path.Combine(folder, "Worlds", "NetworkQA.wld"), false).SetAsActive();
                Log("Loading world");
                step++;
                frames = 0;
                Main.menuMode = 10;
                WorldGen.playWorld();
                return;
            }
            if (Main.gameMenu || !Main.LocalPlayer.active || Main.netMode != NetmodeID.SinglePlayer) return;
            var player = Main.LocalPlayer;
            var engine = ModLoader.GetMod("IEoOC");
            if (step == 1 && Main.maxTilesX == 4200 && ++frames >= 30) {
                player.inventory[15].SetDefaults(ItemID.Diamond);
                player.inventory[15].stack = 37;
                inventory = Inventory();
                Log("Entering");
                step++;
                frames = 0;
                if (!SubworldSystem.Enter<ProbeRoom>()) throw new Exception("Enter failed");
            }
            else if (step == 2 && Main.maxTilesX == 1200 && SubworldSystem.Current is ProbeRoom && ++frames >= 30) {
                if ((string)engine.Call("GetSubworld") != "SubworldQA/ProbeRoom" || Inventory() != inventory)
                    throw new Exception("Unexpected room or inventory");
                player.frozen = player.isControlledByFilm = Main.blockInput = true;
                var caller = (CommandCaller)Activator.CreateInstance(typeof(Mod).Assembly.GetType(
                    "Terraria.ModLoader.ChatCommandCaller", true), true);
                Log("Calling unstuck");
                step++;
                frames = 0;
                engine.GetContent<ModCommand>().Single(c => c.Command == "ieooc")
                    .Action(caller, "ieooc unstuck", ["unstuck"]);
                if (player.frozen || player.isControlledByFilm || Main.blockInput)
                    throw new Exception("Control flags still set");
            }
            else if (step == 3 && Main.maxTilesX == 4200 && SubworldSystem.Current == null && ++frames >= 30) {
                if ((string)engine.Call("GetSubworld") != "" || Main.worldName != "NetworkQA" ||
                    player.frozen || player.isControlledByFilm || Main.blockInput || Inventory() != inventory)
                    throw new Exception("Unexpected world, controls or inventory after return");
                step++;
                Log("PASS");
                Main.instance.Exit();
            }
        }
        catch (Exception ex) {
            Log("FAIL " + ex);
            Main.instance.Exit();
        }
    }
}
