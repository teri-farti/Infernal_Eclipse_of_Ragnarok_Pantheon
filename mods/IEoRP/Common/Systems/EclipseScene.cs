using System.ComponentModel;
using ReLogic.Content;
using Terraria.Graphics;
using Terraria.Graphics.CameraModifiers;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader.Config;

namespace IEoRP.Common.Systems;

public sealed class EncounterConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(true)] public bool CameraMotion = true;
    [DefaultValue(true)] public bool Distortion = true;
}

[Autoload(Side = ModSide.Client)]
public sealed class EclipseScene : ModSystem
{
    private const string Sky = "IEoRP:StarGate", Cut = "IEoRP:DimensionSlash";
    internal static Encounter? Current;
    private static EclipseBolt? blade;
    private static bool filterLoaded;
    private static Asset<Effect>? skyEffect, lens;
    private static Asset<Texture2D>? paths, plasma;
    private static Asset<Texture2D> well = null!;
    internal static bool Reduced;
    private EclipseCamera? camera;
    private Func<bool>? reduceBloom, quality;
    internal static Asset<Texture2D> Ring = null!;
    internal static Asset<Texture2D> Radiance = null!, Vane = null!, Firmament = null!;
    internal static Asset<Texture2D> Eye = null!, Feather = null!, Diadem = null!;

