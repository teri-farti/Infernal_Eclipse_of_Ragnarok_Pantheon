namespace IEoRP.Content.Items;

public sealed class SolarCrescent : ModProjectile
{
    public override string Texture => "IEoRP/Assets/Boss/SolarCrescent";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 9;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 3;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 100;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Projectile.Center, .6f, .22f, .06f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var batch = Main.spriteBatch;
        var sprite = TextureAssets.Projectile[Type].Value;
        var at = Projectile.Center - Main.screenPosition;
        var origin = sprite.Size() * .5f;
        int length = Projectile.oldPos.Length;
        for (int i = length - 1; i >= 1; --i) {
            if (Projectile.oldPos[i] == Vector2.Zero) continue;
            float k = 1 - (float)i / length;
            batch.Draw(sprite, Projectile.oldPos[i] + Projectile.Size * .5f - Main.screenPosition, null,
                new Color(255, 87, 22, 0) * (k * k * .73f), Projectile.rotation, origin, .45f + k * .55f,
                SpriteEffects.None, 0);
        }
        batch.Draw(sprite, at, null, Color.White, Projectile.rotation, origin, 1, SpriteEffects.None, 0);
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server) return;
        for (int i = 0; i < 7; ++i) {
            var v = (Projectile.rotation + i * MathHelper.TwoPi / 7).ToRotationVector2();
            var mote = Dust.NewDustPerfect(Projectile.Center, DustID.Torch, v * 3, 0, default, 1.25f);
            mote.noGravity = true;
        }
    }
}
