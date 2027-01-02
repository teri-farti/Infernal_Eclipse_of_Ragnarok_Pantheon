using Daybreak.Common.Features.InfoIcons;
using Terraria.GameContent.UI.Elements;
using Terraria.IO;

namespace IEoRP.Common.Systems;

[JITWhenModsEnabled("CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
internal static class EclipseWorldList
{
    private static ModSystem fargo = null!, infernum = null!, ragnarok = null!;

    internal static void Install()
    {
        fargo = ModContent.Find<ModSystem>("FargowiltasSouls/ModeHandler");
        infernum = ModContent.Find<ModSystem>("InfernumMode/WorldSaveSystem");
        ragnarok = ModContent.Find<ModSystem>("InfernalEclipseAPI/RagnarokWorldIconManager");
        On_AWorldListItem.GetDifficulty += Difficulty;
        On_UIWorldListItem.DrawSelf += DrawTitle;
    }

    private static bool Flag(WorldFileData file, ModSystem system, string key) =>
        file.TryGetHeaderData(system, out var data) && data.GetBool(key);

    internal static bool IsPantheon(WorldFileData file) =>
        Flag(file, GetInstance<PantheonWorld>(), "PantheonDifficulty") ||
        // 1.7.0 saved these three headers, but the explicit marker was in world data only.
        (Flag(file, fargo, "MasochistWorld") && Flag(file, ragnarok, "RagnarokWorld") &&
            Flag(file, infernum, "InfernumModeActive"));

    internal static bool FargoMode(WorldFileData file, string key) => Flag(file, fargo, key) || IsPantheon(file);

    private static void Difficulty(On_AWorldListItem.orig_GetDifficulty orig, AWorldListItem self, out string text, out Color color)
    {
        orig(self, out text, out color);
        if (IsPantheon(self.Data)) {
            text = PantheonDifficulty.Text("ShortName").Value;
            color = GetInstance<PantheonDifficulty>().ChatTextColor;
        }
        else if (Flag(self.Data, ragnarok, "RagnarokWorld")) {
            text = PantheonDifficulty.Text("Ragnarok").Value;
            color = new Color(255, 151, 68);
        }
        else if (Flag(self.Data, infernum, "InfernumModeActive")) {
            text = PantheonDifficulty.Text("Infernum").Value;
            color = new Color(255, 107, 163);
        }
    }

    // The vanilla difficulty box is 100 px. Keep the full name on the title row
    // when it fits, with the same full text available on the icon for long names.
    private static void DrawTitle(On_UIWorldListItem.orig_DrawSelf orig, UIWorldListItem self, SpriteBatch batch)
    {
        orig(self, batch);
        if (!IsPantheon(self.Data) || !self.Data.IsValid || string.IsNullOrEmpty(self.Data.Name)) return;
        var bounds = self.GetInnerDimensions();
        var mode = GetInstance<PantheonDifficulty>();
        var font = FontAssets.MouseText.Value;
        float width = font.MeasureString(mode.Name.Value).X * .84f;
        if (font.MeasureString(self.Data.GetWorldName(true)).X + 100f + width <= bounds.Width)
            Utils.DrawBorderString(batch, mode.Name.Value, new Vector2(bounds.X + bounds.Width - width - 4f, bounds.Y),
                mode.ChatTextColor, .84f);
    }
}

// Infernum and Ragnarok already supply Daybreak icons through Luminance.
// Add only the three missing entries to the native, scrollable icon strip.
[ExtendsFromMod("Daybreak", "CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
[Autoload(Side = ModSide.Client)]
public sealed class EclipseEternityIcon : WorldIcon
{
    public override string Texture => ModContent.HasAsset("FargowiltasCrossmod/Assets/EternityRevIcon")
        ? "FargowiltasCrossmod/Assets/EternityRevIcon" : "IEoRP/Assets/Menu/EternitySmall";
    public override LocalizedText Description => PantheonDifficulty.Text("Eternity");
    public override float Priority => .21f;
    public override bool IsVisible(WorldFileData file) => EclipseWorldList.FargoMode(file, "EternityWorld");
}

[ExtendsFromMod("Daybreak", "CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
[Autoload(Side = ModSide.Client)]
public sealed class EclipseMasochistIcon : WorldIcon
{
    public override string Texture => ModContent.HasAsset("FargowiltasCrossmod/Assets/MasoDeathIcon")
        ? "FargowiltasCrossmod/Assets/MasoDeathIcon" : "IEoRP/Assets/Menu/MasochistSmall";
    public override LocalizedText Description => PantheonDifficulty.Text("Masochist");
    public override float Priority => .22f;
    public override bool IsVisible(WorldFileData file) => EclipseWorldList.FargoMode(file, "MasochistWorld");
}

[ExtendsFromMod("Daybreak", "CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
[Autoload(Side = ModSide.Client)]
public sealed class EclipsePantheonIcon : WorldIcon
{
    public override string Texture => "IEoRP/Assets/Menu/PantheonModeSmall";
    public override LocalizedText Description => PantheonDifficulty.Text("Name");
    public override float Priority => 1f;
    public override bool IsVisible(WorldFileData file) => EclipseWorldList.IsPantheon(file);
}
