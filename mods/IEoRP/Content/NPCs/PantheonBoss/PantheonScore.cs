namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    internal Movement Cue => new(Phase, Time, Warning, Seed);
    private Vector2 mark, source;
    private int lockClock = -1;
    internal Vector2 Mark => mark;
    private bool Locked => lockClock == Clock - Cue.Delta - Warning;
    internal Vector2 Axis => (mark - source).SafeNormalize(Vector2.UnitY);
    private static Vector2 Normal(Vector2 v) => new(-v.Y, v.X);

    private void Fire(Vector2 from, Vector2 to, Form form, int delay = 0, float width = 1,
        float twist = 0, float speed = 1, int notice = 0)
    {
        Vector2 ray = to - from;
        int damage = Math.Max(10, (int)(NPC.defDamage * (Gentle ? .28f : Fierce ? .42f : .36f)));
        if (form is Form.Orbit or Form.Bolt) damage = damage * 2 / 3;
        int slot = Projectile.NewProjectile(NPC.GetSource_FromAI(), from, Vector2.Zero, ProjectileType<EclipseBolt>(),
            damage, 0, Main.myPlayer, ray.ToRotation(), ray.Length(), NPC.whoAmI + 1);
        if ((uint)slot >= Main.maxProjectiles) return;
        var p = Main.projectile[slot];
        ((EclipseBolt)p.ModProjectile).Arm(form, (notice > 0 ? notice : Warning) + delay, Tier, Phase,
            width, twist, speed);
        p.netUpdate = true;
    }

    private Vector2 Station(Movement m) => Center + new Vector2((m.Sample(3) - .5f) * 295,
        (m.Sample(4) - .5f) * 117) + (m.Attack switch {
        Strike.Lance => new Vector2(510 * m.Side, -335),
        Strike.Corona => new Vector2(108 * m.Side, -278),
        Strike.Shears => new Vector2(-380 * m.Side, -275),
        Strike.Siege => new Vector2(0, -365),
        Strike.Cage => new Vector2(0, -220),
        Strike.Detonate => new Vector2(535 * m.Side, -214),
        Strike.Ram => new Vector2(0, -288),
        _ => new Vector2(0, -372)
    });

    // Commit the aim once. A late join receives this exact pose plus the
    // individual projectile origins. No peer retargets a live warning.
    private void PantheonScore(Player target)
    {
        var m = Cue;
        if (!m.Lock) return;
        lockClock = Clock;
        mark = target.Center + Vector2.Clamp(target.velocity * 7, new(-90), new(90));
        source = Station(m);
        if (m.Attack == Strike.Ram) {
            var axis = new Vector2(m.Side, (m.Sample(5) - .5f) * .85f).SafeNormalize(Vector2.UnitX);
            source = mark - axis * 1520;
        }
        NPC.netUpdate = true;
        var d = Axis;
        switch (m.Attack) {
            case Strike.Corona:
                // Two intentional missing spokes on either side leave escape lanes.
                int count = (Gentle ? 5 : Fierce ? 9 : 7) + (int)(m.Sample(6) * 4);
                for (int i = -count; i <= count; ++i) {
                    if (Math.Abs(i) is 2 or 3) continue;
                    var ray = d.RotatedBy(i * ((1.15f + m.Sample(7) * .42f) / count));
                    Fire(source, source + ray * 1490, i < 0 ? Form.Dawn : Form.Dusk,
                        Math.Abs(i) / 2, speed: m.Speed);
                }
                break;
            case Strike.Lance:
                Fan(m, d, false);
                break;
            case Strike.Ram:
                Fire(source, mark * 2 - source, Form.Ram, width: m.Force, speed: m.Speed);
                break;
            case Strike.Shears:
                // Two counter-rotating cutting planes close on the locked cross.
                for (int i = -1; i <= 1; i += 2) {
                    float angle = (.39f + .42f * m.Sample(5)) * i;
                    var v = d.RotatedBy(angle + (m.Sample(6) - .5f) * 1.8f) * 1560;
                    Fire(mark - v, mark + v, i == 1 ? Form.LeftBlade : Form.RightBlade,
                        i == m.Side ? 0 : 4, m.Force, -angle, m.Speed);
                }
                break;
            case Strike.Siege:
                var axis = (MathHelper.Pi * m.Sample(5)).ToRotationVector2();
                int hammers = (Gentle ? 2 : 3) + (int)(m.Sample(6) * 3);
                for (int i = 0; i < hammers; ++i) {
                    var p = mark + Normal(axis) * ((i - hammers / 2) * m.Side * (244 + 58 * m.Sample(7)));
                    Fire(p - axis * 1390, p + axis * 1390, Form.Hammer, i * 4, m.Force);
                }
                break;
            case Strike.Cage:
                var pivot = Vector2.Lerp(Center, mark, .82f);
                for (int i = 0; i < 4; ++i) {
                    var n = (i * MathHelper.PiOver2 + m.Sample(5) * MathHelper.PiOver2).ToRotationVector2();
                    var mid = pivot - n * 442;
                    Fire(mid - Normal(n) * 442, mid + Normal(n) * 442, Form.Cage,
                        width: m.Force, twist: m.Side * (.18f + .54f * m.Sample(6)), speed: m.Speed);
                }
                break;
            case Strike.Detonate:
                Fire(mark, mark + Vector2.UnitX * ((Gentle ? 136 : Fierce ? 212 : 178) * m.Force), Form.Blast);
                if (!Gentle) {
                    var second = mark + d.RotatedBy(m.Sample(5) * MathHelper.TwoPi) * 442;
                    Fire(second, second + Vector2.UnitX * 138, Form.Blast, 8);
                }
                break;
            case Strike.Zenith:
                Fan(m, d, true);
                if (!Gentle) {
                    var v = Normal(d).RotatedBy((m.Sample(6) - .5f) * .7f) * 1460;
                    Fire(mark - v, mark + v, Form.Slash, 7, m.Force);
                }
                break;
        }
    }

    private void Fan(Movement m, Vector2 aim, bool sun)
    {
        int rays = 1 + (int)(m.Sample(5) * (Gentle ? 2 : Fierce ? 5 : 4));
        float separation = .48f + .24f * m.Sample(8);
        float arc = (.24f + .32f * m.Sample(9)) * m.Side;
        int stagger = 2 + (int)(3 * m.Sample(10));
        for (int i = 0; i < rays; ++i) {
            int spoke = ((i + 1) / 2) * (i % 2 == 0 ? 1 : -1) * m.Side;
            var ray = aim.RotatedBy(spoke * separation);
            float width = m.Force * (i == 0 ? 1 : .47f + .23f * m.Sample(i + 11));
            Fire(source, source + ray * 3100, sun && i == 0 ? Form.Sun : Form.Laser,
                i * stagger, width, arc * (i == 0 ? 1 : .58f), m.Speed * (.92f + .16f * m.Sample(i + 17)));
        }
    }

    // Interleaved curtains with a moving escape sector. Never evict another
    // mod's projectiles to fill the screen. A full ring gets skipped as a unit.
    private void LastStand()
    {
        int live = 0, total = 0;
        foreach (var shot in Main.ActiveProjectiles) {
            total++;
            if (shot.ModProjectile is EclipseBolt && (int)shot.ai[2] == NPC.whoAmI + 1) live++;
        }
        float rage = Math.Min(1, Clock / (float)Survival);
        int count = (Gentle ? 12 : Fierce ? 19 : 16) + (int)(rage * 7) + (int)(Concert.Roll(Seed, Clock, 3) % 4);
        if (live + count > 196 || total + count > Main.maxProjectiles - 40) return;
        float angle = Clock * .011f + 1.4f * MathF.Sin(Clock * .006f) + (Seed % 360) * .0174533f;
        float speed = (Gentle ? 7 : Fierce ? 10 : 8.5f) + 4.2f * rage;
        float spin = MathF.Sin(Clock * .007f) * .007f;
        var origin = NPC.Center;
        if (Vector2.DistanceSquared(origin, Center) > 760 * 760) origin = Center - Vector2.UnitY * 260;
        for (int i = 2; i < count - 1; ++i) {
            var dir = (angle + i * MathHelper.TwoPi / count).ToRotationVector2();
            Fire(origin, origin + dir * (speed * (i % 2 == 0 ? .84f : 1)), Form.Orbit,
                twist: spin, notice: Gentle ? 26 : 18);
        }
    }

    private void Stage()
    {
        var m = Cue;
        var home = Center + new Vector2(0, -187);
        var destination = Station(m);
        bool jump = false;
        switch (m.State) {
            case Act.Intro:
                float descent = MathHelper.SmoothStep(0, 1, Clock / (Prelude * .49f));
                destination = home - Vector2.UnitY * (182 * (1 - descent) + 23 * MathF.Sin(Clock * .038f));
                break;
            case Act.PhaseTransition:
                float t = Math.Clamp(Clock / (float)Prelude, 0, 1);
                destination = home - Vector2.UnitY * (280 * (1 - MathHelper.SmoothStep(0, 1, t)));
                break;
            case Act.Telegraph:
            case Act.Execute:
                if (Locked) {
                    destination = source;
                    if (m.Attack == Strike.Ram) {
                        destination = Vector2.Lerp(source, mark * 2 - source, EclipseBolt.Travel(m.Delta, m.Speed));
                        jump = true;
                    }
                    else if (m.State == Act.Execute)
                        destination -= Axis * (46 * m.Recoil * m.Recoil);
                }
                break;
            case Act.Recovery:
                destination = home + new Vector2(0, 16 * MathF.Sin(Time * .061f));
                break;
        }
        if (Finale && !jump) {
            float fatigue = Math.Min(1, Clock / (float)Survival);
            destination += new Vector2(63 * MathF.Sin(Clock * .043f),
                84 * fatigue + 38 * MathF.Sin(Clock * .069f)) * (1 - m.Charge - m.Recoil);
        }
        // A rift swallows the ram at the far edge. Never fly back through the
        // player outside the damage interval.
        if (jump || NPC.Distance(destination) > 1230) {
            NPC.Center = destination;
            NPC.velocity = Vector2.Zero;
        }
        else NPC.velocity = Vector2.Clamp((destination - NPC.Center) * .19f, new(-52), new(52));
    }
}
