namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    private void Fire(Vector2 from, float angle, float speed, Form form = Form.Bolt, int delay = 0)
    {
        int damage = Math.Max(10, (int)(NPC.defDamage * (Gentle ? .28f : Fierce ? .42f : .36f)));
        int slot = Projectile.NewProjectile(NPC.GetSource_FromAI(), from, Vector2.Zero, ProjectileType<EclipseBolt>(),
            damage, 0, Main.myPlayer, angle, speed, NPC.whoAmI + 1);
        if ((uint)slot >= Main.maxProjectiles) return;
        var p = Main.projectile[slot];
        ((EclipseBolt)p.ModProjectile).Arm(form, Warning + delay, Tier, Phase);
        p.netUpdate = true;
    }

    private Vector2 Lead(Player p) => p.Center + Vector2.Clamp(p.velocity * 14, new(-180), new(180));

    private void Fan(Vector2 from, Vector2 to, int half, float step, float speed, Form form = Form.Bolt)
    {
        float aim = (to - from).ToRotation();
        if (Gentle && half > 1) half--;
        for (int i = -half; i <= half; i++)
            Fire(from, aim + i * step, speed * (Gentle ? .85f : 1), form);
    }

    private void Ring(Vector2 from, int count, float turn, float speed, Form form = Form.Bolt)
    {
        if (Gentle) count = Math.Max(4, count * 3 / 4);
        for (int i = 0; i < count; i++)
            Fire(from, turn + MathHelper.TwoPi * i / count, speed * (Gentle ? .85f : 1), form);
    }

    private void Beam(Vector2 point, float angle, Form kind = Form.Laser, int delay = 0)
    {
        Fire(point - angle.ToRotationVector2() * 1340, angle, 2680, kind, delay);
    }

    private void DashPair(Player player, int sign)
    {
        var aim = (Lead(player) - NPC.Center).SafeNormalize(Vector2.UnitY);
        dash = aim * (Gentle ? 36 : 45);
        dashAt = Clock + Warning;
        NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;
        Fire(NPC.Center, aim.ToRotation(), 1290, Form.Slash);
        Beam(player.Center, aim.ToRotation() + sign * .83f, Form.Slash, 18);
    }

    internal Vector2 Satellite(int index)
    {
        float angle = Time * (Phase == 2 ? -.014f : .021f) + index * MathHelper.TwoPi / 3;
        return Center + angle.ToRotationVector2() * new Vector2(692, 410);
    }

    // Every wall has an explicit two-cell gate. Its position advances one cell per measure.
    private void Lattice(int bar, bool vertical, int count, float gap)
    {
        int step = bar % (2 * (count - 2));
        int gate = Math.Min(step, 2 * (count - 2) - step);
        for (int i = 0; i < count; i++) {
            if (i == gate || i == gate + 1) continue;
            float offset = (i - (count - 1) * .5f) * gap;
            Beam(Center + (vertical ? new Vector2(offset, 0) : new Vector2(0, offset)),
                vertical ? MathHelper.PiOver2 : 0, Form.Wall);
        }
    }

    private void PantheonScore(Player target)
    {
        int t = Time;
        switch (Phase) {
            case 1: // Two beats per attack at 160 BPM, with a delayed counter-cut.
                int beat = t % 225;
                if (beat is 0 or 45 or 180) Fan(NPC.Center, Lead(target), 4, .14f, 16);
                if (beat == 90) DashPair(target, t / 225 % 2 == 0 ? 1 : -1);
                if (beat == 135) Ring(Center, 14, t * .007f, 11, Form.Orbit);
                if (Fierce && beat == 30) Fan(Center, target.Center, 2, .38f, 13);
                break;
            case 2: // Alternate 21 and 22 ticks for the traveling gate and shard replies.
                int bar = t / 86;
                int offset = t % 86;
                if (offset == 0) Lattice(bar, bar % 2 == 0, 9, 144);
                if (offset is 21 or 43 || offset == 64 && (Fierce || bar % 2 == 1)) {
                    var shard = Satellite((bar + offset / 21) % 3);
                    Fan(shard, target.Center, 2, .21f, 15);
                }
                if (offset == 64 && bar % 2 == 0) Ring(NPC.Center, 12, bar * .29f, 12);
                break;
            case 3: // 180 BPM. Orthogonal locks are staggered by half a beat.
                if (t % 80 == 0) {
                    float axis = (t / 80 % 4) * MathHelper.PiOver4;
                    Beam(target.Center, axis);
                    Beam(target.Center, axis + MathHelper.PiOver2, Form.Laser, 10);
                    if (Fierce) Beam(Lead(target), axis + .42f, Form.Laser, 25);
                }
                if (t % 80 == 20) Fan(Satellite(t / 80 % 3), Lead(target), 3, .18f, 18, Form.Portal);
                if (t % 80 == 40) Ring(NPC.Center, 7, t * .009f, 12, Form.Orbit);
                if (t % 80 == 60) Fan(Satellite((t / 80 + 1) % 3), target.Center, 3, .26f, 15);
                break;
            case 4: // 180 BPM. The two arms interleave and reverse every four measures.
                // Queue the cut first so it has priority over simultaneous ring cues.
                if (t % 120 == 60) Beam(Lead(target), t * .005f, Form.Slash);
                if (t % 20 == 0) {
                    float turn = (16 - Math.Abs(16 - t / 20 % 32)) * .24f;
                    Ring(Center, 8, turn, 13);
                    if (t % 40 == 0) Ring(NPC.Center, 7, -turn, 14, Form.Orbit);
                }
                if (Fierce && t % 80 == 40) Fan(Satellite(0), target.Center, 2, .17f, 15);
                break;
            case 5:
                // Increase the cadence with smaller rings and stop spawning before the nova.
                t--; // No prelude here. The first AI update already has Clock == 1.
                if (t > Survival - 120) break;
                if (t < 360 && t % 120 == 0) Lattice(t / 120, t % 240 == 0, 8, 151);
                if (t >= 360 && t % 90 == 0) Beam(target.Center, t * .006f, Form.Slash);
                if (t >= 720 && t % 60 == 30)
                    Fan(NPC.Center, Lead(target), Fierce ? 4 : 2, .32f, 16, Form.Portal);
                int interval = t < 360 ? 30 : t < 720 ? 24 : 20;
                if (t == 1080) Ring(Center, 24, .12f, 18);
                else if (t % interval == 0) Ring(Center, 9, t * .006f, 12 + t / 300);
                break;
        }
    }
}
