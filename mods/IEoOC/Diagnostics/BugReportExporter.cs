using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace IEoOC.Diagnostics;

internal static class BugReportExporter
{
    internal static Func<string> Audit = () => "";
    internal static string GenerationLog = "";

    internal static string Export()
    {
        string folder = Path.Combine(Main.SavePath, "IEoOC_Reports");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"IEoOC_{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.zip");
        WriteReport(path);
        EclipsePanel.Cue("ReportExported");
        return path;
    }

    private static void WriteReport(string path)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void Add(string name, string contents)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            string clean = Regex.Replace(contents, @"(?i)([/\\](?:users|home)[/\\]+)[^/\\\r\n]+", "$1<USER>");
            if (!string.IsNullOrWhiteSpace(Environment.UserName))
                clean = Regex.Replace(clean, @"(?i)(?<![\w<])" + Regex.Escape(Environment.UserName) + @"(?![\w])", "<USER>");
            writer.Write(clean);
        }
        Add("boot.txt", $"Safe Boot = {SafeBootGuard.Safe}\n{SafeBootGuard.Suspect}");
        Add("IEoOC_Diagnostics.log", Read(DiagnosticsLogger.FileName));
        Add("WorldGen.log", Read(GenerationLog));
        Add("worldaudit.txt", Audit());
        Add("diff.txt", DiffCommand.Last);
        Add("patches.txt", string.Join("\n", SafeDetourManager.Active.Order(StringComparer.Ordinal)));
        Add("environment.txt", $"{ModLoader.versionedName}\n{RuntimeInformation.OSDescription}\n" +
            $"{RuntimeInformation.FrameworkDescription}\n{RebalanceConfig.Current.Balance}");
        Add("mods.txt", string.Join("\n", ModLoader.Mods.Select(m =>
            $"{m.Name} {m.Version} {DiffCommand.Hashes.GetValueOrDefault(m.Name)}")));
        foreach (var cfg in DiffCommand.Configs)
            Add($"configs/{cfg.Mod.Name}_{cfg.Name}.json", JsonConvert.SerializeObject(cfg, Formatting.Indented));
    }

    private static string Read(string path)
    {
        if (!File.Exists(path)) return "";
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file);
        return reader.ReadToEnd();
    }
}
