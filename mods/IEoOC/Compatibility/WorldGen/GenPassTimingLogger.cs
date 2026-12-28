using System.Diagnostics;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Terraria.IO;
using Terraria.WorldBuilding;

namespace IEoOC.Compatibility.WorldGen;

public sealed class GenPassTimingLogger : ModSystem
{
    internal static string PathName => Path.Combine(Main.SavePath, "IEoOC_WorldGen_" +
        string.Concat(Main.worldName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".log");
    private static int sequence;
    private static bool active;
    private static readonly Dictionary<string, (Rectangle Area, uint[] Data)> Images = new();

    public override void Load()
    {
        // Preserve GenPass identity and let other ModifyWorldGenTasks callbacks reorder the list.
        SafeDetourManager.Add("GenPass", () => {
            var method = typeof(GenPass).GetMethod(nameof(GenPass.Apply))!;
            var hook = new Hook(method, (Action<Action<GenPass, GenerationProgress, GameConfiguration>,
                GenPass, GenerationProgress, GameConfiguration>)Apply);
            return hook.Dispose;
        });
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        if (Main.ActiveWorldFileData is { IsCloudSave: false } world && File.Exists(world.Path) &&
            !WorldSnapshotManager.Capture("WorldGen").GetAwaiter().GetResult())
            throw new IOException(DiffCommand.Text("BackupFailed"));
    }

    internal static void Begin()
    {
        sequence = 0;
        active = true;
        Images.Clear();
        BugReportExporter.GenerationLog = PathName;
        Log($"WorldGen seed={WorldAuditSystem.Seed} {Main.maxTilesX}x{Main.maxTilesY}");
    }

    internal static void End() { active = false; Images.Clear(); }

    internal static void Log(string line)
    {
        try { File.AppendAllText(BugReportExporter.GenerationLog, line + "\n"); }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.Message); }
    }

    private static void Apply(Action<GenPass, GenerationProgress, GameConfiguration> orig,
        GenPass pass, GenerationProgress progress, GameConfiguration config)
    {
        if (!active) { orig(pass, progress, config); return; }
        string name = pass.Name;
        int id = ++sequence;
        Log($"{id} begin {name}");
        WorldAuditSystem.BeforePass(name);
        long start = Stopwatch.GetTimestamp();
        try { orig(pass, progress, config); }
        catch (Exception ex) {
            Log($"{id} failed {ex}");
            WorldAuditSystem.Generating = false;
            End();
            throw;
        }
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        int overwritten = Measure();
        WorldAuditSystem.Discover(name);
        ProgressionChestGuard.Observe();
        foreach (var zone in WorldAuditSystem.Map.Zones.Values)
            if (zone.Status != ZoneStatus.Missing && !Images.ContainsKey(zone.Key)) {
                var rect = zone.Bounds;
                var data = new uint[rect.Width * rect.Height];
                Scan(rect, data);
                Images[zone.Key] = (rect, data);
            }
        Log($"{id} end {name} {ms:F2}ms changed={overwritten}");
    }

    private static int Measure()
    {
        int changed = 0;
        foreach (var image in Images.Values) changed += Scan(image.Area, image.Data);
        return changed;
    }

    private static int Scan(Rectangle rect, uint[] data)
    {
        int changed = 0, index = 0;
        for (int x = rect.Left; x < rect.Right; x++)
            for (int y = rect.Top; y < rect.Bottom; y++) {
                var t = Main.tile[x, y];
                uint next = ((uint)t.WallType << 16) | (t.HasTile ? t.TileType + 1u : 0u);
                if (data[index] != next) { data[index] = next; changed++; }
                index++;
            }
        return changed;
    }

    public override void PostSetupContent()
    {
        CrashFixes.TileFrameGuard.Install();
        CrashFixes.WorldPlacements.Install();
        foreach (string mod in new[] { "InfernumSOTSSanctuaryAdjuster", "HomewardWorldGenFix" })
            if (ModLoader.TryGetMod(mod, out var companion))
                DiagnosticsLogger.Write($"WorldGen delegated to {mod} {companion.Version}");
        if (ModLoader.HasMod("ThoriumMod"))
            SafeDetourManager.Add("ThoriumSeedGuard", () => {
                On_WorldGen.KillTile_ShouldDropSeeds += SeedDrop;
                return () => On_WorldGen.KillTile_ShouldDropSeeds -= SeedDrop;
            });
        if (!ModLoader.TryGetMod("SOTS", out var sots) || ModLoader.HasMod("InfernumSOTSSanctuaryAdjuster")) return;
        SafeDetourManager.Add("SanctuaryShift", () => {
            var method = sots.Code.GetType("SOTS.WorldgenHelpers.SanctuaryWorldgenHelper")?
                .GetMethod("DetermineSpawnLocation", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    Type.EmptyTypes) ?? throw new MissingMethodException();
            var hook = new Hook(method, (Func<Func<int>, int>)PlaceSanctuary);
            return hook.Dispose;
        });
    }

    // Some placement passes temporarily clear WorldGen.gen. BirdFeederGlobalItem
    // must not look up a ModPlayer while creating a world with no clients.
    private static bool SeedDrop(On_WorldGen.orig_KillTile_ShouldDropSeeds orig, int x, int y)
        => !(active && Main.dedServ && !Netplay.HasClients) && orig(x, y);

    private static int PlaceSanctuary(Func<int> orig)
    {
        int x = orig();
        if (!active || !WorldProtectionConfig.Current.ProtectStructures) return x;
        var proposed = new Rectangle(x - 410, Main.UnderworldLayer + 5, 820, Main.maxTilesY - Main.UnderworldLayer - 60);
        var map = WorldAuditSystem.Map;
        if (!map.Inside(proposed)) return x;
        var zone = map.Reserve(new("sanctuary", "SOTS", 90, proposed, ZoneStatus.Missing), proposed.Top, proposed.Bottom);
        return zone.Status == ZoneStatus.Shifted ? zone.Bounds.Center.X : x;
    }
}
