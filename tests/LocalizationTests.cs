using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hjson;

internal static class LocalizationTests
{
    private static Dictionary<string, string> Parse(string path)
    {
        using var doc = JsonDocument.Parse(HjsonValue.Load(path).ToString(Stringify.Plain));
        var entries = new Dictionary<string, string>();
        void Visit(JsonElement value, string name)
        {
            if (value.ValueKind == JsonValueKind.Object)
                foreach (var p in value.EnumerateObject()) Visit(p.Value, name == "" ? p.Name : name + "." + p.Name);
            else {
                string text = value.GetString() ?? throw new Exception(path + " " + name);
                if (text.Contains('{') || text.Contains('}')) {
                    try { System.Text.CompositeFormat.Parse(text); }
                    catch (FormatException e) { throw new Exception($"Invalid format in {path} {name}", e); }
                }
                entries.Add(name, text);
            }
        }
        Visit(doc.RootElement, "");
        return entries;
    }

    private static string Arguments(string text) => string.Join("|", Regex.Matches(text, @"\{\d+(?::[^}]+)?\}")
        .Select(match => match.Value).Order());

    public static void Validate(string[]? files = null)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../mods"));
        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mod in new[] { "IEoRP", "IEoOC", "IEoL", "IEoRu" }) {
            expected.Add($"mods/{mod}/Localization/en-US_Mods.{mod}.hjson");
            expected.Add($"mods/IEoRu/Localization/ru-RU_Mods.{mod}.hjson");
            var en = Parse(Path.Combine(root, mod, "Localization", $"en-US_Mods.{mod}.hjson"));
            var ru = Parse(Path.Combine(root, "IEoRu", "Localization", $"ru-RU_Mods.{mod}.hjson"));
            if (en.Count == 0) throw new Exception($"Empty localization {mod}");
            foreach (var key in en.Keys.Union(ru.Keys)) {
                if (!en.TryGetValue(key, out string? english) || !ru.TryGetValue(key, out string? russian) ||
                    (!string.IsNullOrWhiteSpace(english) && string.IsNullOrWhiteSpace(russian)) ||
                    Arguments(english) != Arguments(russian))
                    throw new Exception($"Translation key or format mismatch: {mod}/{key}");
            }
            Console.WriteLine($"{mod} {en.Count} EN/RU keys OK");
        }
        if (files == null) return;
        foreach (var path in files) {
            if (expected.Remove(path)) continue;
            if (path.StartsWith("mods/", StringComparison.Ordinal))
                throw new Exception($"Unpaired or incorrectly cased localization {path}");
            HjsonValue.Load(path);
        }
        if (expected.Count != 0) throw new Exception("Missing " + string.Join(", ", expected));
    }
}
