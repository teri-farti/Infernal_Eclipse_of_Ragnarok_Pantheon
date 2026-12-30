namespace IEoRP.Content.NPCs;

public abstract partial class Encounter : ModNPC
{
    protected abstract int Tier { get; }
    internal int Trial => Tier;
    internal int Phase => (int)NPC.ai[0];
    internal int Clock => (int)NPC.ai[1];
    internal Vector2 Center => new(NPC.ai[2], NPC.ai[3]);
    internal bool Encore;
    internal int Phases => 5;
    internal int Prelude => Concert.Prelude(Phase, Encore);
    internal int Time => Clock - Prelude;
    internal const int Survival = Concert.Survival;
    internal bool Finale => Phase == 5;
    internal float Damage => Finale ? .72f + .28f * Math.Min(1, Clock / (float)Survival) :
        MathHelper.Clamp((.62f - NPC.life / (float)Math.Max(1, NPC.lifeMax)) * 1.24f, 0, .7f);
    private bool Shield => Dying || Phase == 0 || Time < 0 || Finale && Clock < Survival;
    // Keep the moving snapshot region for reconnect compatibility. It never limits travel.
    internal (int, Rectangle, int, bool) State => (Phase,
        new Rectangle((int)Center.X - 1100, (int)Center.Y - 660, 2200, 1320), Clock, Shield);
    internal float Boundary(int phase) => Concert.Gate(phase);
    private int Floor => (int)(NPC.lifeMax * Boundary(Phase));
    private sbyte difficulty;
    private bool Fierce => difficulty > 0;
    private bool Gentle => difficulty < 0;
    internal int Warning => Concert.Warning(Phase, Gentle);
    internal uint Seed { get; private set; }
    private int announcedPhase, previousClock;
    private bool collapsed;
    private byte deathClock;
    internal bool Dying => deathClock != 0;
    internal float DeathProgress => deathClock / (float)Concert.Collapse;
    internal bool Cinematic => Dying || Phase == 1 && Time < 0;

