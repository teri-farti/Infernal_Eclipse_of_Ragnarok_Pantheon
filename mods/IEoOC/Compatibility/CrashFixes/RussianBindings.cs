using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Compatibility.CrashFixes;

// Install before the affected Load/PostSetupContent callbacks. Only adapt the known call shapes.
internal static class RussianBindings
{
    // Correct only the mismatched 1.7.2.8 templates, before tML resolves
    // references and binds arguments. No per-Format interception during play.
    private static void ThoriumFormat(Action<GameCulture> orig, GameCulture culture)
    {
        orig(culture);
        if (culture.Name != "ru-RU") return;
        const string radiant = "Снижает весь урон, кроме лучезарного, на {0}%\nУвеличивает лучезарный урон на {1}%\n" +
            "Увеличивает шанс критического удара лучезарным оружием на {2}%\n";
        var entries = new Dictionary<string, string> {
            ["Buffs.DreamMegaphoneBuff.Description"] = "Урон увеличен на 20%",
            ["Buffs.ProtectiveEnergy.Description"] = "Стойкость к урону увеличена на 5%",
            ["Items.DigitalTuner.Tooltip"] = "Увеличивает симфонический урон на {0}% и шанс критического удара на {1}%\n" +
                "Критические удары ударными инструментами наносят на {0}% больше урона и ненадолго оглушают врагов",
            ["Items.DemonBloodBreastPlate.Tooltip"] = "«Насыщен вечной кровью»\nВраги чаще выбирают вас в качестве цели\nС шансом {0}% полностью предотвращает получаемый урон",
            ["Items.DemonBloodGreaves.Tooltip"] = "«Насыщены вечной кровью»\nУвеличивает скорость передвижения на {0}%",
            ["Items.DreamMegaphone.Tooltip"] = "«ОН ВООБЩЕ ВКЛЮ-Ю-Ю-ЧЁН?!»\nНа 30 секунд увеличивает получаемый вами урон на 40%",
            ["Items.FallenPaladinFaceguard.Tooltip"] = radiant + "Ускоряет регенерацию здоровья",
            ["Items.FallenPaladinGreaves.Tooltip"] = radiant + "Снижает расход маны на {3}%\nУвеличивает скорость передвижения на {4}%\n" +
                "Исцеляющие заклинания восстанавливают дополнительно {5} ед. здоровья",
            ["Items.ForgottenCrossNecklace.Tooltip"] = "Исцеляющие заклинания повышают защиту цели на {0} ед. на {1} сек.\nУвеличивает время неуязвимости после получения урона",
            ["Items.TheLostCross.Tooltip"] = "«Напоминает о старом друге...»\nИсцеляющие заклинания повышают защиту цели на 14 ед. на 15 сек.",
            ["Items.HallowedScythe.Tooltip"] = "Быстро вращает вокруг вас святую косу",
            ["Items.TrueHallowedScythe.Tooltip"] = "Быстро вращает вокруг вас зачарованную косу",
            ["Items.DurasteelBlade.Tooltip"] = "«Шедевр кузнеца»",
            ["Items.SteelBlade.Tooltip"] = "«Искусная работа кузнеца»"
        };
        LanguageManager.Instance.LoadLanguageFromFileTextJson(Newtonsoft.Json.JsonConvert.SerializeObject(
            new Dictionary<string, Dictionary<string, string>> { ["Mods.ThoriumMod"] = entries }), false);
    }

    private static void RedemptionFormat(Action<GameCulture> orig, GameCulture culture)
    {
        orig(culture);
        if (culture.Name != "ru-RU") return;
        LanguageManager.Instance.LoadLanguageFromFileTextJson(Newtonsoft.Json.JsonConvert.SerializeObject(
            new Dictionary<string, Dictionary<string, string>> {
                ["Mods.Redemption.Items.SacredCross"] = new() {
                    ["Tooltip"] = "Увеличивает урон и сопротивление стихии {0} на 12%\n" +
                        "Увеличивает шанс критического удара стихии {0} на 6%\n" +
                        "Критические удары оружием {0} могут высвободить самонаводящуюся светомассу\n" +
                        "Увеличивает длительность неуязвимости после получения урона"
                }
            }), false);
    }

