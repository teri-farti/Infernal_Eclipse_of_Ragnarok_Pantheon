namespace IEoRP.Content.NPCs;

internal enum Form : byte { Bolt, Orbit, Portal, Wall, Laser, Slash }

public sealed class EclipseBolt : ModProjectile
{
    internal Form Shape;
    internal int Trial;
    private int phase;
    internal int Warning = 42;
    internal Vector2 Origin;
    private bool announced;
    private const int Lifetime = 260;
    internal int Age => Lifetime - Projectile.timeLeft - Warning;
    internal bool Beam => Shape >= Form.Wall;
    internal int Duration => Shape switch { Form.Wall => 40, Form.Slash => 12, Form.Laser => 18, _ => 174 };
    internal float Width => Shape switch { Form.Wall => 16, Form.Slash => 25, Form.Laser => 38, _ => 14 };
    internal Vector2 Direction => Projectile.ai[0].ToRotationVector2();
    internal Vector2 Tip => Origin + Direction * Projectile.ai[1];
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
        Warning = warning;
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
        if (Shape == Form.Orbit) dir = dir.RotatedBy(.009f * Math.Min(tick, 100));
        if (Shape == Form.Portal && tick >= Warp)
            return Origin + dir * (speed * tick + 226);
        return Origin + dir * (speed * tick);
    }

    public override bool? CanDamage() => Age < 0 || Age >= Duration ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Beam) return null;
        float distance = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Origin, Tip, Width, ref distance);
    }

    public override void AI()
    {
        int owner = (int)Projectile.ai[2] - 1;
        if ((uint)owner >= Main.maxNPCs || Main.npc[owner] is not { active: true, ModNPC: Encounter fight }
            || fight.Phase != phase || fight.Trial != Trial || Age >= Duration) {
            if (Main.netMode != NetmodeID.MultiplayerClient || Age >= Duration) Projectile.Kill();
            return;
        }
        if (!Main.dedServ && !announced && Age < 0) {
            announced = true;
            fight.WarnVolley(Shape);
        }
        if (!Main.dedServ && announced && (Age == 0 || Shape == Form.Portal && Age == Warp))
            fight.ReleaseVolley(Shape, Age == Warp);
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
