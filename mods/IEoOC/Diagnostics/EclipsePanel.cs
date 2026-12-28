using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using ReLogic.Content;

namespace IEoOC.Diagnostics;

// Coordinates are local to the panel. tML has already transformed the mouse and
// screen dimensions for UI layers. Only shrink the design if it cannot fit.
public readonly struct EclipsePanel
{
    public readonly int X, Y;
    public readonly float Scale;
    internal static void Unload() => AdaptiveUIThemeProvider.Unload();
    private static Rectangle lastHover;
    private static long lastSeen;

    public static bool Cue(string name)
    {
        if (Main.dedServ || !Terraria.Audio.SoundEngine.IsAudioSupported) return false;
        return ModLoader.TryGetMod("IEoL", out var light) && light.Call("PlayUI", name) is true;
    }

    public bool HoverControl(int x, int y, int w, int h)
    {
        if (!Hover(x, y, w, h)) return false;
        var current = Rect(x, y, w, h);
        long now = Environment.TickCount64;
        if (current != lastHover || now - lastSeen > 180) Cue("MenuHover");
        lastHover = current;
        lastSeen = now;
        return true;
    }

    public static bool Dark => AdaptiveUIThemeProvider.Dark;
    public static Color Accent => AdaptiveUIThemeProvider.Accent;
    public static Color Muted => AdaptiveUIThemeProvider.Muted;
    public static Color Ink => AdaptiveUIThemeProvider.Ink;

    public EclipsePanel(int width, int height, float alignX = .5f, float alignY = .5f, int margin = 10)
    {
        Scale = Math.Clamp(Math.Min((Main.screenWidth - 2f * margin) / width,
            (Main.screenHeight - 2f * margin) / height), .01f, 1f);
        X = margin + (int)((Main.screenWidth - 2 * margin - width * Scale) * alignX);
        Y = margin + (int)((Main.screenHeight - 2 * margin - height * Scale) * alignY);
    }

    public EclipsePanel(int x, int y, float scale) => (X, Y, Scale) = (x, y, scale);

    public Rectangle Rect(int x, int y, int w, int h) => new(X + (int)(x * Scale), Y + (int)(y * Scale),
        (int)((x + w) * Scale) - (int)(x * Scale), (int)((y + h) * Scale) - (int)(y * Scale));
    public bool Hover(int x, int y, int w, int h) => Main.hasFocus && Rect(x, y, w, h).Contains(Main.mouseX, Main.mouseY);

    public static bool Click()
    {
        if (!Main.mouseLeft || !Main.mouseLeftRelease) return false;
        Main.mouseLeftRelease = false;
        Cue("MenuClick");
        return true;
    }

    public void Fill(int x, int y, int w, int h, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, Rect(x, y, w, h), color);

    public void Frame(int w, int h, float opacity = .95f)
    {
        AdaptiveUIThemeProvider.Draw(Rect(0, 0, w, h), opacity);
    }

    public int PageScroll(int x, int y, int h, int page, int count)
    {
        if (count < 2) return page;
        var bounds = Rect(x, y, 20, h);
        if (HoverControl(x, y, 20, h) && Main.mouseLeft)
            page = Math.Clamp((Main.mouseY - bounds.Y) * count / Math.Max(1, bounds.Height), 0, count - 1);
        AdaptiveUIThemeProvider.Scrollbar(bounds, page, count);
        return page;
    }

    public void Icon(string asset, int x, int y, int size) =>
        Image(ModContent.Request<Texture2D>(asset, AssetRequestMode.ImmediateLoad).Value, x, y, size, Color.White);

    public void Image(Texture2D tex, int x, int y, int size, Color tint, Rectangle? frame = null)
    {
        var src = frame ?? tex.Bounds;
        float scale = size / (float)Math.Max(src.Width, src.Height);
        int w = (int)(src.Width * scale), h = (int)(src.Height * scale);
        Main.spriteBatch.Draw(tex, Rect(x + (size - w) / 2, y + (size - h) / 2, w, h), src, tint);
    }

    public void Label(string text, int x, int y, int width, Color color, float size = .85f, float anchor = 0)
    {
        float fit = width / Math.Max(1f, FontAssets.MouseText.Value.MeasureString(text).X);
        Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(X + (x + width * anchor) * Scale, Y + y * Scale),
            color, Math.Min(size, fit) * Scale, anchor);
    }

    public bool Button(string text, int x, int y, int w, int h, bool selected = false, string? icon = null)
    {
        bool hot = HoverControl(x, y, w, h);
        AdaptiveUIThemeProvider.Draw(Rect(x, y, w, h), 1f, true, selected, hot);
        if (icon != null) Icon(icon, x + 7, y + (h - 24) / 2, 24);
        int inset = icon == null ? 0 : 28;
        Label(text, x + 7 + inset, y + (h - 20) / 2, w - 14 - inset, selected ? Accent : Color.White, .85f, .5f);
        return hot && Click();
    }
}
