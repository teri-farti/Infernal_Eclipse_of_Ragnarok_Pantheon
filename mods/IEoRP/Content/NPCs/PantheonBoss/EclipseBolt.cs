namespace IEoRP.Content.NPCs;

public sealed class EclipseBolt : ModProjectile
{
    private const int Lifetime = 220;
    private const int Warning = 35;
    public override string Texture => "Terraria/Images/MagicPixel";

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
        if (Projectile.timeLeft <= Lifetime - Warning)
            Projectile.velocity = Projectile.ai[0].ToRotationVector2() * Projectile.ai[1];
    }

    public override bool PreDraw(ref Color lightColor)
    {
        bool warning = CanDamage() == false;
        var pixel = TextureAssets.MagicPixel.Value;
        var center = Projectile.Center - Main.screenPosition;
        if (warning) Main.spriteBatch.Draw(pixel, center, new Rectangle(0, 0, 1, 1), Color.OrangeRed * .65f,
            Projectile.ai[0], new Vector2(0, .5f), new Vector2(720, 3), SpriteEffects.None, 0);
        Main.spriteBatch.Draw(pixel, center, new Rectangle(0, 0, 1, 1), warning ? Color.Gold : Color.Red,
            Projectile.ai[0], new Vector2(.5f), new Vector2(22, 16), SpriteEffects.None, 0);
        Main.spriteBatch.Draw(pixel, center, new Rectangle(0, 0, 1, 1), Color.White,
            Projectile.ai[0], new Vector2(.5f), new Vector2(12, 8), SpriteEffects.None, 0);
        return false;
    }
}
