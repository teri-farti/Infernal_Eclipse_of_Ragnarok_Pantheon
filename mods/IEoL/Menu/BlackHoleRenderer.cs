using System;
using System.Diagnostics;
using IEoL.Core;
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
    private static Vector2 drift;
    private static readonly Vector2 Center = new(.747f, .465f);

    internal static bool ShouldRender() => Stopwatch.GetTimestamp() >= nextFrame;

    private static Texture2D Texture(string file) =>
        ModContent.Request<Texture2D>("IEoL/Assets/Menu/" + file, AssetRequestMode.ImmediateLoad).Value;
    private static Effect Shader(string file) =>
        ShaderLoader.Request("IEoL/Assets/Effects/" + file)?.Value ?? throw new InvalidOperationException(file);

    // Called exclusively from OnPreDraw, before the game's first SpriteBatch.
    internal static void Prepare(GraphicsDevice device)
    {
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
        float t = (float)(now / Stopwatch.Frequency % 2000);
        drift = new Vector2(.009f * MathF.Sin(t * .17f), .006f * MathF.Cos(t * .23f));
        drift += (new Vector2(Main.mouseX, Main.mouseY) / new Vector2(Math.Max(1, Main.screenWidth),
            Math.Max(1, Main.screenHeight)) - new Vector2(.5f)) * .016f;

        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        var blend = device.BlendState;
        var depth = device.DepthStencilState;
        var rasterizer = device.RasterizerState;
        var sampler = device.SamplerStates[0];
        var texture = device.Textures[0];
        ready = false;
        try {
            batch ??= new SpriteBatch(device);
            output ??= new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.None);
            if (basic) {
                device.SetRenderTarget(output);
                device.Clear(Color.Black);
                Pass(Texture("Starfield"), output.Bounds, BlendState.Opaque);
                DrawDisk(output.Bounds, t);
            }
            else {
                scene ??= new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.None);
                device.SetRenderTarget(scene);
                device.Clear(Color.Black);
                Effect lens = Shader("BlackHoleLensing");
                lens.Parameters["aspect"].SetValue(w / (float)h);
                lens.Parameters["center"].SetValue(Center);
                lens.Parameters["drift"].SetValue(drift);
                Pass(Texture("Starfield"), scene.Bounds, BlendState.Opaque, lens);
                Effect disk = Shader("AccretionDisk");
                disk.Parameters["aspect"].SetValue(w / (float)h);
                disk.Parameters["center"].SetValue(Center + drift * .2f);
                disk.Parameters["time"].SetValue(t * .04f);
                Pass(Texture("PerlinNoise"), scene.Bounds, BlendState.Additive, disk, SamplerState.LinearWrap);
                device.SetRenderTarget(output);
                Effect bloom = Shader("EclipseBloom");
                bloom.Parameters["texel"].SetValue(new Vector2(1f / w, 1f / h));
                Pass(scene, output.Bounds, BlendState.Opaque, bloom);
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
            if (!ready) {
                Release();
                // If even a small target failed, use the direct path until reset.
                if (useSprites) nextFrame = double.PositiveInfinity;
            }
        }
    }

    private static void Pass(Texture2D source, Rectangle rect, BlendState blend, Effect? effect = null, SamplerState? sampler = null)
    {
        batch!.Begin(SpriteSortMode.Deferred, blend, sampler ?? SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try { batch.Draw(source, rect, Color.White); }
        finally { batch.End(); }
    }

    private static Rectangle DiskArea(Rectangle bounds)
    {
        int h = bounds.Height;
        return new Rectangle((int)(bounds.Width * Center.X - h * .625f), (int)(h * (Center.Y - .375f)),
            (int)(h * 1.25f), (int)(h * .75f));
    }

    private static void DrawDisk(Rectangle bounds, float time)
    {
        var rect = DiskArea(bounds);
        Pass(Texture("Horizon"), rect, BlendState.AlphaBlend);
        batch!.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        try { batch.Draw(Texture("AccretionGlow"), rect, Color.White * (.93f + .06f * MathF.Cos(time))); }
        finally { batch.End(); }
    }

    internal static void Composite(SpriteBatch sprites)
    {
        var bounds = new Rectangle(0, 0, Main.screenWidth, Main.screenHeight);
        if (ready && output is { IsDisposed: false }) sprites.Draw(output, bounds, Color.White);
        else {
            // No target ownership required. Zero alpha adds RGB in the
            // premultiplied menu batch without ending someone else's batch.
            sprites.Draw(Texture("Starfield"), bounds, Color.White);
            sprites.Draw(Texture("Horizon"), DiskArea(bounds), Color.White);
            sprites.Draw(Texture("AccretionGlow"), DiskArea(bounds), new Color(255, 255, 255, 0));
        }
        var near = bounds;
        near.Inflate(28, 28);
        near.Offset((int)(drift.X * 1250), (int)(drift.Y * 1250));
        sprites.Draw(Texture("Stardust"), near, Color.White * .65f);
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

    internal static void Reset() { Release(); failed = false; drift = Vector2.Zero; }
}
