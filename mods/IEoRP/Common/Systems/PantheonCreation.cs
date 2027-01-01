using MonoMod.Cil;
using System.Reflection;
using Terraria.GameContent.UI.Elements;
using Terraria.GameContent.UI.States;

namespace IEoRP.Common.Systems;

[JITWhenModsEnabled("CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
internal static class PantheonCreation
{
    private static UIWorldCreation? selected;

    internal static void Install()
    {
        IL_UIWorldCreation.BuildPage += ExpandPage;
        IL_UIWorldCreation.MakeInfoMenu += ExpandDifficulty;
        On_UIWorldCreation.AddWorldDifficultyOptions += AddOption;
        On_UIWorldCreation.FinishCreatingWorld += (orig, self) => {
            PantheonWorld.Creating = selected == self;
            selected = null;
            orig(self);
        };
    }

    private static void ExpandPage(ILContext il)
    {
        var c = new ILCursor(il);
        c.GotoNext(MoveType.After, i => i.MatchLdcR4(434f), i => i.MatchLdloc(out _),
            i => i.MatchConvR4(), i => i.MatchAdd());
        c.EmitLdcR4(40f);
        c.EmitAdd();
        c.GotoNext(MoveType.After, i => i.MatchLdcI4(280), i => i.MatchLdloc(out _),
            i => i.MatchAdd(), i => i.MatchConvR4());
        c.EmitLdcR4(40f);
        c.EmitAdd();
    }

    private static void ExpandDifficulty(ILContext il)
    {
        var c = new ILCursor(il);
        c.GotoNext(MoveType.After, i => i.MatchCall<UIWorldCreation>("AddWorldDifficultyOptions"),
            i => i.MatchLdloc(out _), i => i.MatchLdcR4(48f));
        c.EmitLdcR4(40f);
        c.EmitAdd();
    }

    private static void AddOption(On_UIWorldCreation.orig_AddWorldDifficultyOptions orig, UIWorldCreation self,
        UIElement container, float top, UIElement.MouseEvent click, string group, float width)
    {
        selected = null;
        int first = container.Children.Count();
        orig(self, container, top, click, group, width);
        var choices = container.Children.Skip(first).ToArray();
        var master = choices.First(b => b.GetType().GetProperty("OptionValue")?.GetValue(b)?.ToString() == "Master");
        var mode = GetInstance<PantheonDifficulty>();
        var option = new GroupOptionButton<bool>(true, mode.Name, mode.ShortDescription, mode.ChatTextColor, null, 1f, .5f, 64f);
        option.Top.Set(choices.Max(b => b.Top.Pixels) + 40f, 0f);
        option.Width.Set(0, 1f);
        option.SetSnapPoint(group, choices.Length);
        option.SetCurrentOption(false);
        var icon = new UIImage(ModContent.Request<Texture2D>("IEoRP/Assets/Menu/PantheonModeSmall")) {
            IgnoresMouseInteraction = true, VAlign = .5f
        };
        icon.Left.Set(6, 0);
        option.Append(icon);
        void ClearSelection(UIMouseEvent _, UIElement element)
        {
            selected = null;
            option.SetCurrentOption(false);
        }
        foreach (var choice in choices) {
            choice.OnLeftMouseDown += ClearSelection;
            choice.OnLeftClick += ClearSelection;
        }
        option.OnLeftClick += (_, _) => {
            // Let the existing handlers reset both Fargo buttons and update the preview.
            master.LeftMouseDown(new UIMouseEvent(master, Main.MouseScreen));
            selected = self;
            option.SetCurrentOption(true);
            master.GetType().GetMethod("SetCurrentOption")!.Invoke(master,
                [Enum.ToObject(master.GetType().GetGenericArguments()[0], 255)]);
        };
        option.OnMouseOver += (_, _) => {
            var text = (UIText)typeof(UIWorldCreation).GetField("_descriptionText", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(self)!;
            text.SetText(mode.ShortDescription);
        };
        option.OnMouseOut += self.ClearOptionDescription;
        container.Append(option);
    }
}
