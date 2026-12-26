using Newtonsoft.Json;
using System.IO.Compression;

namespace IEoOC.Protection;

public sealed class SafeBootGuard : ModSystem
{
    internal sealed record Sentinel(string Stage, int Failures, string Suspect);
    private static string PathName => Path.Combine(Main.SavePath, "IEoOC_BootSentinel.json");
    private static bool Subserver => Environment.GetCommandLineArgs().Contains("-subworld");
    internal static bool Safe { get; private set; }
    internal static string Suspect { get; private set; } = "";

    private static int failures;
    private static void Failed(object sender, UnhandledExceptionEventArgs args)
    {
        if (args.ExceptionObject is Exception ex)
            Store(new("LoadingStarted", failures, ex.TargetSite?.DeclaringType?.FullName ?? ex.GetType().Name));
    }

    internal static void Start()
    {
        if (Subserver) return;
        Sentinel? previous = null;
        try {
            if (File.Exists(PathName)) previous = JsonConvert.DeserializeObject<Sentinel>(File.ReadAllText(PathName));
        }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.Message); }
        failures = previous is { Stage: "LoadingStarted" } ? Math.Min(99, previous.Failures + 1) : 0;
        Safe = failures >= 2;
        Suspect = previous?.Suspect ?? "";
        if (Safe) {
            if (Suspect is "" or "PostSetupContent") Suspect = LastStage() ?? Suspect;
            DiagnosticsLogger.Write($"Safe Boot: {Suspect}");
        }
        Store(new("LoadingStarted", failures, Safe ? Suspect : "PostSetupContent"));
        AppDomain.CurrentDomain.UnhandledException += Failed;
    }

    private static string? LastStage()
    {
        try {
            var archive = new DirectoryInfo(Path.Combine(Logging.LogDir, "Old"));
            if (!archive.Exists) return null;
            foreach (var file in archive.EnumerateFiles("*.zip").OrderByDescending(f => f.LastWriteTimeUtc).Take(5)) {
                using var zip = ZipFile.OpenRead(file.FullName);
                var log = zip.GetEntry(Main.dedServ ? "server.log" : "client.log");
                if (log == null) continue;
                using var reader = new StreamReader(log.Open());
                string? stage = null, error = null;
                while (reader.ReadLine() is { } line) {
                    if (line.Contains("Loading Mod") || line.Contains("Setting up")) stage = line;
                    if (line.Contains("Exception:") || line.Contains("Error Loading Mod")) error = line;
                }
                var clue = error ?? stage;
                return clue?[..Math.Min(400, clue.Length)];
            }
        }
        catch (Exception ex) { DiagnosticsLogger.Write("Boot history: " + ex.Message); }
        return null;
    }

    private static void Store(Sentinel value)
    {
        try {
            File.WriteAllText(PathName + ".tmp", JsonConvert.SerializeObject(value));
            File.Move(PathName + ".tmp", PathName, true);
        }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.Message); }
    }

    public override void PostAddRecipes()
    {
        if (Subserver) return;
        if (Main.dedServ) Clean();
        else Main.OnPostDraw += AtMenu;
    }

    private static void AtMenu(GameTime time)
    {
        if (!Main.gameMenu || Main.menuMode != 0) return;
        Clean();
        if (Safe) SafeBootModalUI.Show();
    }

    internal static void ResetAndReload()
    {
        Clean();
        // Reinstall skipped hooks through the normal loading order.
        Main.menuMode = 10006; // tML 1.4.4 Interface.reloadModsID
    }

    private static void Clean()
    {
        Detach();
        Store(new("CleanBoot", 0, ""));
    }

    internal static void Detach()
    {
        Main.OnPostDraw -= AtMenu;
        AppDomain.CurrentDomain.UnhandledException -= Failed;
    }
}
