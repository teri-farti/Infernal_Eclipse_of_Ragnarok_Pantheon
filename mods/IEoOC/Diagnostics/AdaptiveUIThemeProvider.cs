using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.IO;

namespace IEoOC.Diagnostics;

// Cache only on the drawing client. Pack changes fire before source replacement,
// so defer all requests and GPU reads until the next panel is actually drawn.
internal static class AdaptiveUIThemeProvider
{
    private static AssetSourceController? controller;
    private static InterfaceTheme mode;
    private static Texture2D? background, border, track, thumb;
    private static NativePanel? panel;
    private static Color fill, stroke;
    private static readonly Color Gold = new(255, 222, 125);
    internal static Color Accent { get; private set; } = Gold;
    internal static Color Muted { get; private set; } = new(201, 215, 245);
    internal static Color Ink { get; private set; } = new(25, 34, 69);
    internal static bool Dark { get; private set; }

    private sealed class NativePanel : UIPanel
    {
        internal void Paint(Rectangle area, Color tint, Color outline)
        {
            Left.Set(area.X, 0);
            Top.Set(area.Y, 0);
            Width.Set(area.Width, 0);
            Height.Set(area.Height, 0);
            BackgroundColor = tint;
            BorderColor = outline;
            Recalculate();
            DrawSelf(Main.spriteBatch);
        }
    }

    private static void Invalidate(ResourcePackList packs)
    {
        background = border = track = thumb = null;
        panel = null;
    }

    internal static void Unload()
    {
        if (controller != null) {
            controller.OnResourcePackChange -= Invalidate;
            Invalidate(controller.ActiveResourcePackList);
            controller = null;
        }
    }

    private static Texture2D Texture(string name) => mode == InterfaceTheme.Auto
        ? Main.Assets.Request<Texture2D>(name, AssetRequestMode.ImmediateLoad).Value
        : Main.instance.Content.Load<Texture2D>(name);

    // FNA textures use premultiplied colour. Ignore transparent padding.
    private static Color Sample(Texture2D texture)
    {
        if (texture.Format != SurfaceFormat.Color || texture.Width > 256 || texture.Height > 256)
            return Color.White;
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        long r = 0, g = 0, b = 0, a = 0;
        foreach (var c in pixels) {
            if (c.A < 16) continue;
            r += c.R; g += c.G; b += c.B; a += c.A;
        }
        return a == 0 ? Color.White : new Color((int)(255 * r / a), (int)(255 * g / a), (int)(255 * b / a));
    }

    private static void Refresh()
    {
        var selected = ModContent.GetInstance<InterfaceConfig>().Theme;
        if (controller != Main.AssetSourceController) {
            Unload();
            controller = Main.AssetSourceController;
            controller.OnResourcePackChange += Invalidate;
        }
        if (mode == selected && background is { IsDisposed: false }) return;
        mode = selected;
        background = Texture("Images/UI/PanelBackground");
        border = Texture("Images/UI/PanelBorder");
        track = Texture("Images/UI/Scrollbar");
        thumb = Texture("Images/UI/ScrollbarInner");
        panel = mode == InterfaceTheme.Auto ? new NativePanel() : null;

        bool darkPack = false;
        if (mode == InterfaceTheme.Auto)
            foreach (var pack in controller.ActiveResourcePackList.EnabledPacks)
                darkPack |= pack.FileName is "2448259079" or "2440495380" or "2440540853" or "2821671904" ||
                    pack.Name.Contains("Stormdark UI", StringComparison.OrdinalIgnoreCase) ||
                    pack.Name.Contains("Toxi Dark", StringComparison.OrdinalIgnoreCase);

        Color surface = Sample(background), edge = Sample(border);
        bool painted = surface.R < 222 || surface.G < 222 || surface.B < 222;
        bool coloredBorder = edge.R < 222 || edge.G < 222 || edge.B < 222;
        int brightness = (surface.R * 3 + surface.G * 6 + surface.B) / 10;
        Dark = mode == InterfaceTheme.DarkEclipse || darkPack || brightness < 95;
        // White masks need the game's tint. Painted packs supply their own
        // hues. Cap light surfaces for contrast with Terraria's white type.
        fill = painted ? Color.Lerp(Color.White, new Color(135, 135, 135), Math.Clamp((brightness - 102) / 100f, 0, 1))
            : Dark ? new(23, 24, 39) : new(63, 82, 151);
        stroke = coloredBorder ? Color.White : Dark ? new(102, 132, 151) : Color.Black;
        Color baseColor = painted ? surface : fill;
        Ink = Color.Lerp(baseColor, Color.Black, .59f);
        Muted = Color.Lerp(baseColor, Color.White, .73f);
        Accent = coloredBorder ? Color.Lerp(edge, Color.White, .56f)
            : painted ? Color.Lerp(baseColor, new Color(186, 239, 255), .9f)
            : Dark ? new(112, 228, 223) : Gold;
    }

    internal static void Draw(Rectangle area, float opacity, bool button = false, bool selected = false, bool hot = false)
    {
        if (Main.dedServ) return;
        Refresh();
        var tint = button ? Color.Lerp(fill, hot || selected ? Color.White : Color.Black,
            hot ? .32f : selected ? .18f : .22f) : fill;
        var outline = hot || selected ? Accent : stroke;
        if (panel != null && area.Width >= 24 && area.Height >= 24) {
            panel.Paint(area, tint * opacity, outline * opacity);
            return;
        }
        // Forced styles bypass pack sources. Small controls need reduced
        // corners when the design is shrunk to fit a high UI scale.
        int cap = Math.Min(12, Math.Min(area.Width, area.Height) / 2);
        Utils.DrawSplicedPanel(Main.spriteBatch, background!, area.X, area.Y, area.Width, area.Height,
            cap, cap, cap, cap, tint * opacity);
        Utils.DrawSplicedPanel(Main.spriteBatch, border!, area.X, area.Y, area.Width, area.Height,
            cap, cap, cap, cap, outline * opacity);
    }

    internal static void Scrollbar(Rectangle bounds, int page, int count)
    {
        if (Main.dedServ || count <= 1) return;
        Refresh();
        int height = Math.Max(12, bounds.Height / count);
        int y = bounds.Y + (bounds.Height - height) * page / (count - 1);
        Utils.DrawSplicedPanel(Main.spriteBatch, track!, bounds.X, bounds.Y, bounds.Width, bounds.Height,
            0, 0, 6, 6, Color.White);
        Utils.DrawSplicedPanel(Main.spriteBatch, thumb!, bounds.X, y, bounds.Width, height,
            0, 0, 6, 6, Color.White);
    }
}
