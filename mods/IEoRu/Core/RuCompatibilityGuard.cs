using Terraria.Localization;
using Terraria.ModLoader;

namespace IEoRu.Core;

internal static class RuCompatibilityGuard
{
    internal static bool Russian => Language.ActiveCulture.Name == "ru-RU";
    internal static bool English(string value)
    {
        int run = 0;
        bool english = false;
        foreach (char c in value) {
            if (c is >= 'А' and <= 'я' or 'ё' or 'Ё') return false;
            run = char.IsAsciiLetter(c) ? run + 1 : 0;
            english |= run >= 3;
        }
        return english;
    }
    internal static bool Protected(string name) =>
        name == "CalamityMod" && ModLoader.HasMod("CalamityRuTranslate") ||
        name == "NoxusBoss" && ModLoader.HasMod("NoxusBossRu");
}
