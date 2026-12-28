using System.Reflection;
using ReLogic.Content;

namespace IEoRP.Menu;

public sealed class MenuConfig : Terraria.ModLoader.Config.ModConfig
{
    public override Terraria.ModLoader.Config.ConfigScope Mode => Terraria.ModLoader.Config.ConfigScope.ClientSide;
    [System.ComponentModel.DefaultValue(false)] public bool SelectPantheon;
}

public sealed class PantheonModMenu : ModMenu
{
    public override bool IsAvailable => !Main.dedServ && (!ModLoader.HasMod("IEoL") || CrossModRefs.Engine.Call("SafeBoot") is true);
    public override string DisplayName {
        get {
            string title = CrossModRefs.Text("Menu");
            if (Main.dedServ || !Main.gameMenu || Terraria.GameContent.FontAssets.MouseText?.IsLoaded != true) return title;
            var font = FontAssets.MouseText.Value;
            float right = 18 + font.MeasureString(Language.GetTextValue("tModLoader.SwitchVersionInfoButton")).X * 1.2f;
            float room = Main.screenWidth - 2 * right;
            float width = font.MeasureString(title).X;
            if (width > room) return "\n" + title + (font.LineSpacing < 26 ? "\n\n\n" : "\n\n");
            float label = font.MeasureString(Language.GetTextValue("tModLoader.ModMenuSwap") + ": ").X;
            return width + label > room ? "\n" + title : title;
        }
    }
    public override int Music => PantheonAudio.Slot(PantheonAudio.Menu, base.Music);
    private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;
    private static string? SavedTheme => typeof(MenuLoader).GetField("LastSelectedModMenu", Flags)?.GetValue(null) as string;
    private string? originalTheme;

    public override void Load()
    {
        if (Main.dedServ) return;
        // InfernalEclipseAPI's ForceMenu overwrites the saved name in PostSetupContent.
        originalTheme = SavedTheme;
        Main.OnPreDraw += SelectDefault;
    }

    public override void Unload()
    {
        if (!Main.dedServ) Main.OnPreDraw -= SelectDefault;
    }

    private void SelectDefault(GameTime time)
    {
        if (!Main.gameMenu || Main.menuMode != 0) return;
        Main.OnPreDraw -= SelectDefault;
        if (!IsAvailable) return;
        const string api = "InfernalEclipseAPI/InfernalEclipseSkyMenu";
        var saved = SavedTheme;
        bool forced = saved == api && (originalTheme == FullName || originalTheme == api ||
            originalTheme == "Terraria/MenutML" || originalTheme?.StartsWith("IEoL/") == true);
        var known = typeof(MenuLoader).GetField("KnownMenuSaveString", Flags)?.GetValue(null) as string;
        // 1.4.4 has no public setter. Queue one normal transition, with OnDeselected/OnSelected.
        if (ModContent.GetInstance<MenuConfig>().SelectPantheon || forced || saved?.StartsWith("IEoL/") == true ||
            (saved == "Terraria/MenutML" && known?.Split(',').Contains(FullName) == false))
            typeof(MenuLoader).GetField("switchToMenu", Flags)?.SetValue(null, this);
    }

    public override Asset<Texture2D> Logo => Request<Texture2D>("IEoRP/Assets/Menu/Logo", AssetRequestMode.ImmediateLoad);

    public override bool PreDrawLogo(SpriteBatch spriteBatch, ref Vector2 logoDrawCenter, ref float logoRotation,
        ref float logoScale, ref Color drawColor)
    {
        if (Main.dedServ) return false;
        var sky = Request<Texture2D>("IEoRP/Assets/Menu/Eclipse", AssetRequestMode.ImmediateLoad).Value;
        float fit = Math.Max(Main.screenWidth / (float)sky.Width, Main.screenHeight / (float)sky.Height);
        spriteBatch.Draw(sky, new Vector2(Main.screenWidth, Main.screenHeight) / 2, null,
            Color.White, 0, sky.Size() / 2, fit, SpriteEffects.None, 0);
        logoRotation = 0;
        logoScale = Math.Min(1, Main.screenWidth * .76f / Logo.Value.Width);
        logoDrawCenter.Y = 86;
        drawColor = Color.White;
        return true;
    }
}