    public override string Texture => "IEoRP/Assets/Boss/" + Name;

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 108;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.knockBackResist = 0;
        NPC.netAlways = true;
        NPC.dontTakeDamage = true;
        NPC.lifeMax = 8400000;
        NPC.damage = 240;
        NPC.defense = 110;
        NPC.value = Item.buyPrice(gold: 60);
        NPC.npcSlots = 10;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)Math.Clamp(NPC.lifeMax * .65d * balance * bossAdjustment, 100, int.MaxValue / 4);
        NPC.damage = (int)(NPC.damage * .75f);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Encore);
        writer.Write(difficulty);
        writer.Write(lockClock);
        writer.Write(mark.X);
        writer.Write(mark.Y);
        writer.Write(source.X);
        writer.Write(source.Y);
        writer.Write(Seed);
        writer.Write(deathClock);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Encore = reader.ReadBoolean();
        difficulty = reader.ReadSByte();
        lockClock = reader.ReadInt32();
        mark = new(reader.ReadSingle(), reader.ReadSingle());
        source = new(reader.ReadSingle(), reader.ReadSingle());
        Seed = reader.ReadUInt32();
        deathClock = reader.ReadByte();
        NPC.dontTakeDamage = Shield;
    }

    // Only the visible blades and projectiles hurt. A wing or a reposition never deals contact damage.
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override bool? CanFallThroughPlatforms() => true;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Phase < Phases) modifiers.SetMaxDamage(Math.Max(1, NPC.life - Floor));
    }

    public override bool CheckDead()
    {
        if (Dying || Finale && !Shield) {
            if (deathClock == Concert.Collapse && Main.netMode != NetmodeID.MultiplayerClient) return true;
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            NPC.velocity = Vector2.Zero;
            if (!Dying) {
                deathClock = 1;
                ClearShots();
                // Reuse the synced attack endpoints for the last, harmless descent.
                source = NPC.Center;
                mark = Alive(NPC.target) ? Main.player[NPC.target].Center - new Vector2(0, 170) : Center;
                NPC.netUpdate = true;
            }
            return false;
        }
        NPC.life = Math.Max(1, Phase == 0 ? NPC.lifeMax : Floor);
        if (Finale) NPC.life = Math.Max(1, (int)(NPC.lifeMax * .05f));
        NPC.dontTakeDamage = true;
        NPC.netUpdate = true;
        return false;
    }

    private void ClearShots()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        foreach (var shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is EclipseBolt && (int)shot.ai[2] == NPC.whoAmI + 1) shot.Kill();
    }

    internal void Recover()
    {
        if (Dying) return;
        ClearShots();
        lockClock = -1;
        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = Shield;
        if (NPC.HasValidTarget) {
            NPC.ai[2] = Main.player[NPC.target].Center.X;
            NPC.ai[3] = Main.player[NPC.target].Center.Y;
        }
        NPC.netUpdate = true;
    }

    private static bool Alive(int slot) => (uint)slot < Main.maxPlayers &&
        Main.player[slot] is { active: true, dead: false, ghost: false };

    private bool SelectTarget()
    {
        // Rotate in stable slot order. No client-local closest-player decisions.
        for (int i = 1; i <= Main.maxPlayers; i++) {
            int next = (NPC.target + i) % Main.maxPlayers;
            if (!Alive(next)) continue;
            NPC.netUpdate |= NPC.target != next;
            NPC.target = next;
            return true;
        }
        return false;
    }

    public override void AI()
    {
        bool server = Main.netMode != NetmodeID.MultiplayerClient;
        if (Dying) {
            Collapse(server);
            return;
        }
        if (!Alive(NPC.target) && (!server || !SelectTarget())) {
            if (server) {
                ClearShots();
                NPC.velocity.Y -= .5f;
                NPC.EncourageDespawn(120);
            }
            return;
        }
        if (Phase == 0) {
            if (!server) return;
            difficulty = (string)CrossModRefs.Engine.Call("Profile") switch {
                "TrueInfernal" => 1, "RelaxedCrossmod" => -1, _ => 0
            };
            NPC.ai[0] = 1;
            Seed = (uint)Main.rand.Next();
            Recover();
        }
        if (server && Phase < Phases && Time >= 0 && NPC.life <= Floor) {
            Strike previous = Cue.Attack;
            ClearShots();
            NPC.ai[0]++;
            NPC.ai[1] = 0;
            do Seed = (uint)Main.rand.Next(); while (Cue.Attack == previous);
            lockClock = -1;
            NPC.velocity = Vector2.Zero;
            NPC.netUpdate = true;
        }
        NPC.ai[1]++;
        NPC.dontTakeDamage = Shield;
        if (server && Time > 0 && Time % 120 == 0) SelectTarget();
        Player target = Main.player[NPC.target];
        // Follow flight without moving a committed shot (source and mark are locked separately).
        // Leave the well behind while the player flies out of its local pull.
        Vector2 offset = target.Center - Center;
        float distance = offset.Length();
        float slack = Phase == 4 ? 850f : 0f;
        if (distance > slack) {
            bool warp = distance > 3000;
            Vector2 follow = offset * ((distance - slack) / distance * (warp ? 1f : .16f));
            NPC.ai[2] += follow.X;
            NPC.ai[3] += follow.Y;
            if (server && warp) NPC.netUpdate = true;
        }
        if (server && Clock % 60 == 0) NPC.netUpdate = true;
        if (!Main.dedServ) { UpdateCues(); Animate(); }
        if (Finale && Clock == Survival && server) NPC.netUpdate = true;
        if (server && Cue.Lock) PantheonScore(target);
        if (server && Finale && Concert.Volley(Clock)) LastStand();
        Stage();
        if (Phase == 4 && Time >= 0) Gravity();
    }

    private void Gravity()
    {
        // The local client owns player movement. Do not double-apply on a dedicated server.
        if (Main.netMode == NetmodeID.Server) return;
        var player = Main.LocalPlayer;
        if (!Alive(player.whoAmI)) return;
        var delta = WellCenter - player.Center;
        float range = delta.Length();
        if (range >= Horizon || range < 28 || Cue.State == Act.Recovery) return;
        float pull = (.09f + .23f * GravityPulse) * (1.45f - .8f * range / Horizon);
        var inward = delta / range;
        player.velocity += Normal(inward) * (.055f * GravityPulse * (Gentle ? .5f : 1));
        if (pull > 0 && Vector2.Dot(player.velocity, inward) < 7)
            player.velocity += inward * pull * (Gentle ? .65f : 1);
    }

    // The disk breathes on a six-beat cycle. Its size, inward impulse, sound
    // and screen-space deflection all derive from the synced encounter clock.
    internal float GravityPulse => MathF.Pow(.5f + .5f * MathF.Cos(MathHelper.TwoPi * Math.Max(0, Time) / Concert.Beat(6)), 4);
    // The quasar travels on an orbit fixed to the shared phase clock. The
    // pull, lensing and particle paths share this moving origin.
    internal Vector2 WellCenter {
        get {
            if (Phase != 4) return Center;
            float u = Math.Max(0, Time) * MathHelper.TwoPi / Concert.Beat(16);
            return Center + new Vector2(183 * MathF.Sin(u), 77 * MathF.Sin(2 * u));
        }
    }
    internal float Implosion => MathHelper.SmoothStep(0, 1, (Clock - 16) / 33f);
    internal float DiskRadius => (128 + .055f * (820 - Horizon) + 21 * GravityPulse) *
        MathHelper.SmoothStep(0, 1, (Clock - 36) / 22f);
    internal float Horizon => 820 - Math.Min(540, Math.Max(0, Time) * .55f);

    private void UpdateCues()
    {
        bool nearby = PantheonAudio.Nearby(NPC, Main.LocalPlayer);
        if (announcedPhase != Phase) {
            if (nearby && (announcedPhase != 0 || Clock <= 8)) {
                EclipseScene.Impact(Phase == 1 ? 1.8f : 2.6f);
                if (Phase > 1) Main.NewText(Language.GetTextValue($"Mods.IEoRP.Score.T{Tier}P{Phase}"), Glow);
            }
            announcedPhase = Phase;
            previousClock = Clock;
        }
        if (nearby) {
            if (Phase == 1 && Clock == Prelude * 2 / 5) EclipseScene.Impact(4.5f);
            if (Cue.Impact) EclipseScene.Impact((Cue.Heavy ? 4.1f : 2.2f) * Cue.Force);
            if (BattleStream.Fallback) {
                if (Cue.Lock) PantheonAudio.Play(Cue.Attack == Strike.Ram ? PantheonAudio.Slash : PantheonAudio.Charge);
                if (Cue.Impact) PantheonAudio.Play(Cue.Attack switch {
                    Strike.Ram => PantheonAudio.Warp, Strike.Shears => PantheonAudio.Cut,
                    Strike.Zenith => PantheonAudio.Supernova, Strike.Cage => PantheonAudio.Gravity,
                    Strike.Lance => PantheonAudio.Lance, _ => PantheonAudio.Burst
                });
                if (Time == 0) PantheonAudio.Play(Phase == 1 ? PantheonAudio.Roar : PantheonAudio.Fracture);
                if (Clock == 2 && Phase == 1) PantheonAudio.Play(PantheonAudio.Awaken);
            }
            if (Finale && previousClock < Survival && Clock >= Survival) {
                EclipseScene.Impact(4f);
                Main.NewText(Language.GetTextValue("Mods.IEoRP.Score.Exposed"), Color.White);
            }
        }
        previousClock = Clock;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (!Main.dedServ && NPC.life > 0) glitch = 5;
    }

    private void Collapse(bool server)
    {
        NPC.timeLeft = Math.Max(NPC.timeLeft, 180);
        NPC.velocity = Vector2.Zero;
        NPC.Center = Vector2.Lerp(source, mark, MathHelper.SmoothStep(0, 1, deathClock / 49f))
            - new Vector2(0, 56 * MathF.Sin(Math.Min(1, deathClock / 78f) * MathHelper.Pi));
        if (!Main.dedServ) {
            if (!collapsed && deathClock < 10) Shatter();
            if (deathClock == Concert.BreakCore && PantheonAudio.Nearby(NPC, Main.LocalPlayer))
                EclipseScene.Impact(5.6f);
            poseTime = Clock + deathClock;
            torsion = MathHelper.Lerp(torsion, -.78f, .046f);
            lift *= .92f;
        }
        if (deathClock < Concert.Collapse) deathClock++;
        if (deathClock < Concert.Collapse || !server) return;
        NPC.life = 0;
        NPC.dontTakeDamage = false;
        NPC.checkDead();
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
    }

    private void Shatter()
    {
        collapsed = true;
        if (PantheonAudio.Nearby(NPC, Main.LocalPlayer)) {
            PantheonAudio.Play(PantheonAudio.Collapse);
            EclipseScene.Impact(3.2f);
            if (!EclipseScene.Reduced)
                for (int i = 0; i < 36; ++i) {
                    var v = (i * 2.39996f).ToRotationVector2();
                    var dust = Dust.NewDustPerfect(NPC.Center + v * 42, DustID.Torch, v * (3 + i % 9), 0, Glow, 1.7f);
                    dust.noGravity = true;
                }
        }
    }

    public override void OnKill()
    {
        ClearShots();
        if (Main.netMode != NetmodeID.MultiplayerClient) PantheonProgressionSystem.Win(Tier);
    }

    internal Color Glow => Phase switch {
            2 => new(255, 54, 118), 3 => new(51, 205, 255), 4 => new(189, 82, 255),
            5 => new(203, 249, 255), _ => new(255, 207, 123)
    };

    private static void Shine(SpriteBatch batch, Vector2 at, Vector2 size, float angle, Color tint, float strength)
    {
        var soft = EclipseScene.Radiance.Value;
        tint.A = 0;
        batch.Draw(soft, at, null, tint * strength, angle, soft.Size() * .5f,
            size / soft.Size(), SpriteEffects.None, 0);
    }

    // One shoulder, elbow and wrist on each side. The primary feathers share
    // a wrist curve. Lag is a time offset along the same stroke, never a spring.
    private float WingFold(float delay)
    {
        if (Dying) return MathHelper.SmoothStep(.35f, .98f, (deathClock - delay) / 37f);
        var m = Cue;
        float age = m.Delta - delay;
        if (m.State == Act.Execute)
            return MathHelper.SmoothStep(0, 1, (age + 4) / 10f);
        if (m.State == Act.Telegraph) {
            float reach = MathHelper.SmoothStep(0, 1, (age + Warning) / (Warning - 8f));
            return MathHelper.Lerp(m.Index > 0 ? 1f : .45f, 0, reach)
                + MathHelper.SmoothStep(0, 1, (age + 4) / 10f);
        }
        if (m.State == Act.Recovery)
            return MathHelper.SmoothStep(1, .45f, (m.Delta + Concert.Interval(Phase) - delay) / 20f);
        return .45f;
    }

    private void Mantle(SpriteBatch batch, Vector2 center, float spread)
    {
        var vane = EclipseScene.Vane.Value;
        var wing = EclipseScene.Feather.Value;
        var primary = EclipseScene.Pinion.Value;
        var crown = EclipseScene.Diadem.Value;
        float pulse = MathF.Sin(poseTime * .035f);
        float fold = WingFold(0);
        float idle = MathF.Sin(poseTime * .033f) * .075f;
        float sweep = MathHelper.Lerp(-.46f, .52f, fold) + idle * (1 - fold);
        float reach = .65f + .35f * spread;
        int feathers = 9;
        float wear = Damage;
        float opacity = MathHelper.SmoothStep(1, 0, (deathClock - 60) / 21f);
        for (int side = -1; side <= 1; side += 2) {
            var flip = side > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            var shoulder = center + new Vector2(side * 40, -7);
            float fall = Math.Max(0, deathClock - (side == -1 ? 17 : 32));
            if (Dying) shoulder += new Vector2(side * fall * 2.4f, fall * (.067f * fall - 2.6f));
            var elbow = shoulder + new Vector2(side * 87, 0).RotatedBy(side * (sweep - .48f)) * reach;
            float wristAngle = sweep + .42f - fold * .24f;
            var wrist = elbow + new Vector2(side * 114, 0).RotatedBy(wristAngle * side) * reach;
            wrist.Y += wear * (side < 0 ? 94 : 38) + wear * 8 * MathF.Sin(poseTime * .17f + side);
            // Stack from trailing edge to leading edge. The elbow coverts
            // hide the feather roots through the entire downstroke.
            for (int j = feathers - 1; j >= 0; --j) {
                if (wear > .36f && j == (side < 0 ? 4 : 6) ||
                    wear > .7f && (side < 0 && j is 0 or 7 || side > 0 && j == 2)) continue;
                float f = j / (feathers - 1f);
                float close = WingFold(f * 5);
                float arc = MathHelper.Lerp(-.42f, 1.53f, f);
                float a = MathHelper.Lerp(arc + idle, 1.78f + .34f * f, close);
                a = MathHelper.Lerp(1.75f + .36f * f, a, spread);
                var pivot = Vector2.Lerp(wrist, elbow, f * (.89f - close * .52f));
                pivot.Y += f * (13 + close * 21);
                if (Dying) {
                    float split = Math.Max(0, fall - 2 * j);
                    a -= split * (.031f + j * .008f);
                    pivot += new Vector2(side * (2 + 5 * f), -5 + 2 * MathF.Sin(j * 4)) * split;
                }
                bool broken = j % 3 == (side < 0 ? 1 : 0);
                float length = (1.07f - .32f * f + .13f * MathF.Sin(f * MathHelper.Pi)) *
                    (1 - wear * (broken ? .57f : .17f)) * reach;
                if (broken) a += .58f * wear;
                var origin = new Vector2(side > 0 ? 19 : primary.Width - 19, 30);
                var tip = pivot + new Vector2(192 * side, -22).RotatedBy(a * side) * length;
                float shade = 1 - .27f * f;
                var tint = Color.Lerp(Color.White, Glow, .16f + .31f * f) * shade;
                tint = Color.Lerp(tint, new Color(86, 46, 57), wear * (broken ? .98f : .53f));
                Shine(batch, tip, new(110, 30), a * side, broken ? Color.OrangeRed : Glow, .46f * opacity);
                batch.Draw(primary, pivot, null, tint * opacity, a * side, origin,
                    new Vector2(length, 1.16f - .14f * f), flip, 0);
                if (!EclipseScene.Reduced && j % 2 == 0 && !Finale) {
                    Shine(batch, tip, new(64, 5), a * side, Glow, .81f);
                    Shine(batch, tip, new(5, 37), a * side, Color.White, .78f);
                }
            }
            for (int j = 6; j >= 0; --j) {
                if (Finale && (j == 3 || side < 0 && j == 1)) continue;
                float f = j / 6f;
                float angle = MathHelper.Lerp(.18f + f * 1.45f, 1.6f + .44f * f, fold);
                var root = Vector2.Lerp(wrist, shoulder, .14f + f * .78f);
                root.Y -= 8 + MathF.Sin(f * MathHelper.Pi) * 28;
                batch.Draw(vane, root, null, Color.Lerp(Color.White, Glow, .15f + f * .24f) * ((1 - wear * .4f) * opacity),
                    angle * side, new Vector2(side > 0 ? 22 : vane.Width - 22, 34),
                    new Vector2(reach * (1.02f - .22f * f), 1.05f), flip, 0);
            }
            // Leading edge links remain attached even with the wrist folded.
            batch.Draw(wing, elbow, null, Color.White * opacity, (wristAngle + .21f + .022f * fall) * side,
                new Vector2(side > 0 ? 16 : wing.Width - 16, 29), 1.25f * reach, flip, 0);
            batch.Draw(wing, shoulder, null, Color.White * opacity, (sweep - .27f) * side,
                new Vector2(side > 0 ? 16 : wing.Width - 16, 29), 1.09f * reach, flip, 0);
            var ring = EclipseScene.Ring.Value;
            batch.Draw(ring, elbow, null, Glow * (.75f * opacity), side * rotation,
                ring.Size() / 2, 52f / ring.Width, SpriteEffects.None, 0);
        }
        var crest = center - new Vector2(24 * wear, 77 + 6 * pulse + lift * 27 - wear * 11);
        float drop = Math.Max(0, deathClock - 9);
        crest += new Vector2(-1.85f, .048f * drop - 4.1f) * drop;
        Shine(batch, crest, new(185, 157), 0, Glow, .66f * opacity);
        batch.Draw(crown, crest, null, Color.White * opacity, -.54f * wear - drop * .038f, crown.Size() / 2, 1f, SpriteEffects.None, 0);
        Shine(batch, crest, new(185, 7), -.54f * wear, Glow, .92f * (1 - wear));
    }

    private void DrawCollapse(SpriteBatch batch, Vector2 center)
    {
        float t = deathClock;
        float charge = MathHelper.SmoothStep(0, 1, (t - 28) / 58);
        float close = MathHelper.SmoothStep(0, 1, (t - 69) / 21);
        float shock = Math.Max(0, t - Concert.BreakCore);
        float fade = 1 - MathHelper.SmoothStep(0, 1, shock / 54);
        var hot = new Color(255, 164, 78);
        var ring = EclipseScene.Ring.Value;
        if (shock <= 0) {
            if (t < 81) Mantle(batch, center, 1 - close);
            var body = TextureAssets.Npc[NPC.type].Value;
            batch.Draw(body, center, null, Color.Lerp(new Color(169, 92, 82), Color.White, charge),
                torsion, body.Size() / 2, 1 - close, SpriteEffects.None, 0);
            if (close < .28f) Fractures(batch, center, 1);
            var eye = EclipseScene.Eye.Value;
            batch.Draw(eye, center, null, Color.White, -.16f, eye.Size() / 2,
                new Vector2(1.4f + charge, 1 - close) * (1 - close), SpriteEffects.None, 0);
            for (int i = 0; i < 3; i++)
                batch.Draw(ring, center, null, Glow * (.46f * charge), t * (i == 1 ? .052f : -.031f),
                    ring.Size() / 2, (480 + 235 * i) * (1 - close) / ring.Width, SpriteEffects.None, 0);
            for (int i = 0; i < 11; i++) {
                float angle = 2.39996f * i + .005f * t;
                float reach = (94 + 235 * MathF.Abs(MathF.Sin(i * 5))) * charge;
                Shine(batch, center + angle.ToRotationVector2() * reach * .63f, new(reach * 2, 12 + i * 2),
                    angle, (i & 1) == 0 ? hot : Glow, charge);
            }
        }
        else {
            for (int i = 0; i < 3; i++) {
                float diameter = (40 - 9 * i) * shock;
                batch.Draw(ring, center, null, (i == 0 ? Glow : hot) * fade, i + shock * .012f,
                    ring.Size() / 2, diameter / ring.Width, SpriteEffects.None, 0);
            }
            var shard = EclipseScene.Vane.Value;
            for (int i = 0; i < 32; ++i) {
                float angle = i * 2.39996f;
                var at = center + angle.ToRotationVector2() * (shock * (5 + i % 13)) + Vector2.UnitY * shock * shock * .066f;
                batch.Draw(shard, at, null, (i % 3 == 0 ? Color.White : hot) * fade, angle + shock * .078f,
                    shard.Size() / 2, (.12f + i % 7 * .046f) * fade, SpriteEffects.None, 0);
                Shine(batch, at, new(80, 19), angle, hot, fade);
            }
        }
        float blaze = charge * MathF.Exp(-shock * .083f);
        Shine(batch, center, new(760, 580), 0, hot, blaze);
        Shine(batch, center, new(2540, 68), 0, Glow, blaze);
        Shine(batch, center, new(70, 1270), 0, Color.White, blaze);
        Shine(batch, center, new(355, 355), 0, Color.White, blaze * 2);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 center = NPC.Center - screenPos;
        if (Dying) {
            DrawCollapse(batch, center);
            return false;
        }
        var ring = EclipseScene.Ring.Value;
        float spin = rotation;
        float spread = Time < 0 && Prelude > 0 ? MathHelper.SmoothStep(0, 1, (float)Clock / Prelude) : 1;
        float beat = Cue.BeatPulse;
        bool exposed = Finale && Clock >= Survival;
        if (Cue.State == Act.Intro) {
            float t = Clock / (float)Prelude;
            Unseal(batch, center, t);
            if (t < .39f) return false;
            spread = MathHelper.SmoothStep(0, 1, (t - .39f) * 4.2f);
        }
        float wear = Damage;
        float size = (exposed ? 1.24f : 1f) + .28f * lift + Cue.Recoil * .39f;
        DrawKinetics(batch, screenPos, center);
        Shine(batch, center, new Vector2(504, 396) * size, 0, Glow, EclipseScene.Reduced ? .33f : .52f);
        for (int i = 0; i < 2; i++) {
            float turn = i == 0 ? spin : -spin * .67f;
            float radius = (i == 0 ? 179 : 272 + 19 * beat) * size;
            batch.Draw(ring, center, null, Glow * ((i == 0 ? .77f : .43f) * (1 - wear * .68f)), turn,
                ring.Size() / 2, radius / ring.Width, SpriteEffects.None, 0);
        }
        Procession(batch, center, spread, beat);
        Mantle(batch, center, spread);
        var body = TextureAssets.Npc[NPC.type].Value;
        var armor = Color.Lerp(Color.White, Glow, Phase is 2 or 4 ? .37f : .16f);
        armor = Color.Lerp(armor, new Color(164, 98, 89), wear * .84f);
        if (glitch > 0 && !EclipseScene.Reduced)
            batch.Draw(body, center + Vector2.UnitX * (glitch % 2 == 0 ? 9 : -9), null,
                Glow * .6f, torsion, body.Size() / 2, 1f, SpriteEffects.None, 0);
        batch.Draw(body, center, null, armor, torsion, body.Size() / 2,
            new Vector2(1 + .11f * Cue.Recoil, 1 - .09f * Cue.Recoil), SpriteEffects.None, 0);
        if (wear > 0) Fractures(batch, center, wear);
        var core = EclipseScene.Eye.Value;
        Shine(batch, center, new Vector2(135, 125) * size, 0, Glow, .48f + .21f * beat);
        Shine(batch, center, new Vector2(230, 9) * size, 0, Glow, .76f);
        var gaze = (uint)NPC.target < Main.maxPlayers && Main.player[NPC.target] is { active: true } target
            ? (target.Center - NPC.Center).SafeNormalize(Vector2.Zero) * 8 : Vector2.Zero;
        float blink = Math.Clamp(Math.Abs(poseTime % 217 - 194) / 7f, .09f, 1f);
        batch.Draw(core, center + gaze, null, NPC.dontTakeDamage ? Glow : Color.White, 0f, core.Size() / 2,
            new Vector2(1.14f, blink) * size * (1 + .14f * beat), SpriteEffects.None, 0);
        return false;
    }
}
