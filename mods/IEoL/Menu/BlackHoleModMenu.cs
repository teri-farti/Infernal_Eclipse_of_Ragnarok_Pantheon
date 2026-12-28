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
using IEoL.Configs;
using Terraria.Audio;

namespace IEoL.Menu;

public sealed class BlackHoleModMenu : ModMenu
{
    public override bool IsAvailable => !Main.dedServ && !GraphicsCapabilities.SafeBoot;
    public override string DisplayName {
        get {
            string title = Language.GetTextValue("Mods.IEoL.Menu");
            string theme = Language.GetTextValue("Mods.IEoL.BlackHoleTheme");
            // MenuLoader centres the entire label beside the version switcher.
            return Main.screenWidth < 1560 ? theme + "\n" + title : $"{title} ({theme})";
        }
    }
    public override int Music {
        get {
            if (Main.dedServ || !SoundEngine.IsAudioSupported || !IsAvailable) return base.Music;
            int slot = ModContent.GetInstance<VisualConfig>().MenuMusic switch {
                MenuMusicSource.BlackHole => MusicLoader.GetMusicSlot("IEoL/Assets/Music/BlackHoleMenu"),
                MenuMusicSource.Pantheon when ModLoader.TryGetMod("IEoRP", out var rp) &&
                    rp.Call("MenuMusic") is int pantheon => pantheon,
                _ => 0
            };
            return slot > 0 ? slot : base.Music;
        }
    }
    public override Asset<Texture2D> Logo => Mod.Assets.Request<Texture2D>("Assets/Menu/Logo", AssetRequestMode.ImmediateLoad);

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

    private void SelectDefault(GameTime time)
    {
        if (!Main.gameMenu || Main.menuMode != 0) return;
        Main.OnPreDraw -= SelectDefault;
        if (!IsAvailable) return;
        const string api = "InfernalEclipseAPI/InfernalEclipseSkyMenu";
        var saved = SavedTheme;
        bool forced = saved == api && (originalTheme == FullName || originalTheme == api ||
            originalTheme == "Terraria/MenutML" || originalTheme?.StartsWith("IEoRP/") == true);
        var known = typeof(MenuLoader).GetField("KnownMenuSaveString", Flags)?.GetValue(null) as string;
        // 1.4.4 has no public setter. Queue one normal transition, with OnDeselected/OnSelected.
        if (ModContent.GetInstance<VisualConfig>().SelectBlackHole || forced || saved?.StartsWith("IEoRP/") == true ||
            (saved == "Terraria/MenutML" && known?.Split(',').Contains(FullName) == false))
            typeof(MenuLoader).GetField("switchToMenu", Flags)?.SetValue(null, this);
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
