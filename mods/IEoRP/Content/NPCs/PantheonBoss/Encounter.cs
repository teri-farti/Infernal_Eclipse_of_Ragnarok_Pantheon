namespace IEoRP.Content.NPCs;

public abstract class Encounter : ModNPC
{
    protected abstract int Tier { get; }
    private int Phase => (int)NPC.ai[0];
    private int Clock => (int)NPC.ai[1];
    private Vector2 Center => new(NPC.ai[2], NPC.ai[3]);
    internal (int, Rectangle, int, bool) State => (Phase,
        new Rectangle((int)Center.X - 1100, (int)Center.Y - 660, 2200, 1320), Clock, Clock < 90);
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        NPC.width = NPC.height = Tier == 0 ? 108 : 76;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.knockBackResist = 0;
        NPC.netAlways = true;
        NPC.lifeMax = Tier switch { 1 => 12000, 2 => 95000, 3 => 380000, _ => 8400000 };
        NPC.damage = Tier switch { 1 => 42, 2 => 78, 3 => 126, _ => 240 };
        NPC.defense = Tier switch { 1 => 10, 2 => 24, 3 => 46, _ => 110 };
        NPC.value = Item.buyPrice(gold: Tier == 0 ? 60 : 5);
        NPC.npcSlots = 10;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)Math.Clamp(NPC.lifeMax * .65d * balance * bossAdjustment, 100, int.MaxValue / 4);
        NPC.damage = (int)(NPC.damage * .75f);
    }

    internal void Recover()
    {
        NPC.ai[1] = 0;
        NPC.velocity = Vector2.Zero;
        if (NPC.HasValidTarget) {
            NPC.ai[2] = Main.player[NPC.target].Center.X;
            NPC.ai[3] = Main.player[NPC.target].Center.Y;
        }
        NPC.netUpdate = true;
    }

    public override bool? CanFallThroughPlatforms() => true;

    public override void AI()
    {
        NPC.TargetClosest(false);
        if (!NPC.HasValidTarget || Main.player[NPC.target].dead) {
            NPC.velocity.Y -= .5f;
            NPC.EncourageDespawn(120);
            if (Tier != 0) AnchorTelemetry.Stop();
            return;
        }
        Player target = Main.player[NPC.target];
        bool server = Main.netMode != NetmodeID.MultiplayerClient;
        if (Phase == 0) {
            if (!server) return;
            NPC.ai[0] = 1;
            Recover();
        }
        if (Tier != 0) AnchorTelemetry.Tick(NPC, Tier, Phase);
        float fraction = NPC.life / (float)NPC.lifeMax;
        int phases = Tier == 0 ? 4 : 3;
        if (server && Phase < phases && Clock >= 120 && fraction <= 1f - Phase / (float)phases) {
            NPC.ai[0]++;
            NPC.ai[1] = 0;
            NPC.netUpdate = true;
        }
        NPC.ai[1]++;
        NPC.dontTakeDamage = Clock < 90;
        NPC.damage = Clock < 90 ? 0 : NPC.defDamage;
        if (server && NPC.Distance(Center) > 2800) Recover();
        if (server && Clock % 60 == 0) NPC.netUpdate = true;
        int pattern = Tier == 0 ? Phase : (Tier + Phase - 2) % 4 + 1;
        var point = Vector2.Clamp(target.Center, Center - new Vector2(730, 300), Center + new Vector2(730, 300));
        var orbit = (Clock * .016f).ToRotationVector2();
        var goal = Clock < 90 ? Center - new Vector2(0, 320) : point + new Vector2(orbit.X * 380, -250 + orbit.Y * 110);
        int period = Tier == 0 ? 48 - Phase * 5 : 76 - Tier * 8 - Phase * 5;
        int beat = Clock % (period * 4);
        if (pattern == 3 && beat == 0 && Clock > 90) {
            NPC.velocity = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY) * (Tier == 0 ? 28 : 18);
            NPC.netUpdate = true;
        }
        else if (pattern != 3 || Clock < 90 || beat > 25)
            NPC.velocity = Vector2.Lerp(NPC.velocity, (goal - NPC.Center) * .065f, .12f);
        if (!server || Clock < 90) return;
        float speed = Tier == 0 ? 10 + Phase : 5 + Tier;
        float aim = NPC.AngleTo(target.Center);
        if (Clock % period == 0) {
            switch (pattern) {
                case 1:
                    for (int i = -2; i <= 2; i++) Fire(NPC.Center, aim + i * .20f, speed);
                    break;
                case 2:
                    Ring(10, Clock * .015f, speed);
                    break;
                case 3:
                    for (int i = -4; i <= 4; i++) {
                        if (i == (Clock / period % 7) - 3) continue;
                        Fire(new Vector2(point.X + i * 120, Center.Y - 620), MathHelper.PiOver2, speed);
                    }
                    break;
                case 4:
                    Ring(12, Clock * .027f, speed * .85f);
                    Fire(NPC.Center, (target.Center + target.velocity * 18 - NPC.Center).ToRotation(), speed * 1.15f);
                    break;
            }
        }
        if (Clock % 90 == 0 && !State.Item2.Contains(target.Center.ToPoint())) {
            for (int i = 0; i < 6; i++) {
                float a = i * MathHelper.TwoPi / 6;
                Fire(target.Center - a.ToRotationVector2() * 440, a, speed);
            }
        }
    }

    private void Ring(int count, float angle, float speed)
    {
        for (int i = 0; i < count; i++) Fire(NPC.Center, angle + i * MathHelper.TwoPi / count, speed);
    }

    private void Fire(Vector2 from, float angle, float speed)
    {
        Projectile.NewProjectile(NPC.GetSource_FromAI(), from, Vector2.Zero, ProjectileType<EclipseBolt>(),
            Math.Max(10, NPC.defDamage / 3), 0, Main.myPlayer, angle, speed, NPC.whoAmI + 1);
    }

    public override void OnKill()
    {
        if (Tier != 0) AnchorTelemetry.Stop();
        if (Main.netMode != NetmodeID.MultiplayerClient) PantheonProgressionSystem.Win(Tier);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color lightColor)
    {
        var tint = Phase switch { 2 => Color.Cyan, 3 => Color.OrangeRed, 4 => Color.Magenta, _ => Color.Gold };
        float size = NPC.width * .5f;
        Vector2 center = NPC.Center - screenPos;
        for (int i = 0; i < 16; i++) {
            float angle = i * MathHelper.TwoPi / 16 + Clock * .018f;
            var at = center + angle.ToRotationVector2() * (size - 6 + (NPC.dontTakeDamage ? 12 : 0));
            batch.Draw(TextureAssets.MagicPixel.Value, at, new Rectangle(0, 0, 1, 1), tint, angle,
                new Vector2(.5f), new Vector2(10, size * .39f), SpriteEffects.None, 0);
        }
        batch.Draw(TextureAssets.MagicPixel.Value, center, new Rectangle(0, 0, 1, 1), Color.White,
            MathHelper.PiOver4, new Vector2(.5f), size * .61f, SpriteEffects.None, 0);
        return false;
    }
}
