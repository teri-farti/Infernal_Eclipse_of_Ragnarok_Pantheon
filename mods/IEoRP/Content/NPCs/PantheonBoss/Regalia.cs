namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    private float lift, torsion, rotation, spinSpeed;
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
        lift = MathHelper.Lerp(lift, goal, .18f);
        float lean = Math.Clamp(-NPC.velocity.X * .004f, -.16f, .16f) - Axis.X * m.Recoil * .31f;
        lean -= Damage * (.26f + .09f * MathF.Sin(Clock * .23f));
        torsion = MathHelper.Lerp(torsion, lean, .25f);
        spinSpeed += (.013f + .29f * m.Charge * m.Charge + .05f * m.BeatPulse - spinSpeed) * .21f;
        rotation = (rotation + spinSpeed) % MathHelper.TwoPi;
        wake ??= new Vector2[8];
        if (samples > 0 && Vector2.DistanceSquared(wake[0], NPC.Center) > 400 * 400) samples = 0;
        samples = Math.Min(wake.Length, samples + 1);
        for (int i = samples - 1; i > 0; --i) wake[i] = wake[i - 1];
        wake[0] = NPC.Center;
    }

    private void Unseal(SpriteBatch batch, Vector2 center, float t)
    {
        float collapse = MathHelper.SmoothStep(0, 1, t / .4f);
        float split = MathHelper.SmoothStep(0, 1, (t - .35f) * 5);
        float fade = 1 - MathHelper.SmoothStep(0, 1, (t - .48f) * 4);
        if (fade <= 0) return;
        var ring = EclipseScene.Ring.Value;
        var shard = EclipseScene.Pinion.Value;
        float flare = Math.Max(0, 1 - Math.Abs(t - .4f) * 10);
        for (int side = -1; side <= 1; side += 2) {
            var origin = center + Vector2.UnitX * side * split * 348;
            float diameter = 360 - collapse * 272 + split * 356;
            batch.Draw(ring, origin, null, Glow * fade, side * collapse * 3.8f,
                ring.Size() / 2, diameter / ring.Width, SpriteEffects.None, 0);
            for (int j = 0; j < 5; j++) {
                float angle = side * (collapse * 1.5f + j * 1.256637f);
                var at = origin + angle.ToRotationVector2() * (diameter * .49f + split * 87);
                batch.Draw(shard, at, null, Color.White * fade, angle + MathHelper.PiOver2,
                    shard.Size() / 2, .38f, SpriteEffects.None, 0);
            }
        }
        Shine(batch, center, new(44 + split * 330, 830 * collapse), 0, Glow, fade);
        Shine(batch, center, new(1210 * flare, 28), 0, Color.White, flare);
        var eye = EclipseScene.Eye.Value;
        batch.Draw(eye, center, null, Color.White * fade, 0, eye.Size() / 2,
            new Vector2(1.7f, .07f + 1.54f * collapse), SpriteEffects.None, 0);
    }

    private void Fractures(SpriteBatch batch, Vector2 center, float wear)
    {
        var pixel = TextureAssets.MagicPixel.Value;
        var ember = new Color(255, 91, 29);
        for (int i = 0; i < 7; ++i) {
            float angle = i * 2.4f + torsion;
            Vector2 start = center + angle.ToRotationVector2() * 32;
            for (int j = 0; j < 4; ++j) {
                float a = angle + ((j + i) % 2 == 0 ? .66f : -.58f);
                var ray = a.ToRotationVector2() * 10;
                batch.Draw(pixel, start, new Rectangle(0, 0, 1, 1), Color.Black * wear, a,
                    new Vector2(0, .5f), new Vector2(11, 5), SpriteEffects.None, 0);
                batch.Draw(pixel, start, new Rectangle(0, 0, 1, 1), ember * wear, a,
                    new Vector2(0, .5f), new Vector2(10, 2), SpriteEffects.None, 0);
                start += ray;
            }
            Shine(batch, start, new Vector2(35, 18), angle, ember, wear);
        }
        if (EclipseScene.Reduced) return;
        for (int j = 0; j < 30; j++) {
            float u = (Clock * .013f + j * .618f) % 1;
            float x = 33 + (j * 73 % 183) + 32 * u;
            Vector2 at = center + new Vector2((j % 2 == 0 ? x : -x), 14 + u * u * 227);
            Shine(batch, at, new(7, 8 + u * 19), .25f, ember, (1 - u) * wear);
            if (j % 4 == 0) {
                var piece = EclipseScene.Vane.Value;
                batch.Draw(piece, at, null, Color.OrangeRed * (wear * (1 - u)), j + u * 6,
                    piece.Size() / 2, .21f, SpriteEffects.None, 0);
            }
        }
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
            if (Finale && i % 3 != 0) continue;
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
