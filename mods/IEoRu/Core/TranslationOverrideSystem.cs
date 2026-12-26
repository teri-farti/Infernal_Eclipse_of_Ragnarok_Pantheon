using System.Collections.Generic;
using Newtonsoft.Json;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace IEoRu.Core;

// tML loads the four ru-RU dictionaries. This pass only fills optional cross-mod gaps.
public sealed class TranslationOverrideSystem : ModSystem
{
    private static readonly Dictionary<string, Dictionary<string, string>> Patches = new();
    internal static bool Register(string key, string translation)
    {
        string[] parts = key.Split('.', 3);
        if (parts.Length != 3 || parts[0] != "Mods" || !ModLoader.HasMod(parts[1]) ||
            RuCompatibilityGuard.Protected(parts[1]) || string.IsNullOrWhiteSpace(translation)) return false;
        string group = "Mods." + parts[1];
        if (!Patches.TryGetValue(group, out var values)) Patches[group] = values = new();
        return values.TryAdd(parts[2], translation);
    }

    public override void OnLocalizationsLoaded()
    {
        if (Main.dedServ) return;
        var cfg = ModContent.GetInstance<Configs.LocalizationConfig>();
        if (cfg == null) return;
        UntranslatedKeyLogger.Toggle(cfg.ContributorMode);
        if (!cfg.FillGaps || !RuCompatibilityGuard.Russian) return;
        foreach (var (group, entries) in Patches) {
            var missing = new Dictionary<string, string>();
            foreach (var (key, value) in entries) {
                string full = group + "." + key;
                if (Language.Exists(full) && RuCompatibilityGuard.English(Language.GetTextValue(full))) missing[key] = value;
            }
            LanguageManager.Instance.LoadLanguageFromFileTextJson(JsonConvert.SerializeObject(
                new Dictionary<string, Dictionary<string, string>> { [group] = missing }), false);
        }
    }

    public override void OnWorldUnload() => UntranslatedKeyLogger.Flush();
    public override void Unload() => Patches.Clear();
}