    // A reference to a removed class can fail JIT compilation even for unrelated NPCs.
    // Opt out of just the affected translation component before tML registers it.
    private static void DisableComponent(Mod translation, string id, string component)
    {
        SafeDetourManager.Add("Client/" + id, () => {
            var type = translation.Code.GetType("CalamityRuTranslate.Mods." + component, true)!;
            var enabled = type.GetMethod("IsLoadingEnabled", [typeof(Mod)])!;
            if (enabled.DeclaringType != type || enabled.ReturnType != typeof(bool))
                throw new MissingMethodException(component + ".IsLoadingEnabled");
            return new ILHook(enabled, il => new ILCursor(il).Emit(OpCodes.Ldc_I4_0).Emit(OpCodes.Ret)).Dispose;
        });
    }

    internal static void Install()
    {
        if (!Main.dedServ && ModLoader.TryGetMod("CalamityRuTranslate", out var translation) &&
            translation.Version == new Version(3, 2, 1, 161)) {
            if (ModLoader.TryGetMod("ThoriumMod", out var thorium) && thorium.Version == new Version(1, 7, 2, 8))
                SafeDetourManager.Add("Client/RuThoriumFormat", () => {
                    var load = typeof(LocalizationLoader).GetMethod("LoadModTranslations", [typeof(GameCulture)])!;
                    return new Hook(load, (Action<Action<GameCulture>, GameCulture>)ThoriumFormat).Dispose;
                });
            var skip = new HashSet<string>();
            if (ModLoader.TryGetMod("Redemption", out var red) && red.Version == new Version(0, 8, 0, 4502)) {
                SafeDetourManager.Add("Client/RuSacredCross", () => {
                    var load = typeof(LocalizationLoader).GetMethod("LoadModTranslations", [typeof(GameCulture)])!;
                    return new Hook(load, (Action<Action<GameCulture>, GameCulture>)RedemptionFormat).Dispose;
                });
                foreach (var name in new[] { "GlobalNPC", "GlobalItem", "GlobalTile", "NpcChat", "System" })
                    DisableComponent(translation, "RuRedemption" + name, "Redemption.Redemption" + name);
                foreach (var name in new[] { "CinderChurchPamphlet", "FallenPortrait", "PassivePanelUI", "RedeGlobalButton",
                    "DrawKeepGauntletUI", "TemplarName", "TemplarFullName" })
                    skip.Add("CalamityRuTranslate.Mods.Redemption.MonoMod." + name + "Patch");
            }
            if (ModLoader.TryGetMod("Fargowiltas", out var mutant) && mutant.Version == new Version(3, 3, 6, 7))
                foreach (var name in new[] { "FargoGlobalItem", "LumberjackInfoPanel", "LumberJackBottomPanel",
                    "PotionBagUI", "AddStatOn" })
                    skip.Add("CalamityRuTranslate.Mods.Fargowiltas.MonoMod." + name + "Patch");
            if (skip.Contains("CalamityRuTranslate.Mods.Fargowiltas.MonoMod.AddStatOnPatch"))
                DisableComponent(translation, "RuLegacyStatSheet", "Fargowiltas.FargowiltasSystem");
            if (ModLoader.TryGetMod("FargowiltasSouls", out var souls) && souls.Version == new Version(1, 7, 3, 9))
                DisableComponent(translation, "RuSoulsUI", "FargowiltasSouls.FargowiltasSoulsSystem");
            if (skip.Count > 0) SafeDetourManager.Add("Client/RuLegacyBindings", () => {
                // Both Templar callbacks bind successfully but throw on NPC.FullName with this Redemption.
                var install = translation.Code.GetType("CalamityRuTranslate.Core.MonoMod.MonoModPatcherSystem", true)!
                    .GetMethod("InstallPatchers", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(bool)])!;
                DiagnosticsLogger.Write("PatchId=Client/RuLegacyBindings skip " + string.Join(", ", skip));
                return new ILHook(install, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(MoveType.After, i => i.MatchCall("Terraria.ModLoader.Core.AssemblyManager", "GetLoadableTypes")))
                        throw new InvalidProgramException("Missing patch enumeration");
                    c.EmitDelegate<Func<Type[], Type[]>>(types => types.Where(t => !skip.Contains(t.FullName!)).ToArray());
                }).Dispose;
            });
        }
    }
}
