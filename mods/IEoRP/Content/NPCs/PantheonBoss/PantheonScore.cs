namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    internal Movement Cue => new(Phase, Time, Warning);
    private Vector2 mark, source;
    private int lockClock = -1;
    internal Vector2 Mark => mark;
    private bool Locked => lockClock == Clock - Cue.Delta - Warning;
    internal Vector2 Axis => (mark - source).SafeNormalize(Vector2.UnitY);
    private static Vector2 Normal(Vector2 v) => new(-v.Y, v.X);

    private void Fire(Vector2 from, Vector2 to, Form form)
    {
        Vector2 ray = to - from;
        int damage = Math.Max(10, (int)(NPC.defDamage * (Gentle ? .28f : Fierce ? .42f : .36f)));
        int slot = Projectile.NewProjectile(NPC.GetSource_FromAI(), from, Vector2.Zero, ProjectileType<EclipseBolt>(),
            damage, 0, Main.myPlayer, ray.ToRotation(), ray.Length(), NPC.whoAmI + 1);
        if ((uint)slot >= Main.maxProjectiles) return;
        var p = Main.projectile[slot];
        ((EclipseBolt)p.ModProjectile).Arm(form, Warning, Tier, Phase);
        p.netUpdate = true;
    }

    private Vector2 Station(Movement m) => Center + (m.Attack switch {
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
            var axis = new Vector2(m.Side, Phase > 2 ? .18f : -.09f).SafeNormalize(Vector2.UnitX);
            source = mark - axis * 1520;
        }
        NPC.netUpdate = true;
        var d = Axis;
        switch (m.Attack) {
            case Strike.Corona:
                // Two intentional missing spokes on either side leave escape lanes.
                int count = Gentle ? 6 : Fierce ? 11 : 9;
                for (int i = -count; i <= count; ++i) {
                    if (Math.Abs(i) is 2 or 3) continue;
                    var ray = d.RotatedBy(i * (1.36f / count));
                    Fire(source, source + ray * 1370, i < 0 ? Form.Dawn : Form.Dusk);
                }
                break;
            case Strike.Lance:
                Fire(source, source + d * 3100, Form.Laser);
                if (Fierce) {
                    var fork = d.RotatedBy(.53f * m.Side);
                    Fire(source, source + fork * 3100, Form.Slash);
                }
                break;
            case Strike.Ram:
                Fire(source, mark * 2 - source, Form.Ram);
                break;
            case Strike.Shears:
                // Two counter-rotating cutting planes close on the locked cross.
                for (int i = -1; i <= 1; i += 2) {
                    var v = d.RotatedBy(.58f * i) * 1560;
                    Fire(mark - v, mark + v, i == 1 ? Form.LeftBlade : Form.RightBlade);
                }
                break;
            case Strike.Siege:
                // Stagger the three foundry hammers across the runway.
                for (int i = -1; i <= 1; ++i) {
                    var p = mark + new Vector2(i * m.Side * 252, 0);
                    Fire(p - Vector2.UnitY * 1320, p + Vector2.UnitY * 1320,
                        i < 0 ? Form.Hammer : i == 0 ? Form.HammerTwo : Form.HammerThree);
                }
                break;
            case Strike.Cage:
                var pivot = Vector2.Lerp(Center, mark, .82f);
                for (int i = 0; i < 4; ++i) {
                    var n = (i * MathHelper.PiOver2 + (Phase >= 4 ? .35f : 0)).ToRotationVector2();
                    var mid = pivot - n * 442;
                    Fire(mid - Normal(n) * 442, mid + Normal(n) * 442, Form.Cage);
                }
                break;
            case Strike.Detonate:
                Fire(mark, mark + Vector2.UnitX * (Gentle ? 136 : Fierce ? 212 : 178), Form.Blast);
                if (!Gentle) {
                    var second = mark + Normal(d) * (486 * m.Side);
                    Fire(second, second + Vector2.UnitX * 138, Form.Blast);
                }
                break;
            case Strike.Zenith:
                Fire(source, source + d * 3200, Form.Sun);
                if (!Gentle) {
                    var v = Normal(d) * 1460;
                    Fire(mark - v, mark + v, Form.Slash);
                }
                break;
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
            case Act.PhaseTransition:
                float t = Math.Clamp(Clock / (float)Prelude, 0, 1);
                destination = home - Vector2.UnitY * (280 * (1 - MathHelper.SmoothStep(0, 1, t)));
                break;
            case Act.Telegraph:
            case Act.Execute:
                if (Locked) {
                    destination = source;
                    if (m.Attack == Strike.Ram) {
                        destination = Vector2.Lerp(source, mark * 2 - source, EclipseBolt.Travel(m.Delta));
                        jump = true;
                    }
                    else if (m.State == Act.Execute)
                        destination -= Axis * (46 * m.Recoil * m.Recoil);
                }
                break;
            case Act.Exposed:
            case Act.Recovery:
                destination = home + new Vector2(0, 16 * MathF.Sin(Time * .061f));
                break;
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
