using MonoMod.Cil;
using ReLogic.Content;
using System.Reflection;
using Terraria.GameContent.UI.Elements;
using Terraria.GameContent.UI.States;

namespace IEoRP.Common.Systems;

[JITWhenModsEnabled("CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
internal static class PantheonCreation
{
    private static UIWorldCreation? selected;
    private static EclipseChoice choice;
    private const float ExtraHeight = 80f;
    private static readonly FieldInfo Description = typeof(UIWorldCreation).GetField("_descriptionText",
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!;

    internal static void Install()
    {
        IL_UIWorldCreation.BuildPage += ExpandPage;
        IL_UIWorldCreation.MakeInfoMenu += ExpandDifficulty;
        IL_UIWorldCreationPreview.DrawSelf += Preview;
        EclipseWorldList.Install();
        On_UIWorldCreation.AddWorldDifficultyOptions += AddOption;
        On_UIWorldCreation.ClearOptionDescription += (orig, self, evt, element) => {
            orig(self, evt, element);
            if (selected == self) ShowSelection(self);
            else ((UIText)Description.GetValue(self)!).Recalculate();
        };
        On_UIWorldCreation.FinishCreatingWorld += (orig, self) => {
            PantheonWorld.Creating = selected == self ? choice : EclipseChoice.None;
            selected = null;
            choice = EclipseChoice.None;
            orig(self);
        };
    }

    private static void ShowSelection(UIWorldCreation self, LocalizedText? hover = null)
    {
        string key = choice switch {
            EclipseChoice.Infernum => "InfernumSummary",
            EclipseChoice.Ragnarok => "RagnarokSummary",
            _ => "Summary"
        };
        var text = (UIText)Description.GetValue(self)!;
        text.SetText(hover ?? PantheonDifficulty.Text(key));
        // Localized defaults can leave a stale minimum width on the first frame.
        text.Recalculate();
    }

    private static void ExpandPage(ILContext il)
    {
        var c = new ILCursor(il);
        c.GotoNext(MoveType.After, i => i.MatchLdcR4(434f), i => i.MatchLdloc(out _),
            i => i.MatchConvR4(), i => i.MatchAdd());
        c.EmitLdcR4(ExtraHeight);
        c.EmitAdd();
        c.GotoNext(MoveType.After, i => i.MatchLdcR4(170f));
        c.EmitLdcR4(40f);
        c.EmitSub();
        c.GotoNext(MoveType.After, i => i.MatchLdcI4(280), i => i.MatchLdloc(out _),
            i => i.MatchAdd(), i => i.MatchConvR4());
        c.EmitLdcR4(ExtraHeight);
        c.EmitAdd();
    }

    private static void ExpandDifficulty(ILContext il)
    {
        var c = new ILCursor(il);
        c.GotoNext(MoveType.After, i => i.MatchCall<UIWorldCreation>("AddWorldDifficultyOptions"),
            i => i.MatchLdloc(out _), i => i.MatchLdcR4(48f));
        c.EmitLdcR4(ExtraHeight);
        c.EmitAdd();
    }

    // Replace just the two difficulty layers. Terraria still draws the selected
    // world size, evil, and frame, and Fargo keeps its own preview branches.
    private static void Preview(ILContext il)
    {
        foreach (var field in new[] { "_BackgroundExpertTexture", "_BackgroundMasterTexture", "_BunnyExpertTexture", "_BunnyMasterTexture" }) {
            bool bunny = field.StartsWith("_Bunny", StringComparison.Ordinal);
            var c = new ILCursor(il);
            c.GotoNext(MoveType.After, i => i.MatchLdfld<UIWorldCreationPreview>(field));
            c.EmitDelegate<Func<Asset<Texture2D>, Asset<Texture2D>>>(original => {
                if (selected == null) return original;
                string? path = (choice, bunny) switch {
                    (EclipseChoice.Infernum, false) => "IEoRP/Assets/Menu/InfernumSky",
                    (EclipseChoice.Infernum, true) => "IEoRP/Assets/Menu/InfernumBunny",
                    (EclipseChoice.Ragnarok, false) => "IEoRP/Assets/Menu/RagnarokSky",
                    (EclipseChoice.Ragnarok, true) => "IEoRP/Assets/Menu/RagnarokBunny",
                    (EclipseChoice.Pantheon, false) => "IEoRP/Assets/Menu/PantheonSky",
                    (EclipseChoice.Pantheon, true) => "IEoRP/Assets/Menu/PantheonBunny",
                    _ => null
                };
                return path == null ? original : ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad);
            });
        }
    }

    private static void AddOption(On_UIWorldCreation.orig_AddWorldDifficultyOptions orig, UIWorldCreation self,
        UIElement container, float top, UIElement.MouseEvent click, string group, float width)
    {
        selected = null;
        choice = EclipseChoice.None;
        int first = container.Children.Count();
        orig(self, container, top, click, group, width);
        var choices = container.Children.Skip(first).ToArray();
        UIElement Find(string name) => choices.Single(b => b.GetType().GetProperty("OptionValue")?.GetValue(b)?.ToString() == name);
        var master = Find("Master");
        var expert = Find("Expert");
        var maso = Find("Masochist");
        float y = choices.Max(b => b.Top.Pixels) + 40f;
        var options = new Dictionary<EclipseChoice, GroupOptionButton<bool>>();
        Add(EclipseChoice.Infernum, "Infernum", "InfernumSummary", new Color(255, 107, 163),
            ModContent.HasAsset("InfernumMode/icon_small") ? "InfernumMode/icon_small" : "IEoRP/Assets/Menu/InfernumSmall");
        Add(EclipseChoice.Ragnarok, "Ragnarok", "RagnarokSummary", new Color(255, 151, 68),
            ModContent.HasAsset("InfernalEclipseAPI/Assets/Textures/Symbols/IEoRIcon")
                ? "InfernalEclipseAPI/Assets/Textures/Symbols/IEoRIcon" : "IEoRP/Assets/Menu/RagnarokSmall");
        Add(EclipseChoice.Pantheon, "Name", "Summary", GetInstance<PantheonDifficulty>().ChatTextColor, "IEoRP/Assets/Menu/PantheonModeSmall");

        void ClearSelection(UIMouseEvent _, UIElement element)
        {
            selected = null;
            choice = EclipseChoice.None;
            foreach (var button in options.Values) button.SetCurrentOption(false);
            self.ClearOptionDescription(_, element);
        }
        foreach (var button in choices) {
            button.OnLeftMouseDown += ClearSelection;
            button.OnLeftClick += ClearSelection;
        }

        void Add(EclipseChoice value, string title, string summary, Color tint, string texture)
        {
            bool full = value == EclipseChoice.Pantheon;
            var description = PantheonDifficulty.Text(summary);
            var option = new GroupOptionButton<bool>(true, PantheonDifficulty.Text(title), description, tint, null, 1f, .5f, 60f);
            option.Top.Set(y + (full ? 40f : 0f), 0);
            option.Width.Set(full ? 0f : -5f, full ? 1f : .5f);
            if (value == EclipseChoice.Ragnarok) option.Left.Set(5f, .5f);
            option.SetSnapPoint(group, choices.Length + options.Count);
            options.Add(value, option);
            var icon = new UIImage(ModContent.Request<Texture2D>(texture, AssetRequestMode.ImmediateLoad)) { IgnoresMouseInteraction = true, VAlign = .5f };
            icon.Left.Set(6, 0);
            option.Append(icon);
            option.OnLeftClick += (_, _) => {
                var basis = value == EclipseChoice.Infernum ? expert : master;
                basis.LeftMouseDown(new UIMouseEvent(basis, Main.MouseScreen));
                selected = self;
                choice = value;
                ShowSelection(self);
                option.SetCurrentOption(true);
                if (full) {
                    options[EclipseChoice.Ragnarok].SetCurrentOption(true);
                    // Set only the highlight. Fargo's own click would replace our preview.
                    maso.GetType().GetMethod("SetCurrentOption")!.Invoke(maso,
                        [maso.GetType().GetProperty("OptionValue")!.GetValue(maso)]);
                }
            };
            option.OnMouseOver += (_, _) => ShowSelection(self, description);
            option.OnMouseOut += self.ClearOptionDescription;
            container.Append(option);
        }
    }
}
