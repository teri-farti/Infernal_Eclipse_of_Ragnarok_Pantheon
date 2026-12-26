using System.Text.RegularExpressions;
using Terraria.Localization;
using Terraria.ModLoader;

namespace IEoRu.Core;

internal static class RuCompatibilityGuard
{
    internal static bool Russian => Language.ActiveCulture.Name == "ru-RU";
    internal static bool English(string value) => Regex.IsMatch(value, "[a-zA-Z]{3,}") && !Regex.IsMatch(value, "[а-яА-ЯёЁ]");
    internal static bool Protected(string name) =>
        name == "CalamityMod" && ModLoader.HasMod("CalamityRuTranslate") ||
        name == "NoxusBoss" && ModLoader.HasMod("NoxusBossRu");
}
