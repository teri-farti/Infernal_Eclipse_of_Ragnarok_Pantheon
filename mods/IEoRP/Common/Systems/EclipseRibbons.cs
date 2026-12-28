namespace IEoRP.Common.Systems;

// All geometry is in world pixels. Project once per draw, including HighFPS interpolation draws.
[Autoload(Side = ModSide.Client)]
public sealed class EclipseRibbons : ModSystem
{
    private BasicEffect? effect;
    private VertexPositionColorTexture[] vertices = [];
    private Vector2 boundsMin, boundsMax;
    private static readonly System.Buffers.ArrayPool<VertexPositionColorTexture> Pool =
        System.Buffers.ArrayPool<VertexPositionColorTexture>.Shared;
    private int used;
    private static readonly Color Ink = new(25, 4, 27);
    private static readonly Color Ember = new(255, 67, 45);
    private static readonly Color Gold = new(255, 199, 66);
    private static readonly Color Core = new(255, 251, 224);

    public override void PostSetupContent()
    {
        if (Main.dedServ) return;
        vertices = Pool.Rent(32768);
        Main.QueueMainThreadAction(() => effect = new BasicEffect(Main.instance.GraphicsDevice) {
            VertexColorEnabled = true, TextureEnabled = false
        });
    }

    public override void Unload()
    {
        used = 0;
        if (vertices.Length != 0) Pool.Return(vertices);
        vertices = [];
        var old = effect;
        effect = null;
        if (old != null) Main.QueueMainThreadAction(old.Dispose);
    }

