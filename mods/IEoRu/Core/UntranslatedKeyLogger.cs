using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace IEoRu.Core;

internal static class UntranslatedKeyLogger
{
    private static readonly Dictionary<string, (string Source, string Version)> Keys = new(StringComparer.Ordinal);
    private static readonly object ExportGate = new();
    private static readonly Dictionary<string, string> Versions = new(StringComparer.Ordinal);
    private static volatile bool enabled;

    internal static void Toggle(bool on)
    {
        if (Main.dedServ || enabled == on) return;
        enabled = on;
        if (on) {
            Versions.Clear();
            foreach (var mod in ModLoader.Mods)
                if (!RuCompatibilityGuard.Protected(mod.Name)) Versions[mod.Name] = mod.Version.ToString();
            On_LanguageManager.GetText += Observe;
        }
        else { On_LanguageManager.GetText -= Observe; Flush(); }
    }

    private static LocalizedText Observe(On_LanguageManager.orig_GetText orig, LanguageManager manager, string key)
    {
        var text = orig(manager, key);
        if (!enabled || !RuCompatibilityGuard.Russian || !key.StartsWith("Mods.", StringComparison.Ordinal) ||
            key.StartsWith("Mods.IEoOC.", StringComparison.Ordinal) || key.StartsWith("Mods.IEoL.", StringComparison.Ordinal) ||
            key.StartsWith("Mods.IEoRP.", StringComparison.Ordinal) || key.StartsWith("Mods.IEoRu.", StringComparison.Ordinal)) return text;
        lock (Keys)
            if (Keys.Count >= 12000 || Keys.ContainsKey(key)) return text;
        if (key == text.Value || !RuCompatibilityGuard.English(text.Value)) return text;
        var parts = key.Split('.', 3);
        if (parts.Length != 3 || !Versions.TryGetValue(parts[1], out var version)) return text;
        lock (Keys)
            if (enabled && Keys.Count < 12000) Keys.TryAdd(key, (text.Value, version));
        return text;
    }

    internal static bool Flush()
    {
        if (Main.dedServ) return false;
        lock (ExportGate) {
            KeyValuePair<string, (string Source, string Version)>[] snapshot;
            lock (Keys) {
                if (Keys.Count == 0) return false;
                snapshot = System.Linq.Enumerable.ToArray(Keys);
            }
            Array.Sort(snapshot, (a, b) => string.CompareOrdinal(a.Key, b.Key));
            var result = new StringBuilder();
            result.AppendLine("{");
            foreach (var (key, info) in snapshot) {
                result.AppendLine($"// {key.Split('.')[1]} v{info.Version} • {JsonConvert.ToString(info.Source)}");
                result.AppendLine($"{JsonConvert.ToString(key)}: \"\"");
            }
            result.AppendLine("}");
            try {
                string path = Path.Combine(Main.SavePath, "IEoRu_Contributor_MissingKeys.hjson");
                File.WriteAllText(path + ".tmp", result.ToString());
                File.Move(path + ".tmp", path, true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                ModContent.GetInstance<IEoRu>()?.Logger.Warn(ex.Message);
                return false;
            }
        }
    }

    internal static void Clear() { lock (Keys) Keys.Clear(); }
}
