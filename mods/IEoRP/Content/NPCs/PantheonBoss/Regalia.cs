namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    // One rigid root, three independent wing joints and a trailing mantle.
    // Use encounter time rather than frame counts for pause, replay and late joins.
    private void Procession(SpriteBatch batch, Vector2 center, float spread, float beat)
    {
        float t = Clock / 60f;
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
                float angle = side * MathHelper.Lerp(1.35f, arch + offset * .38f, spread);
                var joint = pivot + (angle + (side < 0 ? MathHelper.Pi : 0)).ToRotationVector2() * (42 + spread * 34);
                float scale = (.52f + .53f * spread) * (1 - Math.Abs(offset) * .14f);
                if (Phase == 3) joint.X += 30 * side * beat;
                var tip = joint + new Vector2(side * 188, -23).RotatedBy(angle) * scale;
                Shine(batch, tip, new(190, 36), angle, color, .66f);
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
        int sparks = Time < 0 || Finale ? 36 : 16;
        for (int i = 0; i < sparks; ++i) {
            float u = (t * .54f + .618034f * i) % 1;
            float r = 62 + 245 * (Time < 0 ? 1 - u : u);
            float a = i * 2.4f + t * .57f + u * u;
            var point = center + a.ToRotationVector2() * new Vector2(r, r * .55f);
            Shine(batch, point, new(9 + u * 32, 4), a, color, MathF.Sin(MathHelper.Pi * u));
        }
    }
}