    public override void Load()
    {
        if (!Main.dedServ) SkyManager.Instance[Sky] = new StarGate();
    }

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        Ring = Request<Texture2D>("IEoRP/Assets/Boss/RuneRing", AssetRequestMode.ImmediateLoad);
        Eye = Request<Texture2D>("IEoRP/Assets/Boss/Eye", AssetRequestMode.ImmediateLoad);
        Feather = Request<Texture2D>("IEoRP/Assets/Boss/Feather", AssetRequestMode.ImmediateLoad);
        Diadem = Request<Texture2D>("IEoRP/Assets/Boss/Diadem", AssetRequestMode.ImmediateLoad);
        well = Request<Texture2D>("IEoRP/Assets/Boss/Singularity", AssetRequestMode.ImmediateLoad);
        Radiance = Request<Texture2D>("IEoRP/Assets/Boss/Radiance", AssetRequestMode.ImmediateLoad);
        Firmament = Request<Texture2D>("IEoRP/Assets/Boss/Firmament", AssetRequestMode.ImmediateLoad);
        Vane = Request<Texture2D>("IEoRP/Assets/Boss/Vane", AssetRequestMode.ImmediateLoad);
        reduceBloom = CrossModRefs.Engine.Call("ReduceBloomReader") as Func<bool>;
        CrossModRefs.Engine.Call("RegisterReset", (Action)ResetScene);
        if (!ModLoader.TryGetMod("IEoL", out var light) ||
            light.Call("Capabilities") is not ValueTuple<float, int, bool, bool, bool?> caps || caps.Item3) return;
        quality = light.Call("EncounterQuality") as Func<bool>;
        Reduced = caps.Item1 < .75f;
        skyEffect = Shader("StarGate");
        lens = Shader("BlackHoleLensing");
        paths = Request<Texture2D>("IEoL/Assets/Menu/LightPaths", AssetRequestMode.ImmediateLoad);
        plasma = Request<Texture2D>("IEoL/Assets/Menu/Plasma", AssetRequestMode.ImmediateLoad);
        Filters.Scene[Cut] = new Filter(new CutShader(Shader("DimensionSlash")), EffectPriority.High);
        Filters.Scene[Cut].Load();
        filterLoaded = true;
    }

    private static Asset<Effect> Shader(string name) =>
        Request<Effect>("IEoL/Assets/Effects/" + name, AssetRequestMode.ImmediateLoad);

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu) return;
        Encounter? next = null;
        foreach (NPC n in Main.ActiveNPCs) {
            if (n.ModNPC is Encounter f && f.Phase > 0 && PantheonAudio.Nearby(n, Main.LocalPlayer)) {
                next = f;
                break;
            }
        }
        if (next != null && (next != Current || Main.GameUpdateCount % 30 == 0))
            Reduced = reduceBloom?.Invoke() == true || quality?.Invoke() == false;
        if (next != Current) {
            ResetScene();
            Current = next;
            if (next is { Trial: 0 }) {
                SkyManager.Instance.Activate(Sky, next.Center);
                camera = new EclipseCamera(next);
                Main.instance.CameraModifiers.Add(camera);
            }
        }
        blade = null;
        if (!filterLoaded) return;
        if (Current != null && !Reduced && GetInstance<EncounterConfig>().Distortion) {
            foreach (var p in Main.ActiveProjectiles) {
                if (p.ModProjectile is EclipseBolt { Shape: Form.Slash, Age: >= 0 and < 12 } b) {
                    blade = b;
                    break;
                }
            }
        }
        if (blade != null && !Filters.Scene[Cut].IsActive()) Filters.Scene.Activate(Cut, blade.Origin);
        else if (blade == null && Filters.Scene[Cut].IsActive()) Filters.Scene.Deactivate(Cut);
    }

    private void ResetScene()
    {
        if (Main.dedServ) return;
        if (camera != null) camera.Finished = true;
        camera = null;
        if (Current is { Trial: 0 }) SkyManager.Instance.Deactivate(Sky);
        if (filterLoaded && Filters.Scene[Cut].IsActive()) Filters.Scene.Deactivate(Cut);
        Current = null;
        blade = null;
    }

    public override void OnWorldUnload() => ResetScene();
    public override void Unload()
    {
        ResetScene();
        Ring = Eye = Feather = Diadem = null!;
        reduceBloom = quality = null;
        skyEffect = lens = null;
        paths = plasma = null;
        well = Radiance = Vane = Firmament = null!;
        filterLoaded = Reduced = false;
    }

    // Called before the projectile pass. The disk and the pull share an arena
    // origin, even when the camera lags behind a dash or the player zooms out.
    internal static void DrawWell(Encounter fight)
    {
        if (Main.dedServ || fight.Trial != 0 || fight.Phase != 4) return;
        float age = fight.Clock;
        float open = MathHelper.SmoothStep(0, 1, Math.Min(1, age / 60));
        if (open <= 0) return;
        float beat = .5f + .5f * MathF.Cos((age - fight.Prelude - 42) * MathHelper.TwoPi / 20);
        float radius = (102 + .066f * (820 - fight.Horizon) + 6 * beat) * open;
        var pos = fight.Center - Main.screenPosition;
        var dev = Main.instance.GraphicsDevice;
        var sprites = Main.spriteBatch;
        Effect? fx = Reduced ? null : lens?.Value;
        var technique = fx?.CurrentTechnique;
        var texture0 = dev.Textures[0];
        var texture1 = dev.Textures[1];
        var texture2 = dev.Textures[2];
        var s0 = dev.SamplerStates[0];
        var s1 = dev.SamplerStates[1];
        var s2 = dev.SamplerStates[2];
        try {
            if (fx != null) {
                fx.CurrentTechnique = fx.Techniques["Combat"];
                fx.Parameters["orbit"].SetValue(new Vector2(age * .0007f % 1, age / 300 % 1));
                fx.Parameters["pulse"]?.SetValue(new Vector4(.6f * beat, .18f * beat, 0, 0));
                fx.Parameters["texelHeight"]?.SetValue(.315f / Math.Max(1, radius));
                dev.Textures[1] = paths!.Value;
                dev.Textures[2] = plasma!.Value;
                dev.SamplerStates[1] = SamplerState.LinearClamp;
                dev.SamplerStates[2] = SamplerState.LinearWrap;
            }
            sprites.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, fx, Main.GameViewMatrix.TransformationMatrix);
            try {
                var disk = well.Value;
                sprites.Draw(disk, pos, null, new Color(217, 202, 228, 255) * open, .15f * MathF.Sin(age * .005f),
                    disk.Size() / 2, new Vector2(1, fx == null ? 1 : 1.6f) * (radius / (.315f * disk.Height)),
                    SpriteEffects.None, 0);
            }
            finally { sprites.End(); }
        }
        finally {
            if (fx != null) fx.CurrentTechnique = technique!;
            dev.Textures[0] = texture0;
            dev.Textures[1] = texture1;
            dev.Textures[2] = texture2;
            dev.SamplerStates[0] = s0;
            dev.SamplerStates[1] = s1;
            dev.SamplerStates[2] = s2;
        }
    }

    private sealed class EclipseCamera(Encounter fight) : ICameraModifier
    {
        public bool Finished { get; set; }
        public string UniqueIdentity => Sky;
        public void Update(ref CameraInfo camera)
        {
            if (Finished || fight != Current || !fight.NPC.active || Main.LocalPlayer.dead ||
                !GetInstance<EncounterConfig>().CameraMotion) return;
            if (fight.Time < 0) {
                float t = (float)fight.Clock / fight.Prelude;
                var offset = Vector2.Clamp(fight.NPC.Center - Main.LocalPlayer.Center, new(-220), new(220));
                camera.CameraPosition += offset * (.24f * MathF.Sin(MathHelper.Pi * t));
            }
            if (fight.Finale && Math.Abs(fight.Clock - Encounter.Survival) < 18)
                camera.CameraPosition.Y += MathF.Sin(fight.Clock * 1.8f) *
                    (1 - Math.Abs(fight.Clock - Encounter.Survival) / 18f) * 3f;
        }
    }

    private sealed class CutShader(Asset<Effect> asset) : ScreenShaderData(asset, "Cut")
    {
        public override void Apply()
        {
            var fx = Shader.Parameters;
            float amount = 0;
            if (blade is { } b) {
                var matrix = Main.GameViewMatrix.TransformationMatrix;
                var a = Vector2.Transform(b.Origin - Main.screenPosition, matrix);
                var d = Vector2.TransformNormal(b.Tip - b.Origin, matrix);
                fx["segment"].SetValue(new Vector4(a.X, a.Y, d.X, d.Y));
                amount = Math.Clamp(1 - b.Age / 12f, 0, 1);
            }
            fx["extent"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            fx["cutStrength"].SetValue(amount);
            base.Apply();
        }
    }

    private sealed class StarGate : CustomSky
    {
        private bool active;
        public override void Activate(Vector2 position, params object[] args) => active = true;
        public override void Deactivate(params object[] args) => active = false;
        public override void Reset() => active = false;
        public override bool IsActive() => active;
        public override void Update(GameTime gameTime) { }
        public override float GetCloudAlpha() => .08f;
        public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
        {
            if (Main.dedServ || !active || Current is not { Trial: 0 } fight || maxDepth < 6 || minDepth >= 6) return;
            int w = Main.screenWidth, h = Main.screenHeight;
            float t = fight.Clock / 60f;
            float fade = fight.Phase == 1 ? MathHelper.SmoothStep(0, 1, Math.Min(1, fight.Clock / (float)fight.Prelude)) : 1;
            var rect = new Rectangle(0, 0, w, h);
            var field = Firmament.Value;
            var shift = Vector2.Clamp((Main.screenPosition + new Vector2(w, h) * .5f - fight.Center) * .000031f,
                new Vector2(-.035f), new Vector2(.035f));
            var drift = shift + new Vector2(.009f * MathF.Sin(t * .19f), .008f * MathF.Cos(t * .23f));
            if (skyEffect == null || Reduced) {
                var size = new Vector2(w, h);
                float scale = 1.12f * Math.Max(w / (float)field.Width, h / (float)field.Height);
                batch.Draw(field, size * .5f - drift * h, null, Color.Lerp(Color.White, fight.Glow, .39f) * fade,
                    0, field.Size() / 2, scale, SpriteEffects.None, 0);
                if (fight.Phase == 4) return;
                var ring = Ring.Value;
                for (int i = 1; i <= 3; i++)
                    batch.Draw(ring, new Vector2(.5f * w, .34f * h), null, fight.Glow * (.24f * fade),
                        t * .1f * (i == 2 ? -1 : 1), ring.Size() / 2, h * (.21f + .14f * i) / ring.Width, SpriteEffects.None, 0);
                return;
            }
            var fx = skyEffect.Value;
            fx.Parameters["timeAspect"].SetValue(new Vector4(t, w / (float)h, fade, fight.Phase));
            fx.Parameters["palette"].SetValue(fight.Glow.ToVector3());
            fx.Parameters["parallax"].SetValue(drift);
            batch.End();
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, fx);
            batch.Draw(field, rect, Color.White);
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.BackgroundViewMatrix.TransformationMatrix);
        }
    }
}
