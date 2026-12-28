using System;
using System.Diagnostics;
using IEoL.Core;
using IEoL.Configs;
using Terraria.GameContent;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace IEoL.Menu;

internal static class BlackHoleRenderer
{
    private static RenderTarget2D? scene, output;
    private static SpriteBatch? batch;
    private static bool failed, ready, basic;
    private static double nextFrame;
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    internal static bool ShouldRender() => Stopwatch.GetTimestamp() >= nextFrame;

    private static Texture2D Texture(string file) =>
        ModContent.Request<Texture2D>("IEoL/Assets/Menu/" + file, AssetRequestMode.ImmediateLoad).Value;
    private static Effect Shader(string file) =>
        ShaderLoader.Request("IEoL/Assets/Effects/" + file)?.Value ?? throw new InvalidOperationException(file);

    // Called exclusively from OnPreDraw, before the game's first SpriteBatch.
    internal static void Prepare(GraphicsDevice device)
    {
        if (Main.dedServ) return;
        var caps = GraphicsCapabilities.Read();
        bool useSprites = caps.SpriteBatch || failed;
        int w = Math.Max(1, (int)(device.PresentationParameters.BackBufferWidth * caps.Scale));
        int h = Math.Max(1, (int)(device.PresentationParameters.BackBufferHeight * caps.Scale));
        if (output != null && (output.IsDisposed || output.GraphicsDevice != device || output.Width != w ||
            output.Height != h || useSprites != basic)) Release();
        if ((ready || double.IsPositiveInfinity(nextFrame)) && !ShouldRender()) return;
        double now = Stopwatch.GetTimestamp();
        double period = caps.Fps == 0 ? 0 : Stopwatch.Frequency / (double)caps.Fps;
        nextFrame = (now - nextFrame > period ? now : nextFrame) + period;
        basic = useSprites;
        double t = Clock.Elapsed.TotalSeconds;
        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        var blend = device.BlendState;
        var depth = device.DepthStencilState;
        var rasterizer = device.RasterizerState;
        var sampler = device.SamplerStates[0];
        var texture = device.Textures[0];
        var pathSampler = device.SamplerStates[1];
        var pathTexture = device.Textures[1];
        var flowSampler = device.SamplerStates[2];
        var flowTexture = device.Textures[2];
        ready = false;
        try {
            batch ??= new SpriteBatch(device);
            output ??= new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.None);
            if (!basic) scene ??= new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.None);
            device.SetRenderTarget(basic ? output : scene);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            try { DrawSky(batch, new Vector2(w, h), t, basic); }
            finally { batch.End(); }
            if (!basic) {
                device.SetRenderTarget(output);
                Effect lens = Shader("BlackHoleLensing");
                lens.Parameters["aspect"].SetValue(w / (float)h);
                lens.Parameters["pixelSteps"].SetValue(ModContent.GetInstance<VisualConfig>().PixelBands ? 64f : 0f);
                lens.Parameters["orbit"].SetValue(new Vector2((float)(t * .025 % 1), (float)(t * .044 % 1)));
                device.Textures[1] = Texture("LightPaths");
                device.SamplerStates[1] = SamplerState.LinearClamp;
                device.Textures[2] = Texture("Plasma");
                device.SamplerStates[2] = SamplerState.LinearWrap;
                batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, lens);
                try { batch.Draw(scene!, output.Bounds, Color.White); }
                finally { batch.End(); }
            }
            ready = true;
        }
        catch (Exception ex) {
            if (!failed) ModContent.GetInstance<Core.IEoL>().Logger.Warn("Menu fallback: " + ex);
            failed = true;
        }
        finally {
            device.SetRenderTarget(null);
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
            device.BlendState = blend;
            device.DepthStencilState = depth;
            device.RasterizerState = rasterizer;
            device.SamplerStates[0] = sampler;
            device.Textures[0] = texture;
            device.SamplerStates[1] = pathSampler;
            device.Textures[1] = pathTexture;
            device.SamplerStates[2] = flowSampler;
            device.Textures[2] = flowTexture;
            if (!ready) {
                Release();
                // If even a small target failed, use the direct path until reset.
                if (useSprites) nextFrame = double.PositiveInfinity;
            }
        }
    }

    // All three layers move in screen heights per second. Tile in floating
    // point so wrapping and high refresh rates never introduce a frame step.
    private static void Stars(SpriteBatch sprites, Texture2D tile, Vector2 size, double t,
        float height, float speed, float weight)
    {
        float h = size.Y * height;
        float w = h * tile.Width / tile.Height;
        float x0 = (float)(t * speed % 1) * w - w;
        float y0 = -(float)(t * speed * .42 % 1) * h;
        Color tint = Color.White * (weight * (.91f + .09f * (float)Math.Sin(t * (1 + 110 * speed))));
        for (float y = y0; y < size.Y; y += h)
            for (float x = x0; x < size.X; x += w)
                sprites.Draw(tile, new Vector2(x, y), null, tint, 0, Vector2.Zero, h / tile.Height, SpriteEffects.None, 0);
    }

    private static void DrawSky(SpriteBatch sprites, Vector2 size, double seconds, bool fallback)
    {
        sprites.Draw(TextureAssets.MagicPixel.Value, Vector2.Zero, new Rectangle(0, 0, 1, 1),
            new Color(6, 6, 18), 0, Vector2.Zero, size, SpriteEffects.None, 0);
        Stars(sprites, Texture("Starfield"), size, seconds, 1.16f, .0014f, .53f);
        var near = Texture("Stardust");
        Stars(sprites, near, size, seconds, .89f, .0037f, .72f);
        Stars(sprites, near, size, seconds, 1.57f, .0063f, .97f);
        if (!fallback) return;

        // The premultiplied disk contains its own opaque black shadow, last
        // in both the battery path and the path without any render targets.
        var disk = Texture("Horizon");
        sprites.Draw(disk, size * .5f, null, Color.White, 0, disk.Size() * .5f,
            size.Y / disk.Height, SpriteEffects.None, 0);
    }

    internal static void Composite(SpriteBatch sprites)
    {
        if (Main.dedServ) return;
        // PreDrawLogo runs inside the menu's UI transform. Logical integer
        // screen dimensions can lose a pixel on odd-sized back buffers.
        var viewport = sprites.GraphicsDevice.Viewport;
        var size = new Vector2(viewport.Width, viewport.Height) / Main.UIScale;
        if (ready && output is { IsDisposed: false })
            sprites.Draw(output, Vector2.Zero, null, Color.White, 0, Vector2.Zero,
                size / output.Size(), SpriteEffects.None, 0);
        else DrawSky(sprites, size, Clock.Elapsed.TotalSeconds, true);
    }

    internal static void Release()
    {
        ready = false;
        output?.Dispose();
        scene?.Dispose();
        batch?.Dispose();
        output = scene = null;
        batch = null;
        nextFrame = 0;
    }

    internal static void Reset() { Release(); failed = false; }
}
