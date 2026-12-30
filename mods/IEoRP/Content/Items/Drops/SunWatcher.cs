namespace IEoRP.Content.Items;

public sealed class WatchersPact : ModBuff
{
    public override string Texture => "IEoRP/Assets/Buffs/WatchersPact";
    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }
    public override void Update(Player player, ref int buffIndex)
    {
        if (player.ownedProjectileCounts[ProjectileType<SunWatcher>()] > 0) player.buffTime[buffIndex] = 18000;
        else player.DelBuff(buffIndex--);
    }
}

public sealed class SunWatcher : KeeperShot
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
    }

    public override void SetDefaults()
    {
        Configure(DamageClass.Summon, 30, -1, 18000);
        Projectile.minion = true;
        Projectile.minionSlots = 1;
        Projectile.tileCollide = false;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead) { Projectile.Kill(); return; }
        if (player.HasBuff(BuffType<WatchersPact>())) Projectile.timeLeft = 2;

        int order = 0;
        foreach (var other in Main.ActiveProjectiles) {
            if (other.whoAmI == Projectile.whoAmI) break;
            if (other.owner == player.whoAmI && other.type == Type) order++;
        }
        float phase = ++Projectile.ai[0] * .024f + MathHelper.TwoPi * order / Math.Max(1, player.ownedProjectileCounts[Type]);
        Vector2 anchor = player.Center + new Vector2(108 * MathF.Cos(phase), -66 + 44 * MathF.Sin(phase));
        if (Projectile.Distance(anchor) > 1600) {
            Projectile.Center = anchor;
            Projectile.velocity = Vector2.Zero;
            Projectile.netUpdate = true;
        }
        Projectile.velocity = (anchor - Projectile.Center) * .19f;
        Projectile.rotation = Math.Clamp(Projectile.velocity.X * .02f, -.3f, .3f);
        Light();

        if (player.whoAmI != Main.myPlayer || --Projectile.localAI[0] > 0) return;
        Projectile.localAI[0] = 6;
        int target = player.MinionAttackTargetNPC;
        if (!player.HasMinionAttackTargetNPC || !Main.npc[target].CanBeChasedBy(Projectile) ||
            Projectile.Distance(Main.npc[target].Center) > 1200)
            target = Projectile.FindTargetWithLineOfSight(950);
        if (target < 0) return;
        NPC npc = Main.npc[target];
        float lead = Math.Min(15, Projectile.Distance(npc.Center) / 34f);
        Vector2 aim = (npc.Center + npc.velocity * lead - Projectile.Center).SafeNormalize(Vector2.UnitY);
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, aim * 17,
            ProjectileType<WatcherLance>(), Projectile.damage, Projectile.knockBack, Projectile.owner);
        Projectile.localAI[0] = 21;
    }
}

public sealed class WatcherLance : KeeperShot
{
    protected override Color Glow => new(107, 235, 255);
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ProjectileID.Sets.MinionShot[Type] = true;
    }
    public override void SetDefaults()
    {
        Configure(DamageClass.Summon, 16, 2, 78);
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 1;
    }
}
