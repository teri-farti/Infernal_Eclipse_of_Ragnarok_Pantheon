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
    private static bool filterLoaded, bending;
    private static Func<float, float, Vector2?, float, object>? startShake;
    private static Action<Vector2, float>? panTowards;
    private static Func<bool>? cutsceneBusy;
    private static Asset<Effect>? skyEffect, lens;
    private static Asset<Texture2D>? paths, plasma;
    internal static bool Reduced;
    private static bool basicSky;
    private EclipseCamera? camera;
    private Func<bool>? reduceBloom, quality;
    internal static Asset<Texture2D> Ring = null!;
    internal static Asset<Texture2D> Radiance = null!, Vane = null!, Firmament = null!;
    internal static Asset<Texture2D> Eye = null!, Feather = null!, Diadem = null!;
    internal static Asset<Texture2D> Shroud = null!, Pinion = null!;

    public override void Load()
    {
        if (!Main.dedServ) SkyManager.Instance[Sky] = new StarGate();
    }

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        // tML completes texture requests after PostSetupContent, before combat draws.
        Ring = Request<Texture2D>("IEoRP/Assets/Boss/RuneRing");
        Eye = Request<Texture2D>("IEoRP/Assets/Boss/Eye");
        Feather = Request<Texture2D>("IEoRP/Assets/Boss/Feather");
        Diadem = Request<Texture2D>("IEoRP/Assets/Boss/Diadem");
        Radiance = Request<Texture2D>("IEoRP/Assets/Boss/Radiance");
        Firmament = Request<Texture2D>("IEoRP/Assets/Boss/Firmament");
        Vane = Request<Texture2D>("IEoRP/Assets/Boss/Vane");
        Shroud = Request<Texture2D>("IEoRP/Assets/Boss/Shroud");
        Pinion = Request<Texture2D>("IEoRP/Assets/Boss/Pinion");
        // Resolve once. The native camera still works in a standalone installation.
        if (ModLoader.TryGetMod("Luminance", out var luminance)) {
            var method = luminance.Code.GetType("Luminance.Core.Graphics.ScreenShakeSystem")?
                .GetMethod("StartShake", [typeof(float), typeof(float), typeof(Vector2?), typeof(float)]);
            if (method is { IsStatic: true } && !method.ReturnType.IsValueType)
                startShake = method.CreateDelegate<Func<float, float, Vector2?, float, object>>();
            panTowards = luminance.Code.GetType("Luminance.Core.Graphics.CameraPanSystem")?
                .GetMethod("PanTowards", [typeof(Vector2), typeof(float)])?.CreateDelegate<Action<Vector2, float>>();
            cutsceneBusy = luminance.Code.GetType("Luminance.Core.Cutscenes.CutsceneManager")?
                .GetProperty("AnyActive")?.GetMethod?.CreateDelegate<Func<bool>>();
        }
        reduceBloom = CrossModRefs.Engine.Call("ReduceBloomReader") as Func<bool>;
        CrossModRefs.Engine.Call("RegisterReset", (Action)ResetScene);
        if (CrossModRefs.Engine.Call("SafeBoot") is true ||
            Main.instance.GraphicsDevice.GraphicsProfile != GraphicsProfile.HiDef) return;
        if (ModLoader.TryGetMod("IEoL", out var light)) {
            quality = light.Call("EncounterQuality") as Func<bool>;
            if (light.Call("Capabilities") is not ValueTuple<float, int, bool, bool, bool?> caps || caps.Item3) return;
            basicSky = Reduced = caps.Item1 < .75f;
            skyEffect = Shader("StarGate");
            lens = Shader("BlackHoleLensing");
            paths = Request<Texture2D>("IEoL/Assets/Menu/LightPaths");
            plasma = Request<Texture2D>("IEoL/Assets/Menu/Plasma");
        }
        var refraction = Request<Effect>("IEoRP/Assets/Effects/DimensionSlash");
        Filters.Scene[Cut] = new Filter(new CutShader(refraction), EffectPriority.High);
        Filters.Scene[Cut].Load();
        filterLoaded = true;
    }

    internal static void Impact(float amount)
    {
        if (Main.netMode != NetmodeID.Server && !Reduced && GetInstance<EncounterConfig>().CameraMotion)
            startShake?.Invoke(amount, MathHelper.TwoPi, null, .23f);
    }

    private static Asset<Effect> Shader(string name) =>
        Request<Effect>("IEoL/Assets/Effects/" + name);

    private float pullBack;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || Main.gameMenu || Current is not { Cinematic: true }) return;
        // Keep the native boss bar and player HUD above the letterbox.
        layers.Insert(0, new LegacyGameInterfaceLayer(
            "IEoRP: Keeper cinematic", DrawKeeper, InterfaceScaleType.UI));
    }

    private static bool DrawKeeper()
    {
        if (!Main.hideUI && !Main.mapFullscreen && Current is { NPC.active: true, Cinematic: true } fight)
            Opening(fight);
        return true;
    }

    private static void Opening(Encounter fight)
    {
        float t = fight.Dying ? fight.DeathProgress : fight.Clock / (float)fight.Prelude;
        float frame = MathHelper.SmoothStep(0, 1, t * 6) * MathHelper.SmoothStep(0, 1, (1 - t) * 6);
        float reveal = MathHelper.SmoothStep(0, 1, (t - .31f) * 7) * MathHelper.SmoothStep(0, 1, (1 - t) * 7);
        int w = Main.screenWidth, h = Main.screenHeight, border = (int)(h * .081f * frame);
        var ui = new EclipsePanel(0, 0, 1f);
        ui.Fill(0, 0, w, border, Color.Black * .93f);
        ui.Fill(0, h - border, w, border, Color.Black * .93f);
        ui.Fill(0, border, w, 2, fight.Glow * (.68f * frame));
        if (fight.Dying || reveal <= 0) return;
        int y = Math.Min((int)(h * .775f), h - 120), half = (int)(Math.Min(270, w * .41f) * reveal);
        for (int i = -24; i < 24; ++i) {
            float shade = MathHelper.SmoothStep(0, .66f, 1 - Math.Abs(i + .5f) / 24f);
            ui.Fill(0, y - 10 + i * 4, w, 4, Color.Black * (shade * reveal));
        }
        ui.Fill(w / 2 - half, y, half * 2, 2, fight.Glow * reveal);
        Utils.DrawBorderStringBig(Main.spriteBatch, fight.NPC.TypeName, new Vector2(w / 2, y - 6),
            Color.White * reveal, Math.Min(.82f, w / 1030f), .5f, 1);
        Utils.DrawBorderString(Main.spriteBatch, Language.GetTextValue("Mods.IEoRP.Score.T0P1"),
            new Vector2(w / 2, y + 9), fight.Glow * reveal, Math.Min(1, w / 610f), .5f);
    }

    private static float Focus(Encounter fight)
    {
        float t = fight.Dying ? fight.DeathProgress : fight.Clock / (float)fight.Prelude;
        return MathHelper.SmoothStep(0, .73f, t * 3) * MathHelper.SmoothStep(0, 1, (1 - t) * 3);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Current != null && !Main.gameMenu && GetInstance<EncounterConfig>().CameraMotion)
            transform.Zoom *= 1f - pullBack;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ) return;
        if (Main.gameMenu) { if (Current != null) ResetScene(); return; }
        Encounter? next = null;
        foreach (NPC n in Main.ActiveNPCs) {
            if (n.ModNPC is Encounter f && f.Phase > 0 && PantheonAudio.Nearby(n, Main.LocalPlayer)) {
                next = f;
                break;
            }
        }
        if (next != null && (next != Current || Main.GameUpdateCount % 30 == 0)) {
            // A transient frame spike may reduce trails and bloom. Changing
            // the entire sky or dropping the gravitational lens causes a pop.
            basicSky = quality?.Invoke() == false;
            Reduced = basicSky || reduceBloom?.Invoke() == true;
        }
        if (next != Current) {
            ResetScene();
            Current = next;
            if (next is { Trial: 0 }) {
                SkyManager.Instance.Activate(Sky, next.Center);
                camera = new EclipseCamera(next);
                Main.instance.CameraModifiers.Add(camera);
            }
        }
        if (next != null) {
            var cue = next.Cue;
            float target = !next.Dying && cue.State is Act.Telegraph or Act.Execute ? Concert.ZoomOut : 0;
            if (next.Cinematic && GetInstance<EncounterConfig>().CameraMotion &&
                !Main.LocalPlayer.dead && cutsceneBusy?.Invoke() != true) {
                float focus = Focus(next);
                target = (next.Dying ? -.36f : -.21f) * focus;
                var eye = Main.LocalPlayer.Center;
                panTowards?.Invoke(eye + Vector2.Clamp(next.NPC.Center - eye, new(-360), new(360)), focus);
            }
            pullBack = MathHelper.Lerp(pullBack, target, .075f);
            if (next.Dying) {
                if (BattleStream.Playing) BattleStream.Reset();
            }
            else BattleStream.Update(next);
        }
        blade = null;
        if (!filterLoaded) return;
        bending = false;
        if (Current is { Dying: false } && !basicSky && GetInstance<EncounterConfig>().Distortion) {
            bending = Current.Phase == 4;
            if (!Reduced) {
                foreach (var p in Main.ActiveProjectiles) {
                    if (p.ModProjectile is EclipseBolt { Shape: Form.Slash or Form.Laser or Form.Sun,
                        Age: >= 0 and < 12 } b && p.ai[2] == Current.NPC.whoAmI + 1) {
                        blade = b;
                        break;
                    }
                }
            }
        }
        var filter = Filters.Scene[Cut];
        if (bending || blade != null) {
            if (!filter.IsActive()) Filters.Scene.Activate(Cut, bending ? Current!.Center : blade!.Origin);
        }
        else if (filter.IsActive()) Filters.Scene.Deactivate(Cut);
    }

    private void ResetScene()
    {
        if (Main.dedServ) return;
        BattleStream.Reset();
        pullBack = 0;
        if (camera != null) camera.Finished = true;
        camera = null;
        if (Current is { Trial: 0 }) SkyManager.Instance.Deactivate(Sky);
        if (filterLoaded && Filters.Scene[Cut].IsActive()) Filters.Scene.Deactivate(Cut);
        bending = false;
        Current = null;
        blade = null;
    }

    public override void OnWorldUnload() => ResetScene();
    public override void Unload()
    {
        ResetScene();
        Ring = Eye = Feather = Diadem = Shroud = Pinion = null!;
        startShake = null;
        panTowards = null;
        cutsceneBusy = null;
        reduceBloom = quality = null;
        skyEffect = lens = null;
        paths = plasma = null;
        Radiance = Vane = Firmament = null!;
        filterLoaded = basicSky = Reduced = false;
    }

    // Called before the projectile pass. The disk and the pull share an arena
    // origin, even while the quasar orbits and the camera pulls back.
    internal static bool DetailedDisk => !basicSky && lens != null;

    internal static void DrawWell(Encounter fight)
    {
        if (Main.dedServ || !DetailedDisk || fight.Phase != 4) return;
        float age = fight.Clock;
        float open = MathHelper.SmoothStep(0, 1, Math.Min(1, age / 60));
        if (open <= 0) return;
        float beat = fight.GravityPulse;
        float radius = fight.DiskRadius;
        var pos = fight.WellCenter - Main.screenPosition;
        var dev = Main.instance.GraphicsDevice;
        var sprites = Main.spriteBatch;
        var fx = lens!.Value;
        var technique = fx.CurrentTechnique;
        var texture0 = dev.Textures[0];
        var texture1 = dev.Textures[1];
        var texture2 = dev.Textures[2];
        var s0 = dev.SamplerStates[0];
        var s1 = dev.SamplerStates[1];
        var s2 = dev.SamplerStates[2];
        try {
            fx.CurrentTechnique = fx.Techniques["Combat"];
            fx.Parameters["orbit"].SetValue(new Vector2(age * .0023f % 1, age / 110 % 1));
            fx.Parameters["pulse"]?.SetValue(new Vector4(.6f * beat, .18f * beat, 0, 0));
            fx.Parameters["texelHeight"]?.SetValue(.315f / Math.Max(1, radius));
            dev.Textures[1] = paths!.Value;
            dev.Textures[2] = plasma!.Value;
            dev.SamplerStates[1] = SamplerState.LinearClamp;
            dev.SamplerStates[2] = SamplerState.LinearWrap;
            sprites.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, fx, Main.GameViewMatrix.TransformationMatrix);
            try {
                var disk = TextureAssets.MagicPixel.Value;
                var size = new Vector2(1024f / 360, 1.6f) * (radius / .315f);
                sprites.Draw(disk, pos, null, new Color(217, 202, 228, 255) * open, .24f * MathF.Sin(age * .0155f) - .18f,
                    disk.Size() / 2, size / disk.Size(), SpriteEffects.None, 0);
            }
            finally { sprites.End(); }
        }
        finally {
            fx.CurrentTechnique = technique;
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
            var cue = fight.Cue;
            if (!fight.Dying && cue.Recoil > 0) {
                float jolt = Concert.Shake * cue.Recoil * MathF.Cos(cue.Delta * 1.65f);
                camera.CameraPosition += fight.Axis * jolt;
            }
            if (fight.Cinematic && panTowards == null && cutsceneBusy?.Invoke() != true) {
                var offset = Vector2.Clamp(fight.NPC.Center - Main.LocalPlayer.Center, new(-360), new(360));
                camera.CameraPosition += offset * Focus(fight);
            }
            else if (cue.State == Act.PhaseTransition) {
                float t = (float)fight.Clock / fight.Prelude;
                var offset = Vector2.Clamp(fight.NPC.Center - Main.LocalPlayer.Center, new(-220), new(220));
                camera.CameraPosition += offset * (.24f * MathF.Sin(MathHelper.Pi * t));
            }
            if (fight.Finale && !fight.Dying && Math.Abs(fight.Clock - Encounter.Survival) < 18)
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
                b.Segment(b.Age, out var from, out var to);
                var a = Vector2.Transform(from - Main.screenPosition, matrix);
                var d = Vector2.TransformNormal(to - from, matrix);
                fx["segment"].SetValue(new Vector4(a.X, a.Y, d.X, d.Y));
                amount = Math.Clamp(1 - b.Age / 12f, 0, 1) * (b.Shape == Form.Slash ? 1 : 1.65f);
            }
            var gravity = Vector4.Zero;
            var observer = Vector4.Zero;
            if (bending && Current is { Phase: 4 } fight) {
                var transform = Main.GameViewMatrix.TransformationMatrix;
                var center = Vector2.Transform(fight.WellCenter - Main.screenPosition, transform);
                var player = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, transform);
                float zoom = Vector2.TransformNormal(Vector2.UnitX, transform).Length();
                gravity = new Vector4(center, fight.DiskRadius * zoom, fight.Clock / 60f);
                // Bend strongly while the arena is safe. Limit displacement during live attacks.
                float strength = 49 + 36 * fight.GravityPulse;
                if (fight.Cue.State == Act.Execute) strength *= .63f;
                observer = new Vector4(player, zoom, MathHelper.Lerp(strength, 119,
                    Math.Clamp(-fight.Time / 18f, 0, 1)) * fight.Implosion);
            }
            fx["gravity"].SetValue(gravity);
            fx["observer"].SetValue(observer);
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
            // Draw the last sky slice, after the biome's hills and trees. Terraria
            // temporarily divides screenWidth/Height by the background zoom
            // during DrawBG. A batch with no transform needs the actual viewport.
            if (Main.dedServ || !active || Current is not { Trial: 0 } fight || minDepth > 0 || maxDepth <= 0) return;
            var viewport = Main.instance.GraphicsDevice.Viewport;
            int w = viewport.Width, h = viewport.Height;
            if (w <= 0 || h <= 0) return;
            float t = (fight.Clock + fight.DeathProgress * Concert.Collapse) / 60f;
            float pulse = fight.Cue.BeatPulse;
            float fade = fight.Phase == 1 ? MathHelper.SmoothStep(0, 1, Math.Min(1, fight.Clock / (fight.Prelude * .4f))) : 1;
            if (fight.Dying) fade = MathHelper.SmoothStep(1, 0, (fight.DeathProgress - .68f) / .32f);
            var rect = new Rectangle(0, 0, w, h);
            var field = Firmament.Value;
            var shift = Vector2.Clamp((Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * .5f - fight.Center) * .000031f,
                new Vector2(-.035f), new Vector2(.035f));
            var drift = shift + new Vector2(.009f * MathF.Sin(t * .19f), .008f * MathF.Cos(t * .23f));
            var fx = basicSky ? null : skyEffect?.Value;
            if (fx != null) {
                fx.Parameters["timeAspect"].SetValue(new Vector4(t, w / (float)h, fade, fight.Phase));
                fx.Parameters["palette"].SetValue(fight.Glow.ToVector3() * (.88f + pulse * .32f));
                fx.Parameters["parallax"].SetValue(drift);
            }
            batch.End();
            batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, fx);
            try {
                if (fx != null) {
                    batch.Draw(field, rect, Color.White);
                    return;
                }
                var size = new Vector2(w, h);
                float scale = 1.12f * Math.Max(w / (float)field.Width, h / (float)field.Height);
                var color = Color.Lerp(Color.White, fight.Glow, .39f) * (.86f + .14f * pulse);
                color.A = 255;
                batch.Draw(field, size * .5f - drift * Math.Min(w, h), null, color * fade,
                    0, field.Size() / 2, scale, SpriteEffects.None, 0);
                if (fight.Phase == 4) return;
                var ring = Ring.Value;
                for (int i = 1; i <= 3; i++)
                    batch.Draw(ring, new Vector2(.5f * w, .34f * h), null, fight.Glow * (.24f * fade),
                        t * .1f * (i == 2 ? -1 : 1), ring.Size() / 2, h * (.21f + .14f * i) / ring.Width, SpriteEffects.None, 0);
            }
            finally {
                batch.End();
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.CurrentFrameFlags.Hacks.CurrentBackgroundMatrixForCreditsRoll);
            }
        }
    }
}