    private void Flush()
    {
        if (used == 0) return;
        Main.instance.GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, used / 3);
        used = 0;
    }

    private void Line(Vector2 a, Vector2 b, float width, Color color, float endWidth, Color end)
    {
        if (Math.Max(a.X, b.X) < boundsMin.X || Math.Min(a.X, b.X) > boundsMax.X ||
            Math.Max(a.Y, b.Y) < boundsMin.Y || Math.Min(a.Y, b.Y) > boundsMax.Y) return;
        if (used + 6 > vertices.Length) Flush();
        Vector2 v = b - a;
        float length = v.Length();
        if (length < .01f) return;
        Vector2 normal = new Vector2(-v.Y, v.X) * (.5f / length);
        Vector2 n = normal * width, m = normal * endWidth;
        vertices[used] = new(new Vector3(a - n, 0), color, Vector2.Zero);
        vertices[used + 1] = new(new Vector3(a + n, 0), color, Vector2.UnitY);
        vertices[used + 2] = new(new Vector3(b - m, 0), end, Vector2.UnitX);
        vertices[used + 3] = vertices[used + 2];
        vertices[used + 4] = vertices[used + 1];
        vertices[used + 5] = new(new Vector3(b + m, 0), end, Vector2.One);
        used += 6;
    }

    private void Line(Vector2 a, Vector2 b, float width, Color c) => Line(a, b, width, c, width, c);

    private void Loop(Vector2 center, float radius, int sides, float angle, float width, Color color)
    {
        var v = angle.ToRotationVector2() * radius;
        var step = (MathHelper.TwoPi / sides).ToRotationVector2();
        for (int i = 0; i < sides; i++) {
            Vector2 next = new(v.X * step.X - v.Y * step.Y, v.X * step.Y + v.Y * step.X);
            Line(center + v, center + next, width, color);
            v = next;
        }
    }

    private void Arena(Encounter f)
    {
        var c = f.Center;
        var tint = f.Glow;
        float angle = f.Clock * .007f;
        int sides = f.Trial switch { 1 => 3, 2 => 8, 3 => 6,
            _ => f.Phase switch { 2 => 4, 3 => 6, 4 => 12, 5 => 5, _ => 8 } };
        var border = f.State.Item2;
        Line(border.TopLeft(), border.TopRight(), 3, tint * .6f);
        Line(border.BottomLeft(), border.BottomRight(), 3, tint * .6f);
        Line(border.TopLeft(), border.BottomLeft(), 3, tint * .6f);
        Line(border.TopRight(), border.BottomRight(), 3, tint * .6f);
        Loop(c, 512, sides, angle, 2, tint * .27f);
        if (!EclipseScene.Reduced) Loop(c, 540, sides, -angle, 2, tint * .19f);
        for (int i = 0; i < sides; i++) {
            var v = (angle + i * MathHelper.TwoPi / sides).ToRotationVector2();
            Loop(c + v * 512, 16, 4, -angle, 3, tint * .68f);
        }
        if (f.Clock < 60) Loop(c, f.Clock * 17, 64, angle, 8, tint * (1 - f.Clock / 60f));
        if (f.Trial != 0) {
            for (int i = 0; i < 12; i++) {
                Vector2 v = (i * MathHelper.TwoPi / 12).ToRotationVector2();
                if (f.Trial == 1) {
                    var coal = c + new Vector2((i - 5.5f) * 94, 506);
                    Line(coal, coal - new Vector2(0, 43 + 22 * MathF.Sin(i + angle * 9)),
                        15, tint * .74f, 1, Color.Transparent);
                }
                else if (f.Trial == 2) {
                    float wave = 40 * MathF.Sin(angle * 4 + i);
                    Loop(c + new Vector2(i < 6 ? -760 : 760, (i % 6 - 2.5f) * 140 + wave),
                        21, 12, 0, 3, tint * .58f);
                }
                else Line(c + v * 392, c + v * 464, 2, tint * .72f, 12, Color.Transparent);
            }
            return;
        }
        if (f.Phase == 4) {
            Loop(c, f.Horizon, 80, 0, 3, tint * .68f);
            for (int i = 0; i < 24; i++) {
                Vector2 v = (angle + i * MathHelper.TwoPi / 24).ToRotationVector2();
                Line(c + v * f.Horizon, c + v * (f.Horizon - 72), 5, tint * .5f, 0, Color.Transparent);
            }
        }
        if (f.Finale && f.Clock <= Encounter.Survival + 40) {
            int remaining = Encounter.Survival - f.Clock;
            Loop(c, remaining < 0 ? -remaining * 32 : 40 + remaining * .47f, 80, 0, 5, tint * .74f);
            for (int i = 0; i * 60 < remaining; i++) {
                var v = (i * MathHelper.TwoPi / 20 - MathHelper.PiOver2).ToRotationVector2();
                Line(f.NPC.Center + v * 118, f.NPC.Center + v * 133, 5, Core);
            }
        }
        if (f.Phase is 2 or 3) {
            for (int i = 0; i < 3; i++) {
                var p = f.Satellite(i);
                Line(c, p, 2, tint * .15f);
                Loop(p, 32, f.Phase == 2 ? 3 : 6, angle, 5, tint);
                Loop(p, 20, 4, -angle, 8, Ink);
                Loop(p, 11, 4, angle, 6, Core);
            }
        }
    }

    private void Forecast(Vector2 a, Vector2 b, float width)
    {
        Line(a, b, width + 3, Ink * .8f);
        Line(a, b, width, Gold * .95f);
    }

    private void Shot(EclipseBolt bolt)
    {
        int age = bolt.Age;
        var p = bolt.Origin;
        if (age < 0) {
            float t = 1 + age / (float)bolt.Warning;
            if (bolt.Beam) {
                var tip = bolt.Tip;
                Line(p, tip, bolt.Width, Ember * (.09f + t * .22f));
                Forecast(p, tip, 1 + t * 2);
                // Place countdowns along long cuts, including when both ends are off screen.
                for (int i = 1; i < 6; i++)
                    Loop(Vector2.Lerp(p, tip, i / 6f), 5 + 28 * (1 - t), 10, t, 2, Gold);
            }
            else {
                if (bolt.Shape == Form.Orbit) {
                    for (int i = 0; i < 100; i += 10) Forecast(bolt.At(i), bolt.At(i + 10), 1.5f);
                }
                else if (bolt.Shape == Form.Portal) {
                    Forecast(p, bolt.At(EclipseBolt.Warp - 1), 2);
                    Forecast(bolt.At(EclipseBolt.Warp), bolt.At(88), 2);
                }
                else Forecast(p, bolt.At(75), 1 + t);
                Loop(p, 9 + (1 - t) * 31, EclipseScene.Reduced ? 6 : 12, t, 2, Gold);
            }
        }
        else if (bolt.Beam) {
            Line(p, bolt.Tip, bolt.Width + 12, Ink);
            Line(p, bolt.Tip, bolt.Width + 7, Ember);
            Line(p, bolt.Tip, bolt.Width * .78f, Gold);
            Line(p, bolt.Tip, bolt.Width * .46f, Core);
        }
        else {
            int tail = bolt.Shape == Form.Portal && age >= EclipseBolt.Warp ? EclipseBolt.Warp : 0;
            var color = bolt.Trial switch {
                1 => new Color(255, 142, 49), 2 => new Color(34, 221, 193),
                3 => new Color(183, 97, 255), _ => Ember
            };
            Line(bolt.At(Math.Max(tail, age - 7 - bolt.Trial * 2)), bolt.Projectile.Center,
                1, Color.Transparent, 12, color);
            Line(bolt.At(Math.Max(tail, age - 5)), bolt.Projectile.Center, 1, Color.Transparent, 6, Core);
        }
        if (bolt.Shape == Form.Portal && age <= EclipseBolt.Warp + 6) {
            Loop(bolt.At(EclipseBolt.Warp - 1), 21, 8, age * .06f, 4, new Color(116, 189, 255));
            Loop(bolt.At(EclipseBolt.Warp), 21, 8, -age * .06f, 4, Gold);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || EclipseScene.Current is not { } f || !f.NPC.active || effect == null) return;
        var viewport = new Vector2(Main.screenWidth, Main.screenHeight);
        var half = viewport / Main.GameViewMatrix.Zoom * .5f + new Vector2(64);
        boundsMin = Main.screenPosition + viewport * .5f - half;
        boundsMax = Main.screenPosition + viewport * .5f + half;
        var device = Main.instance.GraphicsDevice;
        var rasterizer = device.RasterizerState;
        var blend = device.BlendState;
        var depth = device.DepthStencilState;
        try {
            device.RasterizerState = RasterizerState.CullNone;
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            effect.World = Matrix.CreateTranslation(-Main.screenPosition.X, -Main.screenPosition.Y, 0);
            effect.View = Main.GameViewMatrix.TransformationMatrix;
            effect.Projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
            effect.CurrentTechnique.Passes[0].Apply();
            Arena(f);
            foreach (var shot in Main.ActiveProjectiles)
                if (shot.ModProjectile is EclipseBolt bolt) Shot(bolt);
            Flush();
        }
        finally {
            used = 0;
            device.RasterizerState = rasterizer;
            device.BlendState = blend;
            device.DepthStencilState = depth;
        }
    }
}
