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
    private static Asset<Texture2D>? frameAsset;
    internal static void Unload() => frameAsset = null;
    private static long checkTheme;
    private static bool dark;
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

    public static bool Dark {
        get {
            if (Environment.TickCount64 >= checkTheme) {
                checkTheme = Environment.TickCount64 + 1500;
                dark = ModLoader.HasMod("IEoL") || Main.AssetSourceController?.ActiveResourcePackList?.EnabledPacks
                    .Any(p => p.Name.Contains("Stormdark", StringComparison.OrdinalIgnoreCase) ||
                              p.Name.Contains("Toxi", StringComparison.OrdinalIgnoreCase)) == true;
            }
            return dark;
        }
    }

    public static Color Accent => Dark ? new(108, 227, 220) : new(255, 201, 111);
    public static Color Muted => new(175, 193, 214);
    public static Color Ink => Dark ? new(12, 14, 25) : new(24, 31, 55);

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
        Fill(3, 5, w, h, Color.Black * .34f);
        Fill(1, 1, w - 2, h - 2, Ink * opacity);
        frameAsset ??= ModContent.Request<Texture2D>("IEoOC/Assets/UI/Frame", AssetRequestMode.ImmediateLoad);
        var frame = frameAsset.Value;
        for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++) {
                if (i == 1 && j == 1) continue;
                Main.spriteBatch.Draw(frame, Rect(i == 2 ? w - 10 : i * 10, j == 2 ? h - 10 : j * 10,
                    i == 1 ? w - 20 : 10, j == 1 ? h - 20 : 10), new Rectangle(i * 10, j * 10, 10, 10), Accent);
            }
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
        Fill(x, y, w, h, (hot || selected ? Accent : Muted) * (hot ? .32f : selected ? .2f : .1f));
        if (hot || selected) Fill(x, y + h - 2, w, 2, Accent);
        if (icon != null) Icon(icon, x + 7, y + (h - 24) / 2, 24);
        int inset = icon == null ? 0 : 28;
        Label(text, x + 7 + inset, y + (h - 20) / 2, w - 14 - inset, selected ? Accent : Color.White, .85f, .5f);
        return hot && Click();
    }
}
