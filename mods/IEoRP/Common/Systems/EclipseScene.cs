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
    private static Asset<Effect>? skyEffect;
    internal static bool Reduced;
    private EclipseCamera? camera;
    private Func<bool>? reduceBloom, quality;
    internal static Asset<Texture2D> Ring = null!;
    internal static Asset<Texture2D> Eye = null!;

    public override void Load()
    {
        if (!Main.dedServ) SkyManager.Instance[Sky] = new StarGate();
    }

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        Ring = Request<Texture2D>("IEoRP/Assets/Boss/RuneRing", AssetRequestMode.ImmediateLoad);
        Eye = Request<Texture2D>("IEoRP/Assets/Boss/Eye", AssetRequestMode.ImmediateLoad);
        reduceBloom = CrossModRefs.Engine.Call("ReduceBloomReader") as Func<bool>;
        CrossModRefs.Engine.Call("RegisterReset", (Action)ResetScene);
        if (!ModLoader.TryGetMod("IEoL", out var light) ||
            light.Call("Capabilities") is not ValueTuple<float, int, bool, bool, bool?> caps || caps.Item3) return;
        quality = light.Call("EncounterQuality") as Func<bool>;
        Reduced = caps.Item1 < .75f;
        skyEffect = Shader("StarGate");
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
        Ring = Eye = null!;
        reduceBloom = quality = null;
        skyEffect = null;
        filterLoaded = Reduced = false;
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
            if (skyEffect == null || Reduced) {
                batch.Draw(TextureAssets.MagicPixel.Value, rect, new Color(9, 6, 24) * (.93f * fade));
                var ring = Ring.Value;
                for (int i = 1; i <= 3; i++)
                    batch.Draw(ring, new Vector2(.5f * w, .34f * h), null, fight.Glow * (.24f * fade),
                        t * .1f * (i == 2 ? -1 : 1), ring.Size() / 2, h * (.21f + .14f * i) / ring.Width, SpriteEffects.None, 0);
                return;
            }
            var fx = skyEffect.Value;
            fx.Parameters["timeAspect"].SetValue(new Vector4(t, w / (float)h, fade, fight.Phase));
            fx.Parameters["palette"].SetValue(fight.Glow.ToVector3());
            batch.End();
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, fx);
            batch.Draw(TextureAssets.MagicPixel.Value, rect, Color.White);
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.BackgroundViewMatrix.TransformationMatrix);
        }
    }
}
