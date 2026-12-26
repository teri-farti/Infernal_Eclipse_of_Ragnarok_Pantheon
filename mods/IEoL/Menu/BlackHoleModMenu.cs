using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using IEoL.Core;

namespace IEoL.Menu;

public sealed class BlackHoleModMenu : ModMenu
{
    public override bool IsAvailable => !Main.dedServ && !GraphicsCapabilities.SafeBoot;
    public override string DisplayName => Language.GetTextValue("Mods.IEoL.Menu");
    public override Asset<Texture2D> Logo => Mod.Assets.Request<Texture2D>("Assets/Menu/Logo", AssetRequestMode.ImmediateLoad);

    public override void Load()
    {
        if (!Main.dedServ) Main.OnPreDraw += SelectDefault;
    }

    private void SelectDefault(GameTime time)
    {
        if (!Main.gameMenu || Main.menuMode != 0) return;
        Main.OnPreDraw -= SelectDefault;
        if (!IsAvailable) return;
        // The 1.4.4 loader falls back to stock when the saved theme is
        // unavailable. Promote the base theme once, then honor manual switches.
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var loader = typeof(MenuLoader);
        var saved = loader.GetField("LastSelectedModMenu", flags)?.GetValue(null) as string;
        var known = loader.GetField("KnownMenuSaveString", flags)?.GetValue(null) as string;
        if (saved?.StartsWith("IEoRP/") == true || (saved?.EndsWith("/MenutML") == true &&
            known?.Split(',').Contains(FullName) == false))
            loader.GetField("switchToMenu", flags)?.SetValue(null, this);
    }

    public override void Unload()
    {
        if (!Main.dedServ) Main.OnPreDraw -= SelectDefault;
    }

    public override void OnDeselected() => BlackHoleRenderer.Release();

    public override bool PreDrawLogo(SpriteBatch spriteBatch, ref Vector2 logoDrawCenter, ref float logoRotation,
        ref float logoScale, ref Color drawColor)
    {
        if (!IsAvailable) return false;
        BlackHoleRenderer.Composite(spriteBatch);
        drawColor = Color.White;
        logoRotation = 0;
        logoScale = Math.Min(1, Main.screenWidth * .76f / Logo.Value.Width);
        logoDrawCenter.Y = 86;
        return true;
    }
}
