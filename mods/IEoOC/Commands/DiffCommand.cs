using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Terraria.ModLoader.Config;

namespace IEoOC.Commands;

public sealed class DiffCommand : ModCommand
{
    internal static readonly Dictionary<string, string> Hashes = new();
    private static readonly Dictionary<string, string> Remote = new();
    internal static string Last = "";
    private static long next;
    internal static void ResetPeer()
    {
        Remote.Clear();
        Last = "";
        next = 0;
    }
    public override string Command => "ieooc";
    public override CommandType Type => CommandType.Chat | CommandType.Console;
    public override string Description => Text("Help");
    internal static string Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.IEoOC." + key, args);

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (caller.CommandType == CommandType.Console) StructureRepairSystem.Schedule(() => Execute(caller, args));
        else Execute(caller, args);
    }

    private void Execute(CommandCaller caller, string[] args)
    {
        switch (args.FirstOrDefault()?.ToLowerInvariant()) {
            case "worldaudit": WorldAuditCommand.Run(caller); break;
            case "repair": RepairCommand.Run(caller, args); break;
            case "unstuck": UnstuckCommand.Run(caller); break;
            case "perf": PerfCommand.Run(caller); break;
            case "report":
                try { caller.Reply(Text("Report", BugReportExporter.Export())); }
                catch (Exception ex) { DiagnosticsLogger.Write(ex.ToString()); caller.Reply(Text("Failed")); }
                break;
            case "diff":
                if (Environment.TickCount64 < next) return;
                next = Environment.TickCount64 + 3000;
                if (Main.netMode == NetmodeID.MultiplayerClient) Core.IEoOC.Packet(Op.Diff).Send();
                else {
                    var lines = Manifest().Select(row => $"{row.Key} {row.Value}").ToArray();
                    Last = string.Join("\n", lines);
                    foreach (var line in lines) caller.Reply(line);
                }
                break;
            case "reset":
                if (Main.netMode == NetmodeID.MultiplayerClient) Core.IEoOC.Packet(Op.Reset).Send();
                else { ModCallRouter.Reset(); caller.Reply(Text("Reset")); }
                break;
            default: caller.Reply(Description); break;
        }
    }

    internal static void Clear()
    {
        Hashes.Clear();
        Remote.Clear();
        Last = "";
    }

    internal static void Cache()
    {
        var property = typeof(Mod).GetProperty("File", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (Mod mod in ModLoader.Mods) {
            var file = property?.GetValue(mod);
            var path = file?.GetType().GetField("path")?.GetValue(file) as string;
            if (path == null) { Hashes[mod.Name] = "embedded"; continue; }
            try {
                using var stream = File.OpenRead(path);
                Hashes[mod.Name] = Convert.ToHexString(SHA256.HashData(stream));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                Hashes[mod.Name] = "unreadable";
                DiagnosticsLogger.Write($"{mod.Name}: {ex.Message}");
            }
        }
    }

    internal static IEnumerable<ModConfig> Configs => ModLoader.Mods
        .Where(m => m.Name is "IEoOC" or "IEoRP" or "IEoRu" or "IEoL")
        .SelectMany(m => Terraria.ModLoader.Core.AssemblyManager.GetLoadableTypes(m.Code)
            .Where(t => !t.IsAbstract && typeof(ModConfig).IsAssignableFrom(t))
            .Select(t => m.GetConfig(t.Name))).OfType<ModConfig>();

    // These legacy IDs predate the Client/ convention. They are registered
    // only on a graphical client. Keep shared Perf/ hooks (including all
    // three Soul procs), mod hashes and server configs in the comparison.
    private static bool ClientPresentation(string name) => name is
        "Compatibility/RedemptionMPNotice" or "Perf/Bloom" or "Perf/ChestUsers" or
        "Perf/EmptyParticleBatches" or "Perf/EmptyPolarity" or "Perf/EmptySmoke" or
        "Perf/EntropyTrails" or "Perf/InactiveDust" or "Perf/LayerOrder" or
        "Perf/ParticleBuffers" or "Perf/ParticleLayers" or "Perf/RecipeGrid" or
        "Perf/ShadowLookup" or "Perf/SoulSkillIcons" or "Perf/UseInventoryModule" or
        "Perf/UseInventoryNoFavoritesModule";

    internal static Dictionary<string, string> Manifest()
    {
        var rows = new Dictionary<string, string>();
        foreach (Mod mod in ModLoader.Mods)
            if (mod.Side != ModSide.Server && (mod.Side != ModSide.Client || ClientSideSyncGuard.Allowed(mod)))
                rows["mod/" + mod.Name] = $"{mod.Version} {Hashes.GetValueOrDefault(mod.Name)}";
        foreach (var cfg in Configs.Where(c => c.Mode == ConfigScope.ServerSide))
            rows["config/" + cfg.FullName] = Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(cfg))));
        foreach (string name in SafeDetourManager.Active.Where(n => !n.StartsWith("Visual", StringComparison.Ordinal) && !n.StartsWith("Server/", StringComparison.Ordinal) &&
            !n.StartsWith("Client/", StringComparison.Ordinal) && n is not ("AudioChannels" or "WeaponAudio" or "EnemyAudio" or "AmbienceBiomes") &&
            !n.EndsWith("/AudioGuard", StringComparison.Ordinal) && !ClientPresentation(n))) rows["patch/" + name] = "on";
        var config = CompatibilityConfig.Current;
        rows["patch/PrioritySync"] = config.PrioritySync.ToString();
        rows["patch/Reconnect"] = config.Reconnect.ToString();
        return rows;
    }

    internal static void Send(int peer)
    {
        var chunks = Manifest().Chunk(32).ToArray();
        for (int i = 0; i < chunks.Length; i++) {
            var p = Core.IEoOC.Packet(Op.Result);
            p.Write(i == 0);
            p.Write(i == chunks.Length - 1);
            p.Write((byte)chunks[i].Length);
            foreach (var (name, value) in chunks[i]) { p.Write(name); p.Write(value); }
            p.Send(peer);
        }
    }

    internal static void Receive(BinaryReader r)
    {
        if (r.ReadBoolean()) Remote.Clear();
        bool done = r.ReadBoolean();
        int count = r.ReadByte();
        if (count > 32 || Remote.Count > 8192) throw new InvalidDataException();
        for (int i = 0; i < count; i++) Remote[r.ReadString()] = r.ReadString();
        if (!done) return;
        var local = Manifest();
        var report = new List<string>();
        int differences = 0;
        foreach (var k in local.Keys.Union(Remote.Keys).Order()) {
            string a = local.GetValueOrDefault(k, "—"), b = Remote.GetValueOrDefault(k, "—");
            if (a == b && !a.Contains("unreadable")) continue;
            if (k.StartsWith("mod/") && b == "—" && ModLoader.TryGetMod(k[4..], out var m) && ClientSideSyncGuard.Allowed(m))
                report.Add(Text("Allowed", m.Name));
            else { differences++; report.Add(Text("Mismatch", k, a, b)); }
        }
        report.Add(Text("Count", differences));
        Last = string.Join("\n", report);
        foreach (var line in report) Main.NewText(line);
    }
}
