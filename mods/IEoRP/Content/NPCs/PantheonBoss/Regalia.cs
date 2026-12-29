namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    private float lift, liftSpeed, torsion, tiltSpeed, rotation, spinSpeed;
    private int glitch, poseTime;
    private Vector2[]? wake;
    private int samples;

    private void Animate()
    {
        Movement m = Cue;
        if (glitch > 0) glitch--;
        if (m.State == Act.Execute && m.Delta < Concert.Stop) return;
        poseTime = Clock;
        float goal = m.State switch {
            Act.Telegraph => m.Charge * m.Charge,
            Act.Execute => -.52f * m.Recoil,
            Act.Recovery => -.46f,
            Act.PhaseTransition => MathF.Sin(Clock * MathHelper.Pi / Prelude),
            _ => 0
        };
        liftSpeed = (liftSpeed + (goal - lift) * .17f) * .78f;
        lift += liftSpeed;
        float lean = Math.Clamp(-NPC.velocity.X * .004f, -.16f, .16f) - Axis.X * m.Recoil * .31f;
        tiltSpeed = (tiltSpeed + (lean - torsion) * .12f) * .77f;
        torsion += tiltSpeed;
        spinSpeed += (.013f + .29f * m.Charge * m.Charge + .05f * m.BeatPulse - spinSpeed) * .21f;
        rotation = (rotation + spinSpeed) % MathHelper.TwoPi;
        wake ??= new Vector2[8];
        if (samples > 0 && Vector2.DistanceSquared(wake[0], NPC.Center) > 400 * 400) samples = 0;
        samples = Math.Min(wake.Length, samples + 1);
        for (int i = samples - 1; i > 0; --i) wake[i] = wake[i - 1];
        wake[0] = NPC.Center;
    }

    private void DrawKinetics(SpriteBatch batch, Vector2 screen, Vector2 center)
    {
        var m = Cue;
        var ring = EclipseScene.Ring.Value;
        var steel = EclipseScene.Pinion.Value;
        Color accent = Phase switch {
            1 => new(151, 196, 236), 2 => new(174, 87, 255), 3 => new(255, 104, 41),
            4 => new(255, 65, 106), _ => new(114, 132, 255)
        };
        if (m.Attack == Strike.Ram && m.State == Act.Execute && wake != null) {
            var body = TextureAssets.Npc[NPC.type].Value;
            for (int i = 1; i < samples; i++) {
                float fade = 1 - i / 8f;
                batch.Draw(body, wake[i] - screen, null, accent * (.46f * fade), torsion,
                    body.Size() * .5f, new Vector2(1 + i * .12f, fade), SpriteEffects.None, 0);
                Shine(batch, wake[i] - screen, new(480, 102 * fade), Axis.ToRotation(), Glow, .5f * fade);
            }
        }
        bool opening = m.State is Act.Intro or Act.PhaseTransition;
        float flare = opening ? Math.Clamp(1 - Clock / (float)Prelude, 0, 1) : m.Recoil;
        if (opening || m.Charge > 0) {
            float radius = opening ? 198 + flare * 458 : 265 - m.Charge * 155;
            batch.Draw(ring, center, null, accent * .86f, -rotation,
                ring.Size() / 2, radius * 2 / ring.Width, SpriteEffects.None, 0);
            Shine(batch, center, new(94, 740), 0, accent, .9f * (m.Charge + flare));
        }
        if (EclipseScene.Reduced) return;
        if (glitch > 0) flare = Math.Max(flare, glitch * .09f);
        for (int i = 0; i < 10; i++) {
            float a = i * MathHelper.TwoPi / 10 + rotation * .24f;
            float radius = 76 + 56 * lift + 6 * MathF.Sin(poseTime * .1f + i);
            var pos = center + a.ToRotationVector2() * radius;
            batch.Draw(steel, pos, null, Color.Lerp(accent, Color.White, .42f),
                a + MathHelper.PiOver2 + lift * .55f, steel.Size() * .5f, .32f, SpriteEffects.None, 0);
        }
        if (flare <= 0) return;
        Shine(batch, center, new(1320, 26), torsion, Color.White, flare);
        Shine(batch, center, new(412, 343), 0, Glow, flare);
        for (int i = 0; i < 44; ++i) {
            float a = i * 2.4f + Phase;
            var v = a.ToRotationVector2();
            float r = 64 + (1 - flare * flare) * (125 + i % 9 * 55);
            var p = center + v * r;
            if (opening && i % 3 == 0)
                batch.Draw(steel, p, null, accent * flare, a + flare * 9, steel.Size() * .5f,
                    .22f + .06f * (i % 5), SpriteEffects.None, 0);
            else Shine(batch, p, new(73 * flare, 6), a, i % 2 == 0 ? accent : Glow, flare);
        }
    }

    // One rigid root, three independent wing joints and a trailing mantle.
    // Use encounter time rather than frame counts for pause, replay and late joins.
    private void Procession(SpriteBatch batch, Vector2 center, float spread, float beat)
    {
        float t = poseTime / 60f;
        var ring = EclipseScene.Ring.Value;
        var robe = EclipseScene.Shroud.Value;
        var blade = EclipseScene.Pinion.Value;
        var color = Glow;
        float sweep = MathF.Sin(t * 2.15f);
        float tilt = Math.Clamp(NPC.velocity.X * .013f, -.34f, .34f);
        float charge = Math.Clamp(Clock / (float)Math.Max(1, Prelude), 0, 1);
        float reveal = MathF.Sin(MathHelper.Pi * charge);
        if (Finale) reveal = Math.Max(0, 1 - Math.Abs(Clock - Survival) / 33f);
        if (reveal > .01f) {
            var accent = color;
            accent.A = 0;
            float radius = Finale ? 108 + (1 - reveal) * 750 : 140 + 580 * (1 - charge);
            batch.Draw(ring, center, null, accent * (.72f * reveal), -t,
                ring.Size() / 2, radius / ring.Width, SpriteEffects.None, 0);
            Shine(batch, center, new(1300 * reveal, 24), 0, Color.White, reveal * .81f);
        }
        int count = EclipseScene.Reduced ? 1 : Phase switch { 2 => 2, 4 => 4, _ => 3 };
        for (int side = -1; side <= 1; side += 2) {
            var flip = side < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            var pivot = center + new Vector2(89 * side, -15 + 8 * sweep);
            for (int j = 0; j < count; ++j) {
                float offset = j - (count - 1) * .5f;
                float arch = Phase switch {
                    2 => .55f + .35f * sweep,
                    3 => -.33f + MathF.Round(beat * 2) * .14f,
                    4 => t * .63f + offset * .93f,
                    5 => -.48f + .27f * MathF.Sin(t * 4 + j),
                    _ => -.42f + .17f * sweep
                };
                float angle = torsion + side * (MathHelper.Lerp(1.35f, arch + offset * .38f, spread)
                    + liftSpeed * (1 + j * .6f));
                var joint = pivot + (angle + (side < 0 ? MathHelper.Pi : 0)).ToRotationVector2() * (42 + spread * 34);
                float scale = (.52f + .53f * spread) * (1 - Math.Abs(offset) * .14f);
                if (Phase == 3) joint.X += 30 * side * beat;
                var tip = joint + new Vector2(side * 188, -23).RotatedBy(angle) * scale;
                Shine(batch, tip, new(190, 36), angle, color, .66f);
                if (!EclipseScene.Reduced && Math.Abs(liftSpeed) > .016f) {
                    for (int k = 1; k <= 3; ++k)
                        batch.Draw(blade, joint, null, color * (.22f / k), angle + side * k * liftSpeed,
                            new Vector2(side > 0 ? 20 : blade.Width - 20, 28), scale, flip, 0);
                }
                batch.Draw(blade, joint, null, Color.Lerp(Color.White, color, .56f), angle,
                    new Vector2(side > 0 ? 20 : blade.Width - 20, 28), scale, flip, 0);
                if (EclipseScene.Reduced) continue;
                var tint = color;
                tint.A = 0;
                batch.Draw(ring, joint, null, tint * .6f, j + side * t,
                    ring.Size() / 2, (56 + beat * 14) / ring.Width, SpriteEffects.None, 0);
                Shine(batch, tip, new(5, 65), 0, Color.White, .85f);
            }
        }
        batch.Draw(robe, center + new Vector2(0, 24), null, Color.Lerp(Color.White, color, .33f),
            tilt + sweep * .067f, new Vector2(robe.Width / 2, 12),
            new Vector2(.92f, .81f + .15f * spread), SpriteEffects.None, 0);
        if (EclipseScene.Reduced) return;
        // Orbiting sparks flow inwards through the prelude and outwards at exposure.
        int sparks = Time < 0 || Finale || Cue.Charge > 0 ? 36 : 16;
        for (int i = 0; i < sparks; ++i) {
            float u = (t * .54f + .618034f * i) % 1;
            float r = 62 + 245 * (Time < 0 || Cue.Charge > 0 ? 1 - u : u);
            float a = i * 2.4f + t * .57f + u * u;
            var point = center + a.ToRotationVector2() * new Vector2(r, r * .55f);
            Shine(batch, point, new(9 + u * 32, 4), a, color, MathF.Sin(MathHelper.Pi * u));
        }
    }
}
