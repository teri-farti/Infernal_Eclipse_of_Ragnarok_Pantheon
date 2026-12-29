using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

// Play starts us with the runtime installed by Steam in tModLoader/dotnet.
var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath("..", AppContext.BaseDirectory));
var host = Environment.ProcessPath!;
var tml = Path.GetFullPath("..", Path.GetDirectoryName(host)!);
var check = false;
string? workshop = null;
try
{
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--check": check = true; break;
            case "--tml" when i + 1 < args.Length: tml = Path.GetFullPath(args[++i]); break;
            case "--workshop" when i + 1 < args.Length: workshop = Path.GetFullPath(args[++i]); break;
            default: throw new ArgumentException("Usage: Play [--check] [--tml PATH] [--workshop PATH]");
        }
    }
    if (!File.Exists(Path.Combine(tml, "tModLoader.dll")))
        throw new FileNotFoundException("Cannot find tModLoader. Start it once from Steam or specify --tml.");
    workshop ??= Path.GetFullPath("../../workshop/content/1281930", tml);
    var hook = Path.Combine(root, "IEoOC.Bootstrap.dll");
    if (!File.Exists(hook))
        throw new FileNotFoundException("IEoOC.Bootstrap.dll missing. Extract the entire ZIP.");

    Directory.SetCurrentDirectory(root);
    var save = Path.Combine(root, "Save");
    var enabled = JsonSerializer.Deserialize<string[]>(File.ReadAllText("Mods/enabled.json"))!;
    var files = JsonSerializer.Deserialize<Dictionary<string, Package>>(File.ReadAllText("Launcher/packages.json"))!;
    if (files.Count == 0 || enabled.Length != files.Count || !files.Keys.ToHashSet().SetEquals(enabled))
        throw new InvalidDataException("Invalid mod list. Extract the archive into a new folder.");

    Console.WriteLine($"Infernal Eclipse | Checking {enabled.Length} mods...");
    var portable = File.Exists("Launcher/portable");
    var active = portable ? Path.Combine(root, "Mods") : Path.Combine(save, Path.GetFileName(root));
    Directory.CreateDirectory(active);
    var missing = new List<string>();
    foreach (var (name, package) in files)
    {
        if (name.Length == 0 || name.Any(c => !char.IsLetterOrDigit(c) && c != '_'))
            throw new InvalidDataException($"Invalid mod name: {name}");
        var filename = name + ".tmod";
        var target = Path.Combine(active, filename);
        if (Matches(target, package.Sha256))
            continue;
        if (portable)
            throw new InvalidDataException($"Missing or damaged Mods/{filename}. Extract the full ZIP again.");

        var source = Path.Combine(root, "Mods", filename);
        if (!Matches(source, package.Sha256))
        {
            if (package.Workshop == null || !Matches(source = Path.Combine(workshop, package.Workshop, filename), package.Sha256))
            {
                missing.Add($"{name} {package.Version} ({package.Workshop ?? "local"})");
                continue;
            }
        }
        File.Copy(source, target, true);
    }
    if (missing.Count > 0)
        throw new InvalidDataException("Missing or changed mods. Open Workshop.html, install the listed versions in Steam and retry.\n" +
            "If Steam has newer files, check for a pack update or put matching copies in Mods/.\n" +
            string.Join('\n', missing));
    if (Directory.EnumerateFiles(active, "*.tmod", SearchOption.AllDirectories).Count() != enabled.Length)
        throw new InvalidDataException($"Extra mods in {active}. Extract into a clean folder.");

    Directory.CreateDirectory("Save/Mods");
    Directory.CreateDirectory("Save/ModConfigs");
    const string config = "Save/config.json";
    var settings = File.Exists(config) ? JsonNode.Parse(File.ReadAllText(config))!.AsObject() : new JsonObject();
    // A prepared profile should go straight to mod loading on its first run.
    settings["LastLaunchedTModLoaderVersion"] ??= File.ReadAllText("Mods/tmlversion.txt").Trim();
    settings["ModPackActive"] = active;
    settings["Language"] = files.ContainsKey("IEoRu") ? "ru-RU" : "en-US";
    if (File.Exists("ResourcePacks/enabled.json"))
        settings["ResourcePacks"] ??= JsonNode.Parse(File.ReadAllText("ResourcePacks/enabled.json"));
    foreach (var preset in Directory.EnumerateFiles("ModConfigs", "*.json"))
    {
        var target = Path.Combine("Save/ModConfigs", Path.GetFileName(preset));
        if (!File.Exists(target))
            File.Copy(preset, target);
    }
    WriteJson(config, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    WriteJson("Save/Mods/enabled.json", JsonSerializer.Serialize(enabled));
    Console.WriteLine($"{Path.GetFileName(root)} | {enabled.Length} mods | {settings["Language"]} | Ready");
    if (check)
        return 0;

    var start = new ProcessStartInfo(host)
    {
        WorkingDirectory = tml,
        UseShellExecute = false,
        ArgumentList = { "tModLoader.dll", "-tmlsavedirectory", save, "-modpath", Path.Combine(save, "Mods") }
    };
    start.Environment.TryGetValue("DOTNET_STARTUP_HOOKS", out var hooks);
    start.Environment["DOTNET_STARTUP_HOOKS"] = string.IsNullOrEmpty(hooks) ? hook : hooks + Path.PathSeparator + hook;
    start.Environment["SteamAppId"] = "1281930";
    using var game = Process.Start(start)!;
    game.WaitForExit();
    return game.ExitCode;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static bool Matches(string path, string hash)
{
    if (!File.Exists(path))
        return false;
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream)).Equals(hash, StringComparison.OrdinalIgnoreCase);
}

static void WriteJson(string path, string json)
{
    File.WriteAllText(path + ".tmp", json);
    File.Move(path + ".tmp", path, true);
}

record Package(string Version, string Sha256, string? Workshop);
