namespace IEoRP.Content.NPCs;

public sealed class EclipseBolt : ModProjectile
{
    private const int Lifetime = 220;
    private const int Warning = 35;
    private bool announced;
    public override string Texture => "IEoRP/Assets/Boss/EclipseBolt";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1960;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.timeLeft = Lifetime;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.aiStyle = -1;
    }

    public override void SendExtraAI(BinaryWriter writer) => writer.Write((ushort)Projectile.timeLeft);
    public override void ReceiveExtraAI(BinaryReader reader) => Projectile.timeLeft = reader.ReadUInt16();
    public override bool? CanDamage() => Projectile.timeLeft > Lifetime - Warning ? false : null;

    public override void AI()
    {
        int owner = (int)Projectile.ai[2] - 1;
        if (Main.netMode != NetmodeID.MultiplayerClient && ((uint)owner >= Main.maxNPCs ||
            !Main.npc[owner].active || Main.npc[owner].ModNPC is not Encounter)) { Projectile.Kill(); return; }
        if (!Main.dedServ && !announced && Projectile.timeLeft > Lifetime - Warning &&
            (uint)owner < Main.maxNPCs && Main.npc[owner] is { active: true, ModNPC: Encounter encounter }) {
            announced = true;
            encounter.WarnVolley();
        }
        if (Projectile.timeLeft <= Lifetime - Warning)
            Projectile.velocity = Projectile.ai[0].ToRotationVector2() * Projectile.ai[1];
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
        if (CanDamage() == false)
            Guide(center, Projectile.ai[0], Math.Min(1900, Projectile.ai[1] * (Lifetime - Warning)),
                1 + (Lifetime - Projectile.timeLeft) / (float)Warning);
        var tex = TextureAssets.Projectile[Type].Value;
        Main.spriteBatch.Draw(tex, center, null, Color.White, Projectile.ai[0], tex.Size() / 2, 1, SpriteEffects.None, 0);
        return false;
    }
}
