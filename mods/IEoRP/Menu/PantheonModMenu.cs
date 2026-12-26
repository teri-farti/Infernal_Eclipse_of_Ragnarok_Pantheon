using ReLogic.Content;

namespace IEoRP.Menu;

public sealed class PantheonModMenu : ModMenu
{
    public override bool IsAvailable => !Main.dedServ && (!ModLoader.HasMod("IEoL") || CrossModRefs.Engine.Call("SafeBoot") is true);
    public override string DisplayName => CrossModRefs.Text("Menu");
    public override void Load()
    {
        if (!Main.dedServ) Main.OnPreDraw += SelectDefault;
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
        // MenuLoader has no public setter in 1.4.4. Queue its normal transition
        // once, only on the stock theme or on recovery from the IEoL theme.
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var loader = typeof(MenuLoader);
        var saved = loader.GetField("LastSelectedModMenu", flags)?.GetValue(null) as string;
        var known = loader.GetField("KnownMenuSaveString", flags)?.GetValue(null) as string;
        if (saved?.StartsWith("IEoL/") == true || (saved?.EndsWith("/MenutML") == true &&
            known?.Split(',').Contains(FullName) == false))
            loader.GetField("switchToMenu", flags)?.SetValue(null, this);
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
