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
    private bool Shield => Phase == 0 || Time < 0 || Finale && Clock < Survival;
    internal (int, Rectangle, int, bool) State => (Phase,
        new Rectangle((int)Center.X - 1100, (int)Center.Y - 660, 2200, 1320), Clock, Shield);
    internal float Boundary(int phase) => Concert.Gate(phase);
    private int Floor => (int)(NPC.lifeMax * Boundary(Phase));
    private sbyte difficulty;
    private bool Fierce => difficulty > 0;
    private bool Gentle => difficulty < 0;
    internal int Warning => Gentle ? Concert.RelaxedNotice : Concert.Notice;
    private int announcedPhase, previousClock;
    private bool collapsed;

    public override string Texture => "IEoRP/Assets/Boss/" + Name;

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 108;
        NPC.boss = true;
        if (!Main.dedServ && !CrossModRefs.ExternalBar)
            NPC.BossBar = GetInstance<PantheonBossBar>();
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
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Encore = reader.ReadBoolean();
        difficulty = reader.ReadSByte();
        lockClock = reader.ReadInt32();
        mark = new(reader.ReadSingle(), reader.ReadSingle());
        source = new(reader.ReadSingle(), reader.ReadSingle());
        NPC.dontTakeDamage = Shield;
    }

    // Only the visible blades and projectiles hurt. A wing or a reposition never deals contact damage.
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override bool? CanFallThroughPlatforms() => true;

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Phase < Phases) modifiers.SetMaxDamage(Math.Max(1, NPC.life - Floor));
    }

    public override bool CheckDead()
    {
        if (Phase == Phases && !Shield) return true;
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
        ClearShots();
        NPC.ai[1] = 0;
        lockClock = -1;
        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = true;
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
            Recover();
        }
        if (server && Phase < Phases && Time >= 0 && NPC.life <= Floor) {
            ClearShots();
            NPC.ai[0]++;
            NPC.ai[1] = 0;
            lockClock = -1;
            NPC.velocity = Vector2.Zero;
            NPC.netUpdate = true;
        }
        NPC.ai[1]++;
        NPC.dontTakeDamage = Shield;
        if (server && Time > 0 && Time % 120 == 0) SelectTarget();
        Player target = Main.player[NPC.target];
        if (server && NPC.Distance(Center) > 2800) {
            NPC.Center = target.Center - new Vector2(0, 320);
            Recover();
            return;
        }
        if (server && Clock % 60 == 0) NPC.netUpdate = true;
        if (!Main.dedServ) { UpdateCues(); Animate(); }
        if (Finale && Clock == Survival && server) {
            ClearShots();
            NPC.netUpdate = true;
        }
        if (server && Cue.Lock) PantheonScore(target);
        Stage();
        if (Time >= 0 && (!Finale || Clock < Survival)) Gravity();
    }

    private void Gravity()
    {
        // The local client owns player movement. Do not double-apply on a dedicated server.
        if (Main.netMode == NetmodeID.Server) return;
        var player = Main.LocalPlayer;
        if (!Alive(player.whoAmI)) return;
        var delta = WellCenter - player.Center;
        float range = delta.Length();
        if (range > 2800 || range < 28) return;
        float pull = State.Item2.Contains(player.Center.ToPoint()) ? 0 : .38f;
        if (Phase == 4 && range < Horizon && Cue.State != Act.Recovery)
            pull += (.09f + .23f * GravityPulse) * (1.45f - .8f * range / Horizon);
        var inward = delta / range;
        if (pull > 0 && Vector2.Dot(player.velocity, inward) < 7)
            player.velocity += inward * pull * (Gentle ? .65f : 1);
    }

    // The disk breathes on a six-beat cycle. Its size, inward impulse, sound
    // and screen-space deflection all derive from the synced encounter clock.
    internal float GravityPulse => MathF.Pow(.5f + .5f * MathF.Cos(MathHelper.TwoPi * Math.Max(0, Time) / Concert.Beat(6)), 4);
    // The quasar travels on an orbit fixed to the shared phase clock. The
    // arena stays put. World pull, lensing and particle paths share this origin.
    internal Vector2 WellCenter {
        get {
            if (Phase != 4) return Center;
            float u = Math.Max(0, Time) * MathHelper.TwoPi / Concert.Beat(16);
            return Center + new Vector2(183 * MathF.Sin(u), 77 * MathF.Sin(2 * u));
        }
    }
    internal float Implosion => MathHelper.SmoothStep(0, 1, (Clock - 16) / 33f);
    internal float DiskRadius => (109 + .047f * (820 - Horizon) + 18 * GravityPulse) *
        MathHelper.SmoothStep(0, 1, (Clock - 36) / 22f);
    internal float Horizon => 820 - Math.Min(540, Math.Max(0, Time) * .55f);

    private void UpdateCues()
    {
        bool nearby = PantheonAudio.Nearby(NPC, Main.LocalPlayer);
        if (announcedPhase != Phase) {
            if (nearby && (announcedPhase != 0 || Clock <= 8)) {
                EclipseScene.Impact(Phase == 1 ? 1.8f : 2.6f);
                Main.NewText(Language.GetTextValue($"Mods.IEoRP.Score.T{Tier}P{Phase}"), Glow);
            }
            announcedPhase = Phase;
            previousClock = Clock;
        }
        if (nearby) {
            if (Cue.Impact) EclipseScene.Impact(1.2f);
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
        if (!Main.dedServ && NPC.life > 0) { glitch = 5; return; }
        if (Main.dedServ || NPC.life > 0 || Phase != Phases || Shield || collapsed) return;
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
            return MathHelper.SmoothStep(1, .45f, (m.Tick - m.Length + Concert.Recovery - delay) / 39f);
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
        int feathers = Finale ? 11 : 9;
        for (int side = -1; side <= 1; side += 2) {
            var flip = side > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            var shoulder = center + new Vector2(side * 40, -7);
            var elbow = shoulder + new Vector2(side * 87, 0).RotatedBy(side * (sweep - .48f)) * reach;
            float wristAngle = sweep + .42f - fold * .24f;
            var wrist = elbow + new Vector2(side * 114, 0).RotatedBy(wristAngle * side) * reach;
            // Stack from trailing edge to leading edge. The elbow coverts
            // hide the feather roots through the entire downstroke.
            for (int j = feathers - 1; j >= 0; --j) {
                float f = j / (feathers - 1f);
                float close = WingFold(f * 5);
                float arc = MathHelper.Lerp(-.42f, 1.53f, f);
                float a = MathHelper.Lerp(arc + idle, 1.78f + .34f * f, close);
                a = MathHelper.Lerp(1.75f + .36f * f, a, spread);
                var pivot = Vector2.Lerp(wrist, elbow, f * (.89f - close * .52f));
                pivot.Y += f * (13 + close * 21);
                float length = (1.07f - .32f * f + .13f * MathF.Sin(f * MathHelper.Pi)) *
                    (Finale ? 1.13f : 1f) * reach;
                var origin = new Vector2(side > 0 ? 19 : primary.Width - 19, 30);
                var tip = pivot + new Vector2(192 * side, -22).RotatedBy(a * side) * length;
                float shade = 1 - .27f * f;
                var tint = Color.Lerp(Color.White, Glow, .16f + .31f * f) * shade;
                Shine(batch, tip, new(110, 30), a * side, Glow, .46f);
                batch.Draw(primary, pivot, null, tint, a * side, origin,
                    new Vector2(length, 1.16f - .14f * f), flip, 0);
                if (!EclipseScene.Reduced && j % 2 == 0) {
                    Shine(batch, tip, new(64, 5), a * side, Glow, .81f);
                    Shine(batch, tip, new(5, 37), a * side, Color.White, .78f);
                }
            }
            for (int j = 6; j >= 0; --j) {
                float f = j / 6f;
                float angle = MathHelper.Lerp(.18f + f * 1.45f, 1.6f + .44f * f, fold);
                var root = Vector2.Lerp(wrist, shoulder, .14f + f * .78f);
                root.Y -= 8 + MathF.Sin(f * MathHelper.Pi) * 28;
                batch.Draw(vane, root, null, Color.Lerp(Color.White, Glow, .15f + f * .24f),
                    angle * side, new Vector2(side > 0 ? 22 : vane.Width - 22, 34),
                    new Vector2(reach * (1.02f - .22f * f), 1.05f), flip, 0);
            }
            // Leading edge links remain attached even with the wrist folded.
            batch.Draw(wing, elbow, null, Color.White, (wristAngle + .21f) * side,
                new Vector2(side > 0 ? 16 : wing.Width - 16, 29), 1.25f * reach, flip, 0);
            batch.Draw(wing, shoulder, null, Color.White, (sweep - .27f) * side,
                new Vector2(side > 0 ? 16 : wing.Width - 16, 29), 1.09f * reach, flip, 0);
            var ring = EclipseScene.Ring.Value;
            batch.Draw(ring, elbow, null, Glow * .75f, side * rotation,
                ring.Size() / 2, 52f / ring.Width, SpriteEffects.None, 0);
        }
        var crest = center - new Vector2(0, 77 + 6 * pulse + lift * 27);
        Shine(batch, crest, new(185, 157), 0, Glow, .66f);
        batch.Draw(crown, crest, null, Color.White, 0, crown.Size() / 2, 1f, SpriteEffects.None, 0);
        Shine(batch, crest, new(185, 7), 0, Glow, .92f);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 center = NPC.Center - screenPos;
        var ring = EclipseScene.Ring.Value;
        float spin = rotation;
        float spread = Time < 0 && Prelude > 0 ? MathHelper.SmoothStep(0, 1, (float)Clock / Prelude) : 1;
        float beat = Cue.BeatPulse;
        bool exposed = Finale && Clock >= Survival;
        if (exposed) spread *= 1f - MathHelper.SmoothStep(0, .87f, (Clock - Survival) / 38f);
        float size = exposed ? 1.32f : 1f + .28f * lift + Cue.Recoil * .39f;
        DrawKinetics(batch, screenPos, center);
        if (Cue.State == Act.Intro && Clock < Prelude / 4) return false;
        Shine(batch, center, new Vector2(504, 396) * size, 0, Glow, EclipseScene.Reduced ? .33f : .52f);
        for (int i = 0; i < 2; i++) {
            float turn = i == 0 ? spin : -spin * .67f;
            float radius = (i == 0 ? 179 : 272 + 19 * beat) * size;
            batch.Draw(ring, center, null, Glow * (i == 0 ? .77f : .43f), turn,
                ring.Size() / 2, radius / ring.Width, SpriteEffects.None, 0);
        }
        Procession(batch, center, spread, beat);
        Mantle(batch, center, spread);
        var body = TextureAssets.Npc[NPC.type].Value;
        var armor = Color.Lerp(Color.White, Glow, Phase is 2 or 4 ? .37f : .16f);
        if (glitch > 0 && !EclipseScene.Reduced)
            batch.Draw(body, center + Vector2.UnitX * (glitch % 2 == 0 ? 9 : -9), null,
                Glow * .6f, torsion, body.Size() / 2, 1f, SpriteEffects.None, 0);
        batch.Draw(body, center, null, armor, torsion, body.Size() / 2,
            new Vector2(1 + .11f * Cue.Recoil, 1 - .09f * Cue.Recoil), SpriteEffects.None, 0);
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
