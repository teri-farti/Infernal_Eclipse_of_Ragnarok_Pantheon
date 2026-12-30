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
        float margin = .5f * Math.Max(width, endWidth);
        if (Math.Max(a.X, b.X) < boundsMin.X - margin || Math.Min(a.X, b.X) > boundsMax.X + margin ||
            Math.Max(a.Y, b.Y) < boundsMin.Y - margin || Math.Min(a.Y, b.Y) > boundsMax.Y + margin) return;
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
        var center = fight.WellCenter;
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

    // The solar envelope contracts before the singularity opens. Tangential
    // streamers terminate on the photon ring, not on the player's position.
    private void Quasar(Encounter f)
    {
        var c = f.WellCenter;
        float clock = f.Clock;
        float t = clock / 60;
        float crush = f.Implosion;
        float r = f.DiskRadius;
        bool low = EclipseScene.Reduced;
        var ice = new Color(93, 229, 255);
        var violet = new Color(130, 53, 255);
        var fire = new Color(255, 104, 30);
        if (clock < 55) {
            float alpha = Math.Clamp(clock / 10, 0, 1) * Math.Clamp((52 - clock) / 10, 0, 1);
            float sun = 158 * (1 - crush) + 32;
            Aura(c, sun * 5, Light(fire, alpha));
            Aura(c, sun * 3, Light(Gold, .93f * alpha));
            for (int i = 0; i < 48; ++i) {
                float a = i * MathHelper.TwoPi / 48 + t * 1.8f;
                Vector2 v = a.ToRotationVector2();
                var limb = c + v * (sun * (.93f + .07f * MathF.Sin(i * 5 + t * 23)));
                Line(c, limb, 3, Core * alpha, sun * .152f, Gold * alpha);
                var b = c + (a + .36f).ToRotationVector2() * (sun * (1.1f + .24f * MathF.Sin(i * 17 + 8 * t)));
                Line(limb, b, sun * .17f, Light(fire, alpha), 0, Color.Transparent);
            }
            Loop(c, sun, 80, 0, 5, Light(Core, alpha));
        }
        if (r < 2) return;
        float flash = Math.Max(0, 1 - Math.Abs(clock - 49) / 11);
        float heat = .65f + .24f * f.GravityPulse + .11f * f.Cue.BeatPulse;
        float tilt = .24f * MathF.Sin(t * .93f) - .18f;
        var axis = tilt.ToRotationVector2();
        var pole = new Vector2(-axis.Y, axis.X);
        Aura(c, r * 6.7f, Light(violet, heat * .53f));
        Aura(c, r * 3.4f, Light(ice, heat * .76f));
        if (flash > 0) {
            Loop(c, 45 + (clock - 37) * 29, 80, 0, 6, Light(Core, flash));
            Line(c - axis * 970, c + axis * 970, 8, Light(ice, flash));
            Aura(c, 860, Light(Core, flash * .7f));
        }
        // Opposed plasma jets fan into filaments on their way out. They stay
        // diffuse, distinct from the white, hard-edged damage volumes.
        for (int sign = -1; sign <= 1; sign += 2) {
            var a = c + pole * (sign * r * .77f);
            var b = c + pole * (sign * r * (3.5f + heat));
            Line(a, b, r * .32f, Light(ice, .56f), r * .95f, Color.Transparent, true);
            Line(a, b, r * .15f, Light(Core, .52f), r * .34f, Color.Transparent, true);
            if (low) continue;
            for (int j = 0; j < 4; ++j) {
                var prev = a;
                for (int k = 1; k <= 18; ++k) {
                    float u = k / 18f;
                    var point = Vector2.Lerp(a, b, u) + axis *
                        (MathF.Sin(u * 18 - clock * .17f + j * 1.57f) * u * r * .21f);
                    Line(prev, point, 2.4f, Light(ice, (1 - u) * .46f));
                    prev = point;
                }
            }
        }
        int streams = low ? 9 : 24;
        for (int i = 0; i < streams; ++i) {
            float angle = i * 2.4f + t * (1.6f + .05f * (i % 7));
            var prev = c;
            int steps = low ? 10 : 24;
            for (int j = 0; j <= steps; ++j) {
                float u = j / (float)steps;
                float a = angle + u * (1.2f + u * 1.8f);
                float radius = r * (1.02f + (1 - u) * (1 - u) * (1.3f + .41f * (i % 5)));
                var point = c + (axis * MathF.Cos(a) + pole * MathF.Sin(a) *
                    (.32f + .67f * u)) * radius;
                float shimmer = MathF.Sin(12 * u - clock * .16f + i);
                Color tint = Color.Lerp(i % 3 == 0 ? fire : violet, ice, u * u);
                if (j > 0) Line(prev, point, .9f + 4 * u, Light(tint, u * (.46f + .32f * shimmer)));
                prev = point;
            }
        }
        // Opaque shadow cuts every far-side arc and both jets. The outline
        // remains continuous at low quality and needs no extra render target.
        int count = low ? 48 : 104;
        var previous = new Vector2(-r, 0);
        for (int i = 1; i <= count / 2; i++) {
            var v = (MathHelper.Pi - i * MathHelper.TwoPi / count).ToRotationVector2() * r;
            Line(c + Vector2.UnitX * previous.X, c + Vector2.UnitX * v.X,
                2 * previous.Y, Color.Black, 2 * v.Y, Color.Black);
            previous = v;
        }
        Loop(c, r + 5, count, 0, 9, Light(violet, heat * .92f));
        Loop(c, r + 2, count, 0, 4, Light(ice, .82f));
        Loop(c, r, count, 0, 2, Core);
        for (int i = 0; i < 7; ++i) {
            var v = (clock * .056f + i * 2.4f).ToRotationVector2();
            var point = c + v * (r + 3);
            Aura(point, 66, Light(i % 2 == 0 ? ice : Gold, heat * .64f));
        }
    }

    private void Arena(Encounter f)
    {
        var c = f.Center;
        var tint = f.Glow;
        float angle = f.Clock * .015f;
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
            c = f.WellCenter;
            if (!EclipseScene.DetailedDisk) Accretion(f);
            Quasar(f);
            Loop(c, f.Horizon, 96, 0, 3, tint * .73f);
            if (!EclipseScene.Reduced) {
                // Inward dust clearly shows which side of the boundary pulls.
                for (int i = 0; i < 55; i++) {
                    float t = (i * .618034f + f.Clock * .011f) % 1;
                    float r = MathHelper.Lerp(f.Horizon, f.DiskRadius + 14, t);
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
        var cue = f.Cue;
        if (cue.State == Act.Telegraph) {
            var cross = f.Mark;
            float size = 55 + (1 - cue.Charge) * 116;
            Loop(cross, size, sides, angle + cue.Charge * 3, 3, tint);
            Loop(cross, size * .72f, 4, -angle, 2, Core);
            for (int i = 0; i < 4; i++) {
                var n = (i * MathHelper.PiOver2).ToRotationVector2();
                Line(cross + n * (size - 20), cross + n * (size + 36), 4, Core);
            }
        }
        // Fractures propagate through the arena behind the live warnings.
        if (!EclipseScene.Reduced && cue.Recoil > 0 && cue.Attack is Strike.Zenith or Strike.Shears or Strike.Ram) {
            for (int i = 0; i < 9; i++) {
                var v = (i * 2.4f + f.Phase).ToRotationVector2();
                var a = f.Mark;
                for (int j = 1; j <= 9; ++j) {
                    var b = a + v * (65 + 14 * j) + new Vector2(-v.Y, v.X) * (51 * MathF.Sin(i * 19 + j * 7));
                    Line(a, b, 13 - j, Ink * cue.Recoil);
                    Line(a, b, 6 - .5f * j, tint * cue.Recoil);
                    a = b;
                }
            }
        }
    }

    private void Forecast(Vector2 a, Vector2 b, float width)
    {
        if (!EclipseScene.Reduced) Line(a, b, 13, Light(Gold, .23f), 13, Light(Gold, .14f), true);
        Line(a, b, width + 2, Ink * .86f);
        Line(a, b, width, Gold * .93f);
    }

    private void Plume(EclipseBolt bolt)
    {
        int age = bolt.Age;
        Color hue = bolt.Shape == Form.Dawn ? new Color(124, 149, 255) : new Color(255, 115, 59);
        if (age < 0) {
            float charge = 1 + age / (float)bolt.Warning;
            Vector2 a = bolt.Origin;
            for (int i = 1; i <= bolt.Flight; ++i) {
                var b = bolt.At(Concert.Stop + i);
                Line(a, b, 5, Ink * .74f);
                Line(a, b, 1 + charge * 2, Color.Lerp(hue, Core, charge * .66f));
                a = b;
            }
            var rune = bolt.At(Concert.Stop + 2 + (int)(4 * (1 - charge)));
            Aura(rune, 64, Light(hue, .9f));
            Loop(rune, 14 - 5 * charge, 4, bolt.Projectile.ai[0], 3, Core);
            return;
        }
        bolt.Segment(age, out var tail, out var tip);
        var d = (tip - tail).SafeNormalize(bolt.Direction);
        var n = new Vector2(-d.Y, d.X);
        for (int i = 1; i <= 6 && i + Concert.Stop <= age; ++i) {
            float fade = 1 - i / 7f;
            var a = bolt.At(age - i);
            var b = bolt.At(age - i + 1);
            Line(a, b, 50 * fade, Light(hue, fade * .56f), 67 * fade, Light(hue, fade * .85f), true);
            Line(a, b, 10 * fade, hue * fade, 15 * fade, Core * fade);
            for (int side = -1; side <= 1; side += 2)
                Line(a + n * (side * i * 5), b + n * (side * (i - 1) * 5), 2, hue * fade);
        }
        Aura(tip, 93, Light(hue, .86f));
        Line(tail - d * 18, tip + d * 9, 36, Ink, 1, Ink);
        Line(tail - d * 14, tip + d * 8, 29, hue, 1, Core);
        Line(tail - d * 18, tip + d * 6, 14, Core, 1, Core);
        for (int side = -1; side <= 1; side += 2)
            Line(tip - d * 56 + n * (side * 26), tip, 2, hue, 7, Core);
    }

    private void Torrent(EclipseBolt bolt, Vector2 p, Vector2 tip, float w)
    {
        bool stellar = bolt.Shape == Form.Sun;
        bool blade = bolt.Shape is Form.Slash or Form.LeftBlade or Form.RightBlade;
        bool economy = EclipseScene.Reduced;
        int age = bolt.Age;
        float ageF = Math.Max(0, age - Concert.Stop);
        float speed = stellar ? 59 + 3.2f * ageF : 67 + 2.8f * ageF;
        var d = (tip - p).SafeNormalize(Vector2.UnitY);
        var n = new Vector2(-d.Y, d.X);
        var hue = stellar ? new Color(120, 71, 255) : blade ? new Color(255, 31, 98)
            : bolt.Shape == Form.Laser ? new Color(255, 64, 18) : new Color(25, 137, 255);
        var rim = stellar ? new Color(56, 235, 255) : blade ? new Color(255, 126, 201)
            : bolt.Shape == Form.Laser ? new Color(255, 192, 41) : new Color(87, 255, 234);
        float len = Vector2.Distance(tip, p);
        float pulse = .9f + .1f * MathF.Cos(age * 1.7f);
        bool heavy = stellar || bolt.Shape == Form.Laser;
        if (stellar) {
            float y = (boundsMin.Y + boundsMax.Y) * .5f;
            Line(new(boundsMin.X, y), new(boundsMax.X, y), boundsMax.Y - boundsMin.Y,
                new Color(6, 2, 20) * .36f);
        }
        // Three concentric, additive falloffs. Keep the opaque boundary on top.
        float extent = (stellar ? 7.8f : 5.9f) * w;
        if (!economy) Line(p, tip, extent, Light(hue, .45f * pulse), extent * 1.08f, Light(hue, .36f), true);
        Line(p, tip, w * 3.8f, Light(hue, .92f), w * 3.8f, Light(hue, .94f), true);
        for (int side = -1; side <= 1; side += 2) {
            var edge = n * (side * w * .5f);
            Line(p + edge, tip + edge, w, Light(rim, .63f), w, Light(hue, .85f), true);
        }
        Line(p, tip, w + 6, Ink);
        Line(p, tip, w, hue);
        Line(p, tip, w * .81f, rim);
        Line(p, tip, w * .53f, Core);
        if (len < 100) return;
        if (heavy) {
            // Travelling compression fronts. Ellipses have their minor axis
            // along the ray and accelerate away from the aperture.
            float blast = Math.Max(0, 1 - age / 10f);
            Aura(p, w * (4 + 4 * blast), Light(rim, .84f * blast));
            int fronts = economy ? 1 : 4;
            for (int k = 0; k < fronts; k++) {
                float dist = (k * 375 + ageF * (40 + 1.84f * ageF)) % 1500;
                if (dist >= len) continue;
                var axis = p + d * dist;
                float strength = 1 - dist / 1500;
                float radius = w * (.72f + dist * .00048f + blast * .47f);
                var last = axis + n * radius;
                for (int j = 1; j <= 24; j++) {
                    var v = (j * MathHelper.TwoPi / 24).ToRotationVector2();
                    var next = axis + (n * v.X + d * (v.Y * .27f)) * radius;
                    Line(last, next, 11 * strength, Light(rim, .59f * strength));
                    Line(last, next, 3 * strength, Light(Core, strength));
                    last = next;
                }
            }
        }
        // Render in world space. Only the texture flow accelerates here. The
        // physical sweep uses the two endpoints shared with Colliding.
        float shift = ageF * speed;
        int strands = economy ? 1 : stellar ? 4 : 2;
        for (int side = -1; side <= 1; side += 2) {
            var edge = n * (side * w);
            for (int j = 0; j < strands; j++) {
                float offset = .27f + j * .059f;
                float amp = stellar ? .095f : .024f;
                float step = stellar ? 26 : 42;
                Vector2 a = p + edge * offset;
                for (float x = step; x < len; x += step) {
                    float wave = MathF.Sin((x - shift * (.54f + .13f * j)) * .021f + side * j + j * 2.5f);
                    var b = p + d * x + edge * (offset + wave * amp);
                    Line(a, b, w * (.035f + .021f * wave) + 1, j % 2 == 0 ? Core : hue);
                    a = b;
                }
            }
            float stride = stellar ? 168 : 128;
            for (float x = (shift + (side < 0 ? 37 : 0)) % stride; x < len; x += stride) {
                var point = p + d * x;
                var head = point + edge * .47f;
                Line(head - 90 * d, head, 0, Color.Transparent, w * .064f, Core);
                Line(head, point - d * 32 + edge * .22f, 4, Core, 8, rim);
                if (economy) continue;
                var spark = point + edge * (.75f + .22f * MathF.Sin(x * .013f + ageF));
                Line(spark - 113 * d, spark, 1, Color.Transparent, 4, Light(rim, .95f));
                Aura(spark, 44, Light(hue, .66f));
            }
        }
        if (!economy) {
            for (int i = 0; i < 36; ++i) {
                float s = (i * 193.17f + ageF * (83 + 7 * (i % 5))) % len;
                float side = i % 2 == 0 ? 1 : -1;
                float u = (i * .618f + ageF * .069f) % 1;
                var spark = p + d * s + n * (side * w * (.53f + u * u * 1.17f));
                Line(spark - d * (30 + i % 7 * 12) - n * (side * u * 18), spark,
                    0, Color.Transparent, 4, Light(Core, 1 - u * .72f));
                if (i % 4 == 0) {
                    Line(spark - n * 19, spark + n * 19, 3, Light(rim, .8f), 1, Color.Transparent);
                    Aura(spark, 65, Light(rim, .55f));
                }
            }
        }
        Aura(p, w * 5, Light(hue, .87f));
        Aura(p, w * 2.8f, Light(Core, .89f));
        Emitter(p, rim, ageF * .41f, 1);
    }

    private void Shot(EclipseBolt bolt)
    {
        if (bolt.Shape is Form.Dawn or Form.Dusk) { Plume(bolt); return; }
        int age = bolt.Age;
        var p = bolt.Origin;
        if (bolt.Shape == Form.Blast) {
            float charge = Math.Clamp(1 + age / (float)bolt.Warning, 0, 1);
            float r = age < 0 ? bolt.Span : bolt.Radius;
            var edge = EclipseScene.Current?.Glow ?? Ember;
            Aura(p, 2 * r, Light(edge, age < 0 ? .25f : .91f));
            Loop(p, r, 48, 0, 9, Ink);
            Loop(p, r, 48, 0, 5, age < 0 ? Gold : Core);
            Loop(p, r * (1 - charge), 12, charge * 3, 3, Gold);
            for (int i = 0; i < 22; i++) {
                var v = (i * MathHelper.TwoPi / 22).ToRotationVector2();
                Line(p + v * 3, p + v * r, 3, edge * .3f, age < 0 ? 9 : r * .3f,
                    age < 0 ? Ember * .58f : Core);
            }
            return;
        }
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
                if (bolt.Shape is Form.Laser or Form.Sun) bolt.Segment(0, out p, out tip);
                if (bolt.Shape is Form.Cage or Form.LeftBlade or Form.RightBlade or Form.Sun or Form.Laser) {
                    Vector2 previous = p, end = tip;
                    for (int i = 1; i <= 8; ++i) {
                        bolt.Segment(Concert.Stop + (bolt.Sweep * i + 7) / 8, out var u, out var v);
                        Line(previous, u, 3, Gold);
                        Line(end, v, 3, Gold);
                        Line(u, v, i == 8 ? 4 : 2, Gold * (i == 8 ? .83f : .22f));
                        previous = u;
                        end = v;
                    }
                }
                Line(p, tip, bolt.Width, Ember * (.09f + t * .22f));
                Forecast(p, tip, 1 + t * 2);
                Emitter(p, Gold, t * 9, t);
                var travel = (tip - p).SafeNormalize(Vector2.UnitY);
                var across = new Vector2(-travel.Y, travel.X);
                int bars = Math.Max(1, (int)((tip - p).Length() / 173));
                for (int i = 0; i < bars; ++i) {
                    float u = (i + (t * (5 + 9 * t)) % 1) / bars;
                    var head = Vector2.Lerp(p, tip, u);
                    for (int side = -1; side <= 1; side += 2) {
                        var wing = across * (side * bolt.Width * .45f);
                        Line(head + wing - travel * 39, head + wing, 1, Color.Transparent, 3, Gold);
                        Line(head + wing, head + wing * .56f - travel * 16, 3, Core, 1, Ember);
                    }
                }
                // Place countdowns along long cuts, including when both ends are off screen.
                for (int i = 1; i < 6; i++)
                    Loop(Vector2.Lerp(p, tip, i / 6f), 5 + 28 * (1 - t), 10, t * 6, 2, Gold);
            }
            else {
                if (bolt.Shape == Form.Portal) {
                    Forecast(p, bolt.At(EclipseBolt.Warp - 1), 2);
                    Forecast(bolt.At(EclipseBolt.Warp), bolt.At(88), 2);
                }
                else {
                    // Give beams priority over the many overlapping spiral previews.
                    // Keep the entire future path, with a bright tip counting down.
                    int steps = bolt.Shape == Form.Orbit ? 5 : 1;
                    int stride = steps == 1 ? 75 : 6;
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
                if (bolt.Shape != Form.Orbit)
                    Loop(p, 9 + (1 - t) * 31, EclipseScene.Reduced ? 6 : 12, t, 1.6f, Gold * .52f);
            }
        }
        else if (bolt.Beam) {
            bolt.Segment(age, out p, out var tip);
            float w = bolt.Width;
            if (bolt.Shape == Form.Ram) {
                Line(bolt.Origin, p, 2, Color.Transparent, w * .84f, Light(Ember, .43f), true);
                Aura(tip, w * 1.6f, Light(Core, .94f));
                Loop(tip, w / 2, 20, age * .06f, 4, Core);
            }
            Torrent(bolt, p, tip, w);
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
        if (Main.dedServ || EclipseScene.Current is not { Dying: false } f || !f.NPC.active || effect == null) return;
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
            if (!EclipseScene.Reduced && GetInstance<EncounterConfig>().Distortion) {
                var cue = f.Cue;
                float flash = cue.State == Act.PhaseTransition || f.Finale && f.Clock <= 6
                    ? Math.Max(0, 1 - f.Clock / 7f)
                    : cue.State == Act.Execute && cue.Heavy ? Math.Max(0, 1 - cue.Delta / 5f) : 0;
                if (flash > 0) {
                    var y = (boundsMin.Y + boundsMax.Y) * .5f;
                    Line(new Vector2(boundsMin.X, y), new Vector2(boundsMax.X, y),
                        boundsMax.Y - boundsMin.Y, Light(Core, Concert.Flash * flash));
                }
            }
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
