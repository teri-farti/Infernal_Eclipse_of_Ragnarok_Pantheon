using Newtonsoft.Json;

namespace IEoOC.Protection;

internal static class SafeBootGuard
{
    internal sealed record Sentinel(string Stage, int Failures, string Suspect);
    private static string PathName => Path.Combine(Main.SavePath, "IEoOC_BootSentinel.json");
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
        Sentinel? previous = null;
        try {
            if (File.Exists(PathName)) previous = JsonConvert.DeserializeObject<Sentinel>(File.ReadAllText(PathName));
        }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.Message); }
        failures = previous is { Stage: "LoadingStarted" } ? Math.Min(99, previous.Failures + 1) : 0;
        Safe = failures >= 2;
        Suspect = previous?.Suspect ?? "";
        if (Safe) {
            var log = Path.Combine(Main.SavePath, "Logs", Main.dedServ ? "server-prev.log" : "client-prev.log");
            try {
                if (File.Exists(log)) Suspect = File.ReadLines(log).LastOrDefault(s =>
                    s.Contains(" at ") || s.Contains("Exception") || s.Contains("Loading Mod"))?.Trim() ?? Suspect;
            }
            catch (IOException) { }
            DiagnosticsLogger.Write($"Safe Boot: {Suspect}");
        }
        Store(new("LoadingStarted", failures, Safe ? Suspect : "PostSetupContent"));
        AppDomain.CurrentDomain.UnhandledException += Failed;
    }

    private static void Store(Sentinel value)
    {
        try {
            File.WriteAllText(PathName + ".tmp", JsonConvert.SerializeObject(value));
            File.Move(PathName + ".tmp", PathName, true);
        }
        catch (Exception ex) { DiagnosticsLogger.Write(ex.Message); }
    }

    internal static void Ready()
    {
        if (Main.dedServ) Clean();
        else Main.OnPostDraw += AtMenu;
    }

    private static void AtMenu(GameTime time)
    {
        if (Main.gameMenu && Main.menuMode == 0) Clean();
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
