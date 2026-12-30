namespace IEoRP.Content.Items;

public abstract class KeeperShot : ModProjectile
{
    public override string Texture => "IEoRP/Assets/Projectiles/" + Name;
    protected virtual Color Glow => new(255, 158, 53);
    protected virtual string? Dependency => null;
    public sealed override bool IsLoadingEnabled(Mod mod) => Dependency == null || ModLoader.HasMod(Dependency);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    protected void Configure(DamageClass damageClass, int size, int hits, int lifetime)
    {
        Projectile.width = Projectile.height = size;
        Projectile.DamageType = damageClass;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = hits;
        Projectile.timeLeft = lifetime;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Light();
    }

    protected void Light()
    {
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, Glow.ToVector3() * .48f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Vector2 origin = tex.Size() * .5f;
        Vector2 at = Projectile.Center - Main.screenPosition;
        Color glow = Glow with { A = 0 };
        for (int i = Projectile.oldPos.Length - 1; i > 0; i--) {
            if (Projectile.oldPos[i] == Vector2.Zero) continue;
            float t = 1 - i / (float)Projectile.oldPos.Length;
            Main.EntitySpriteDraw(tex, at + Projectile.oldPos[i] - Projectile.position, null,
                glow * (.48f * t * t), Projectile.rotation, origin, (.6f + .4f * t) * Projectile.scale, 0);
        }
        Main.EntitySpriteDraw(tex, at, null, glow * .32f, Projectile.rotation, origin, Projectile.scale * 1.18f, 0);
        Main.EntitySpriteDraw(tex, at, null, Color.White, Projectile.rotation, origin, Projectile.scale, 0);
        return false;
    }
}

public sealed class DaybreakArc : KeeperShot
{
    public override void SetDefaults()
    {
        Configure(DamageClass.Melee, 60, -1, 24);
        Projectile.tileCollide = false;
        Projectile.localNPCHitCooldown = 9;
    }
    public override void AI()
    {
        Projectile.velocity *= .955f;
        Projectile.scale = .7f + .55f * MathF.Sin(Projectile.timeLeft * MathHelper.Pi / 24);
        base.AI();
    }
}

public sealed class ZenithArrow : KeeperShot
{
    protected override Color Glow => Projectile.ai[0] == 0 ? base.Glow : Color.Cyan;
    public override void SetDefaults()
    {
        Configure(DamageClass.Ranged, 12, 3, 80);
        Projectile.arrow = true;
        Projectile.extraUpdates = 1;
    }
    public override void AI()
    {
        if (Projectile.timeLeft == 62) Projectile.velocity *= 1.35f;
        base.AI();
    }
}

public sealed class ReturningCorona : KeeperShot
{
    public override void SetDefaults()
    {
        Configure(DamageClass.Throwing, 42, -1, 105);
        Projectile.localNPCHitCooldown = 11;
    }
    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.ai[0] = 19;
        Projectile.netUpdate = true;
        return false;
    }
    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead) { Projectile.Kill(); return; }
        if (++Projectile.ai[0] >= 19) {
            Projectile.tileCollide = false;
            Vector2 delta = owner.Center - Projectile.Center;
            if (delta.LengthSquared() < 36 * 36) { Projectile.Kill(); return; }
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, delta.SafeNormalize(Vector2.Zero) * 32, .25f);
        }
        Projectile.rotation += .44f * Projectile.direction;
        Light();
    }
}

public sealed class ShadowQuill : KeeperShot
{
    protected override string Dependency => "CalamityMod";
    protected override Color Glow => new(225, 76, 254);
    public override void SetDefaults() => Configure(Find<DamageClass>("CalamityMod/RogueDamageClass"), 18, 3, 72);
    public override void AI()
    {
        if (Projectile.ai[0] != 0 && Projectile.timeLeft < 64) {
            int target = Projectile.FindTargetWithLineOfSight(500);
            if (target >= 0)
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, Projectile.DirectionTo(Main.npc[target].Center) * 25, .16f);
        }
        base.AI();
    }
}

