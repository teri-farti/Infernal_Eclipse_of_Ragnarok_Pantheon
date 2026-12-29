namespace IEoRP.Content.NPCs;

internal enum Form : byte { Bolt, Orbit, Portal, Wall, Laser, Slash, Ram, LeftBlade, RightBlade, Hammer, HammerTwo, HammerThree, Cage, Blast, Sun, Dawn, Dusk }

public sealed class EclipseBolt : ModProjectile
{
    internal Form Shape;
    internal int Trial;
    private int phase;
    internal int Warning = 42;
    internal Vector2 Origin;
    private const int Lifetime = 260;
    internal int Age => Lifetime - Projectile.timeLeft - Warning;
    internal bool Beam => Shape >= Form.Wall;
    internal int Duration => Shape switch {
        Form.Dawn or Form.Dusk => 25,
        Form.Wall => 40, Form.Slash => 12, Form.Hammer or Form.HammerTwo or Form.HammerThree => 10,
        Form.Ram or Form.Cage or Form.LeftBlade or Form.RightBlade or Form.Sun => 19,
        Form.Blast => 14, Form.Laser => 18, _ => 174
    };
    internal Vector2 Direction => Projectile.ai[0].ToRotationVector2();
    internal float Span => Projectile.ai[1];
    internal float Radius => Span * (.72f + .28f * Math.Clamp((Age - Concert.Stop) / 5f, 0, 1));
    internal static float Travel(int age) => Math.Clamp((age - Concert.Stop) / 15f, 0, 1);
    internal float Width {
        get {
            float baseWidth = Shape switch {
                Form.Dawn or Form.Dusk => 23,
            Form.Wall => 16, Form.Slash => 52, Form.Laser => 94, Form.Sun => 154, Form.Ram => 122,
                Form.Cage => 40, Form.LeftBlade or Form.RightBlade => 59,
                Form.Hammer or Form.HammerTwo or Form.HammerThree => 132, _ => 14
            };
            if (Age < 0 || !Beam) return baseWidth;
            float punch = Math.Max(0, Age - Concert.Stop);
            return baseWidth * (.85f + .15f * MathF.Cos(punch * .64f));
        }
    }

