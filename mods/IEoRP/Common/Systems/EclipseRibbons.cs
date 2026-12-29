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
            VertexColorEnabled = true, TextureEnabled = true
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

    private void Line(Vector2 a, Vector2 b, float width, Color color, float endWidth, Color end,
        bool feather = false, bool radial = false)
    {
        if (Math.Max(a.X, b.X) < boundsMin.X || Math.Min(a.X, b.X) > boundsMax.X ||
            Math.Max(a.Y, b.Y) < boundsMin.Y || Math.Min(a.Y, b.Y) > boundsMax.Y) return;
        if (used + 6 > vertices.Length) Flush();
        Vector2 v = b - a;
        float length = v.Length();
        if (length < .01f) return;
        Vector2 normal = new Vector2(-v.Y, v.X) * (.5f / length);
        Vector2 n = normal * width, m = normal * endWidth;
        // Solid strokes sample the white centre. Emissive strips and flares
        // use the same material and never flush the buffer to change textures.
        float y = feather ? 0 : .5f, x = radial ? 0 : .5f;
        vertices[used] = new(new Vector3(a - n, 0), color, new(x, y));
        vertices[used + 1] = new(new Vector3(a + n, 0), color, new(x, 1-y));
        vertices[used + 2] = new(new Vector3(b - m, 0), end, new(1-x, y));
        vertices[used + 3] = vertices[used + 2];
        vertices[used + 4] = vertices[used + 1];
        vertices[used + 5] = new(new Vector3(b + m, 0), end, new(1-x, 1-y));
        used += 6;
    }

    private static Color Light(Color tint, float strength)
    {
        tint.A = 0;
        return tint * strength;
    }

    private void Aura(Vector2 center, float size, Color tint)
    {
        var offset = new Vector2(size * .5f, 0);
        Line(center - offset, center + offset, size, tint, size, tint, true, true);
    }

    private void Emitter(Vector2 point, Color tint, float spin, float charge)
    {
        Aura(point, 133 + 54 * charge, Light(tint, .36f + charge * .38f));
        Loop(point, 22, 6, spin, 12, Ink);
        Loop(point, 26, 6, spin, 2, tint);
        Loop(point, 14, 6, -spin, 4, Light(tint, .91f));
        Aura(point, 54, Light(tint, .85f));
        for (int i = 0; i < 3; i++) {
            var v = (spin + i * MathHelper.TwoPi / 3).ToRotationVector2();
            Line(point + 20 * v, point + (43 + 10 * charge) * v, 10, Ink, 0, tint);
            Line(point + 22 * v, point + (39 + 10 * charge) * v, 3, Core, 0, tint);
        }
        Line(point - 7 * Vector2.UnitX, point + 7 * Vector2.UnitX, 2, Core);
        Line(point - 8 * Vector2.UnitY, point + 8 * Vector2.UnitY, 2, Core);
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

    // The core profile builds the disk from strips in the existing vertex pool.
    // Draw the far side first, then the shadow, then the approaching gas.
    private void Accretion(Encounter fight)
    {
        float radius = fight.DiskRadius;
        if (radius < 1) return;
        var center = fight.Center;
        float time = fight.Clock / 60f;
        float tilt = .16f * MathF.Sin(.35f * time);
        float fade = Math.Min(1, fight.Clock / 60f);
        int segments = EclipseScene.Reduced ? 36 : 64;
        Aura(center, radius * 4.8f, Light(fight.Glow, .55f * fade));
        for (int side = -1; side <= 1; side += 2) {
            if (side > 0) {
                var shadow = Color.Black * fade;
                var previous = new Vector2(-radius, 0);
                for (int i = 1; i <= segments / 2; i++) {
                    var v = (MathHelper.Pi - i * MathHelper.TwoPi / segments).ToRotationVector2() * radius;
                    Line(center + Vector2.UnitX * previous.X, center + Vector2.UnitX * v.X,
                        2 * previous.Y, shadow, 2 * v.Y, shadow);
                    previous = v;
                }
                Loop(center, radius, segments, 0, 5, Light(Ember, fade));
                Loop(center, radius, segments, 0, 2, Core * fade);
            }
            int layers = EclipseScene.Reduced ? 2 : 4;
            for (int layer = 0; layer < layers; layer++) {
                float orbit = 1.32f + layer * .45f;
                var previous = center + new Vector2(orbit * radius, 0).RotatedBy(tilt);
                float spin = time * 8 / (orbit * MathF.Sqrt(orbit));
                for (int i = 1; i <= segments; i++) {
                    float angle = MathHelper.Pi * i / segments;
                    var v = angle.ToRotationVector2();
                    float bend = side < 0 ? .98f * MathF.Pow(v.Y, 5) : .04f;
                    var point = center + new Vector2(v.X * orbit, side * v.Y * (.135f * orbit + bend))
                        .RotatedBy(tilt) * radius;
                    float heat = .65f + .35f * MathF.Sin(11 * angle - side * spin + layer * 2);
                    var color = Color.Lerp(Ember, Core, heat * (.58f - .35f * v.X));
                    float opacity = fade * (.92f - layer * .18f);
                    Line(previous, point, 22, Light(Ember, .43f * opacity), 22, Light(Gold, .43f * opacity), true);
                    Line(previous, point, 1 + 4 * heat, Light(color, opacity));
                    previous = point;
                }
            }
        }
    }

    private void Arena(Encounter f)
    {
        var c = f.Center;
        var tint = f.Glow;
        float angle = f.Clock * .007f;
        int sides = f.Phase switch { 2 => 4, 3 => 6, 4 => 12, 5 => 5, _ => 8 };
        var border = f.State.Item2;
        Line(border.TopLeft(), border.TopRight(), 3, tint * .6f);
        Line(border.BottomLeft(), border.BottomRight(), 3, tint * .6f);
        Line(border.TopLeft(), border.BottomLeft(), 3, tint * .6f);
        Line(border.TopRight(), border.BottomRight(), 3, tint * .6f);
        Loop(c, 512, sides, angle, 1.5f, Light(tint, .14f));
        for (int i = 0; i < sides; i++) {
            var v = (angle + i * MathHelper.TwoPi / sides).ToRotationVector2();
            var node = c + v * 512;
            Aura(node, 76, Light(tint, .38f));
            Loop(node, 11, 4, -angle, 2, tint * .65f);
            Line(node - 24 * v, node + 24 * v, 2, Light(tint, .6f));
        }
        if (f.Clock < 60) Loop(c, f.Clock * 17, 64, angle, 8, tint * (1 - f.Clock / 60f));
        if (f.Phase == 4) {
            if (!EclipseScene.DetailedDisk) Accretion(f);
            Loop(c, f.Horizon, 96, 0, 3, tint * .73f);
            if (!EclipseScene.Reduced) {
                // Inward dust clearly shows which side of the boundary pulls.
                for (int i = 0; i < 55; i++) {
                    float t = (i * .618034f + f.Clock * .006f) % 1;
                    float r = MathHelper.Lerp(f.Horizon, 140, t);
                    var v = (i * 2.4f + angle + t * t * 1.8f).ToRotationVector2();
                    var head = c + v * r;
                    var tail = head + v * (5 + 13 * t) + new Vector2(v.Y, -v.X) * (t * 36);
                    Line(tail, head, 0, Color.Transparent, 2.5f, Light(tint, .54f * MathF.Sin(t * MathF.PI)));
                }
            }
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
                Emitter(p, tint, angle + i, .5f + .5f * MathF.Sin(angle * 5 + i * 2));
            }
        }
    }

    private void Forecast(Vector2 a, Vector2 b, float width)
    {
        if (!EclipseScene.Reduced) Line(a, b, 13, Light(Gold, .23f), 13, Light(Gold, .14f), true);
        Line(a, b, width + 2, Ink * .86f);
        Line(a, b, width, Gold * .93f);
    }

    private void Shot(EclipseBolt bolt)
    {
        int age = bolt.Age;
        var p = bolt.Origin;
        if (age >= 0 && !bolt.Beam && (bolt.Shape != Form.Portal || age > EclipseBolt.Warp + 6)) {
            var head = bolt.Projectile.Center;
            // Keep a conservative margin for curved tails. Never cull forecasts or beams.
            const float margin = 320;
            if (head.X < boundsMin.X - margin || head.X > boundsMax.X + margin ||
                head.Y < boundsMin.Y - margin || head.Y > boundsMax.Y + margin) return;
        }
        if (age < 0) {
            float t = 1 + age / (float)bolt.Warning;
            if (bolt.Beam) {
                var tip = bolt.Tip;
                Line(p, tip, bolt.Width, Ember * (.09f + t * .22f));
                Forecast(p, tip, 1 + t * 2);
                Emitter(p, Gold, t * 2, t);
                // Place countdowns along long cuts, including when both ends are off screen.
                for (int i = 1; i < 6; i++)
                    Loop(Vector2.Lerp(p, tip, i / 6f), 5 + 28 * (1 - t), 10, t, 2, Gold);
            }
            else {
                if (bolt.Shape == Form.Portal) {
                    Forecast(p, bolt.At(EclipseBolt.Warp - 1), 2);
                    Forecast(bolt.At(EclipseBolt.Warp), bolt.At(88), 2);
                }
                else {
                    // Give beams priority over the many overlapping spiral previews.
                    // Keep the entire future path, with a bright tip counting down.
                    int steps = bolt.Shape == Form.Orbit ? 10 : 1;
                    int stride = steps == 1 ? 75 : 10;
                    Color tint = Color.Lerp(EclipseScene.Current?.Glow ?? Gold, Core, t * .66f);
                    float strength = .32f + .56f * t * t;
                    var a = p;
                    for (int i = 1; i <= steps; i++) {
                        var b = bolt.At(i * stride);
                        float from = strength * (1 - .66f * (i - 1) / steps);
                        float to = strength * (1 - .66f * i / steps);
                        Line(a, b, 3.6f, Ink * from, 2.4f, Ink * to);
                        Line(a, b, 1.5f + t, tint * from, 1.3f, tint * to);
                        a = b;
                    }
                    var mark = bolt.At(4 + (int)(28 * (1 - t)));
                    Aura(mark, 22, Light(tint, .69f));
                    Loop(mark, 3, 4, 0, 2, tint);
                }
                Loop(p, 9 + (1 - t) * 31, EclipseScene.Reduced ? 6 : 12, t, 1.6f, Gold * .52f);
            }
        }
        else if (bolt.Beam) {
            var tip = bolt.Tip;
            float w = bolt.Width;
            var edge = bolt.Shape == Form.Slash ? new Color(255, 31, 98) : Ember;
            var halo = Light(edge, .57f);
            Line(p, tip, w * 3.8f, halo, w * 3.8f, halo, true);
            Line(p, tip, w + 5, Ink);
            Line(p, tip, w, edge);
            Line(p, tip, w * .79f, Gold);
            Line(p, tip, w * .58f, Core);
            if (!EclipseScene.Reduced && bolt.Shape != Form.Wall) {
                var dir = bolt.Direction;
                var normal = new Vector2(-dir.Y, dir.X);
                for (int i = 0; i < 24; ++i) {
                    var spark = p + (tip - p) * ((i * .618034f + age * .023f) % 1)
                        + normal * ((i % 2 == 0 ? 1 : -1) * w * (.57f + .11f * (i % 4)));
                    Line(spark - dir * (20 + 13 * (i % 6)), spark, 0, Color.Transparent, 3, Light(Gold, .92f));
                }
            }
            Emitter(p, edge, age * .08f, 1);
        }
        else {
            int tail = bolt.Shape == Form.Portal && age >= EclipseBolt.Warp ? EclipseBolt.Warp : 0;
            var color = EclipseScene.Current?.Glow ?? Ember;
            var head = bolt.Projectile.Center;
            var end = bolt.At(Math.Max(tail, age - 8));
            if (!EclipseScene.Reduced) {
                Aura(head, 66, Light(color, .76f));
                Line(end, head, 4, Color.Transparent, 43, Light(color, .63f), true);
            }
            Line(end, head, 1, Color.Transparent, 12, color);
            Line(bolt.At(Math.Max(tail, age - 5)), head, 1, Color.Transparent, 6, Core);
        }
        if (bolt.Shape == Form.Portal && age <= EclipseBolt.Warp + 6) {
            var entry = bolt.At(EclipseBolt.Warp - 1);
            var exit = bolt.At(EclipseBolt.Warp);
            var ice = new Color(89, 205, 255);
            Aura(entry, 87, Light(ice, .61f));
            Aura(exit, 87, Light(Gold, .61f));
            Loop(entry, 21, 12, age * .06f, 4, ice);
            Loop(exit, 21, 12, -age * .06f, 4, Gold);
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
        var texture = device.Textures[0];
        var sampler = device.SamplerStates[0];
        try {
            EclipseScene.DrawWell(f);
            device.RasterizerState = RasterizerState.CullNone;
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            effect.World = Matrix.CreateTranslation(-Main.screenPosition.X, -Main.screenPosition.Y, 0);
            effect.View = Main.GameViewMatrix.TransformationMatrix;
            effect.Projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
            device.SamplerStates[0] = SamplerState.LinearClamp;
            effect.Texture = EclipseScene.Radiance.Value;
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
            device.Textures[0] = texture;
            device.SamplerStates[0] = sampler;
        }
    }
}