public sealed class Overtone : KeeperShot
{
    protected override string Dependency => "ThoriumMod";
    protected override Color Glow => new(245, 116, 188);
    public override void SetDefaults() => Configure(Find<DamageClass>("ThoriumMod/BardDamage"), 32, -1, 46);
    public override void AI()
    {
        Projectile.scale = 1f + (46 - Projectile.timeLeft) * .065f;
        int size = (int)(32 * Projectile.scale);
        Projectile.Resize(size, size);
        if (!Main.dedServ && Projectile.localAI[0]++ == 0) {
            Player bard = Main.player[Projectile.owner], ally = Main.LocalPlayer;
            if (ally.active && !ally.dead && ally.Distance(bard.Center) <= 600 &&
                (ally == bard || !ally.hostile && !bard.hostile || ally.team != 0 && ally.team == bard.team))
                ally.AddBuff(BuffType<ZenithChord>(), 240);
        }
        base.AI();
    }
}

public sealed class ZenithChord : ModBuff
{
    public override string Texture => "IEoRP/Assets/Buffs/ZenithChord";
    public override void Update(Player player, ref int buffIndex) => player.GetDamage(DamageClass.Generic) += .08f;
}

public sealed class GraceRay : KeeperShot
{
    protected override string Dependency => "ThoriumMod";
    protected override Color Glow => new(113, 255, 203);
    public override void SetDefaults() => Configure(Find<DamageClass>("ThoriumMod/HealerDamage"), 20, 2, 70);
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner != Main.myPlayer || target.friendly || target.lifeMax <= 5 || target.type == NPCID.TargetDummy ||
            Projectile.localAI[0] != 0 || damageDone <= 0) return;
        Player healer = Main.player[Projectile.owner];
        if (healer.lifeSteal < 5 || healer.moonLeech) return;
        Player? recipient = null;
        int missing = 0;
        foreach (var ally in Main.ActivePlayers) {
            if (ally.dead || ally.moonLeech || ally.Distance(healer.Center) > 700 ||
                (ally.hostile || healer.hostile) && (ally.team == 0 || ally.team != healer.team)) continue;
            int lost = ally.statLifeMax2 - ally.statLife;
            if (lost <= missing) continue;
            recipient = ally;
            missing = lost;
        }
        if (recipient == null) return;
        Projectile.localAI[0] = 1;
        int heal = Math.Min(5, missing);
        healer.lifeSteal -= heal;
        Projectile.NewProjectile(Projectile.GetSource_OnHit(target), Projectile.Center, Vector2.Zero,
            ProjectileID.SpiritHeal, 0, 0, Projectile.owner, recipient.whoAmI, heal);
    }
}

public sealed class SigilSpear : KeeperShot
{
    protected override string Dependency => "Redemption";
    protected override Color Glow => new(158, 124, 255);
    public override void SetDefaults()
    {
        Configure(Find<DamageClass>("Redemption/RitualistClass"), 20, 3, 45);
        Projectile.tileCollide = false;
    }
    public override bool ShouldUpdatePosition() => Projectile.ai[0] <= 0;
    public override bool? CanDamage() => Projectile.ai[0] > 0 ? false : null;
    public override void AI()
    {
        if (Projectile.ai[0] > 0) Projectile.ai[0]--;
        Projectile.scale = 1f - Projectile.ai[0] * .023f;
        base.AI();
    }
}

public sealed class VoidCollapse : KeeperShot
{
    protected override string Dependency => "SOTS";
    protected override Color Glow => new(138, 82, 239);
    public override void SetDefaults()
    {
        Configure(Find<DamageClass>("SOTS/VoidMagic"), 28, -1, 90);
        Projectile.localNPCHitCooldown = 8;
    }
    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.ai[0] = 0;
        Projectile.netUpdate = true;
        return false;
    }
    public override void AI()
    {
        if (Projectile.ai[0]-- <= 0) {
            Projectile.tileCollide = false;
            Projectile.velocity = Vector2.Zero;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 23);
            Projectile.scale = .75f + MathF.Sin(Projectile.timeLeft * MathHelper.Pi / 24) * 3.2f;
            int size = (int)(28 * Projectile.scale);
            Projectile.Resize(size, size);
        }
        Projectile.rotation += .21f;
        Light();
    }
}