    // Both endpoints are evaluated for telegraph, live art and collision.
    internal void Segment(int age, out Vector2 a, out Vector2 b)
    {
        float t = Travel(age);
        var d = Direction;
        var mid = Origin + d * (.5f * Span);
        if (Shape is Form.Sun or Form.Laser) {
            // Acceleration is locked at telegraph time. The bright moving fringe
            // extends beyond this swept volume and never causes extra damage.
            float angle = (Shape == Form.Sun ? -.38f : .32f) * (t * t - .35f);
            a = Origin;
            b = a + d.RotatedBy(angle) * Span;
            return;
        }
        if (Shape is Form.Dawn or Form.Dusk) {
            a = At(age - 1);
            b = At(age);
            if (a == b) b += d;
            return;
        }
        if (Shape == Form.Ram) {
            a = Origin + d * (Span * Travel(age - 1));
            b = Origin + d * (Span * t + 1);
            return;
        }
        if (Shape == Form.Cage) {
            float offset = MathHelper.SmoothStep(0, 280, t);
            mid += new Vector2(d.Y, -d.X) * offset;
            d *= 1 - offset / 442;
        }
        if (Shape is Form.LeftBlade or Form.RightBlade)
            d = d.RotatedBy((Shape == Form.LeftBlade ? -1 : 1) * .58f * t);
        a = mid - d * (.5f * Span);
        b = mid + d * (.5f * Span);
    }
    internal Vector2 Tip => Origin + Direction * Span;
    internal const int Warp = 22;
    public override string Texture => "IEoRP/Assets/Boss/EclipseBolt";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.timeLeft = Lifetime;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.aiStyle = -1;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    internal void Arm(Form form, int warning, int trial, int stage)
    {
        Origin = Projectile.Center;
        Shape = form;
        Warning = warning + (form == Form.HammerThree ? 8 : form == Form.HammerTwo ? 4 : 0);
        Trial = trial;
        phase = stage;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((ushort)Projectile.timeLeft);
        writer.Write((byte)Shape);
        writer.Write((byte)Warning);
        writer.Write((byte)Trial);
        writer.Write((byte)phase);
        writer.Write(Origin.X);
        writer.Write(Origin.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Projectile.timeLeft = reader.ReadUInt16();
        Shape = (Form)reader.ReadByte();
        Warning = reader.ReadByte();
        Trial = reader.ReadByte();
        phase = reader.ReadByte();
        Origin = new(reader.ReadSingle(), reader.ReadSingle());
    }

    // One parametric path drives both the forecast and the live hitbox, even after a late join.
    internal Vector2 At(int tick)
    {
        Vector2 dir = Direction;
        float speed = Projectile.ai[1];
        if (Shape is Form.Dawn or Form.Dusk) {
            float t = Math.Clamp((tick - Concert.Stop) / 21f, 0, 1);
            float bow = (Shape == Form.Dawn ? -1 : 1) * .17f * (1 - t);
            return Origin + dir.RotatedBy(bow) * (speed * t);
        }
        if (Shape == Form.Orbit) dir = dir.RotatedBy(.009f * Math.Min(tick, 100));
        if (Shape == Form.Portal && tick >= Warp)
            return Origin + dir * (speed * tick + 226);
        return Origin + dir * (speed * tick);
    }

    public override bool? CanDamage() => Age < 0 || Age >= Duration ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Beam) return null;
        if (Shape == Form.Blast) {
            float x = Math.Clamp(Origin.X, targetHitbox.Left, targetHitbox.Right);
            float y = Math.Clamp(Origin.Y, targetHitbox.Top, targetHitbox.Bottom);
            return Vector2.DistanceSquared(Origin, new Vector2(x, y)) <= Radius * Radius;
        }
        Segment(Age, out var a, out var b);
        float distance = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            a, b, Width, ref distance);
    }

    public override void AI()
    {
        int owner = (int)Projectile.ai[2] - 1;
        if ((uint)owner >= Main.maxNPCs || Main.npc[owner] is not { active: true, ModNPC: Encounter fight }
            || fight.Phase != phase || fight.Trial != Trial || Age >= Duration) {
            if (Main.netMode != NetmodeID.MultiplayerClient || Age >= Duration) Projectile.Kill();
            return;
        }
        if (Beam || Age < 0) return;
        Projectile.Center = At(Age);
        // Beyond the padded arena, retire only rays moving farther out. After tick 100
        // At() freezes the orbit angle. Portal shifts are forward along the same ray.
        if (Trial != 0 || phase < 4 || Shape == Form.Orbit && Age < 100) return;
        var offset = Projectile.Center - fight.Center;
        var travel = Projectile.Center - Origin;
        if (Math.Abs(offset.X) > 1164 && offset.X * travel.X > 0 ||
            Math.Abs(offset.Y) > 724 && offset.Y * travel.Y > 0)
            Projectile.Kill();
    }

    internal static void Guide(Vector2 center, float direction, float length, float thickness)
    {
        void Line(Color color, float height) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, center,
            new Rectangle(0, 0, 1, 1), color, direction, new Vector2(0, .5f),
            new Vector2(length, height), SpriteEffects.None, 0);
        Line(new Color(35, 7, 29), thickness + 4);
        Line(new Color(255, 91, 56), thickness + 2);
        Line(new Color(255, 245, 188), thickness);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var center = Projectile.Center - Main.screenPosition;
        if (EclipseScene.Current == null && (Beam || Age < 0))
            Guide(center, Projectile.ai[0], Beam ? Projectile.ai[1] : Projectile.ai[1] * 66,
                Beam && Age >= 0 ? Width : 1);
        if (Beam) return false;
        var tex = TextureAssets.Projectile[Type].Value;
        Main.spriteBatch.Draw(tex, center, null, Color.White, Projectile.ai[0], tex.Size() / 2, 1, SpriteEffects.None, 0);
        return false;
    }
}
