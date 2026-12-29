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
    internal int Prelude => Phase == 1 && !Encore ? 144 : Phase == 5 ? 0 : 36;
    internal int Time => Clock - Prelude;
    internal const int Survival = 1200;
    internal bool Finale => Phase == 5;
    private bool Shield => Phase == 0 || Time < 0 || Finale && Clock < Survival;
    internal (int, Rectangle, int, bool) State => (Phase,
        new Rectangle((int)Center.X - 1100, (int)Center.Y - 660, 2200, 1320), Clock, Shield);
    internal float Boundary(int phase) => phase switch {
        1 => .75f, 2 => .5f, 3 => .25f, 4 => .05f, _ => 0
    };
    private int Floor => (int)(NPC.lifeMax * Boundary(Phase));
    private sbyte difficulty;
    private bool Fierce => difficulty > 0;
    private bool Gentle => difficulty < 0;
    private int Warning => 42 + (Gentle ? 12 : 0);
    private Vector2 dash;
    private int dashAt;
    private int announcedPhase, previousClock;
    private uint? lastVolley, lastRelease, lastWarp;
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
        writer.Write(dashAt);
        writer.Write(dash.X);
        writer.Write(dash.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Encore = reader.ReadBoolean();
        difficulty = reader.ReadSByte();
        dashAt = reader.ReadInt32();
        dash = new(reader.ReadSingle(), reader.ReadSingle());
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
        NPC.ai[1] = dashAt = 0;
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
            NPC.ai[1] = dashAt = 0;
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
        if (!Main.dedServ) UpdateCues();
        if (Finale && Clock == Survival && server) {
            ClearShots();
            NPC.netUpdate = true;
        }
        var point = Vector2.Clamp(target.Center - Center, new(-650, -220), new(650, 220));
        // The eye changes direction between phases. All motion follows the
        // synced clock, including the lateral sweep during the survival phase.
        float angle = Time * MathHelper.TwoPi / (Phase switch { 2 => -200, 3 => 160, _ => 240 });
        var goal = Center - new Vector2(0, 198);
        if (Time >= 0 && !Finale)
            goal = Center + point * .65f + new Vector2(420 * MathF.Sin(angle), 115 * MathF.Sin(2 * angle) - 154);
        if (Finale && Clock < Survival) {
            float sweep = MathF.Sin(angle) * Math.Clamp((Survival - Clock) / 120f, 0, 1);
            goal = Center + new Vector2(340 * sweep, -198 + 126 * sweep * sweep);
        }
        if (Phase == 4 && Time >= 0) {
            // Pass above the horizon instead of hiding the eye behind the disk.
            float arc = MathF.Sin(Time * MathHelper.TwoPi / 180);
            goal = Center + new Vector2(421 * arc, -202 + 168 * arc * arc);
        }
        if (dashAt > 0 && Clock < dashAt + 18)
            NPC.velocity = Clock < dashAt ? Vector2.Zero : dash;
        else NPC.velocity = Vector2.Lerp(NPC.velocity, (goal - NPC.Center) * .092f, .24f);
        if (Time < 0 || Finale && Clock >= Survival) return;
        Gravity();
        if (!server) return;
        PantheonScore(target);
        if (Time % 90 == 0 && !State.Item2.Contains(target.Center.ToPoint()))
            Fan(target.Center - new Vector2(0, 490), target.Center, 2, .27f, 15);
    }

    private void Gravity()
    {
        // The local client owns player movement. Do not double-apply on a dedicated server.
        if (Main.netMode == NetmodeID.Server) return;
        var player = Main.LocalPlayer;
        if (!Alive(player.whoAmI)) return;
        var delta = Center - player.Center;
        float range = delta.Length();
        if (range > 2800 || range < 28) return;
        float pull = State.Item2.Contains(player.Center.ToPoint()) ? 0 : .38f;
        if (Phase == 4 && range < Horizon)
            pull += (.09f + .23f * GravityPulse) * (1.45f - .8f * range / Horizon);
        var inward = delta / range;
        if (pull > 0 && Vector2.Dot(player.velocity, inward) < 7)
            player.velocity += inward * pull * (Gentle ? .65f : 1);
    }

    // The disk breathes on a six-beat cycle. Its size, inward impulse, sound
    // and screen-space deflection all derive from the synced encounter clock.
    internal float GravityPulse => MathF.Pow(.5f + .5f * MathF.Cos(MathHelper.TwoPi * Math.Max(0, Time) / 120), 4);
    internal float DiskRadius => (96 + .06f * (820 - Horizon) + 17 * GravityPulse) *
        MathHelper.SmoothStep(0, 1, Math.Min(1, Clock / 60f));
    internal float Horizon => 820 - Math.Min(540, Math.Max(0, Time) * .55f);

    private void UpdateCues()
    {
        bool nearby = PantheonAudio.Nearby(NPC, Main.LocalPlayer);
        if (announcedPhase != Phase) {
            if (nearby && (announcedPhase != 0 || Clock <= 8)) {
                EclipseScene.Impact(Phase == 1 ? 1.8f : 2.6f);
                PantheonAudio.Play(Phase == 1 ? PantheonAudio.Awaken : PantheonAudio.Fracture);
                Main.NewText(Language.GetTextValue($"Mods.IEoRP.Score.T{Tier}P{Phase}"), Glow);
            }
            announcedPhase = Phase;
            previousClock = Clock;
        }
        if (nearby) {
            if (Phase == 1 && previousClock < Prelude - 30 && Clock >= Prelude - 30)
                PantheonAudio.Play(PantheonAudio.Roar, NPC.Center);
            if (Phase == 4 && Time >= 0 && (previousClock < Prelude || (previousClock - Prelude) / 120 < Time / 120))
                PantheonAudio.Play(PantheonAudio.Gravity with { Volume = Time < 120 ? .56f : .28f, Pitch = .25f });
            if (Finale && previousClock < Survival && Clock >= Survival) {
                EclipseScene.Impact(4f);
                PantheonAudio.Play(PantheonAudio.Supernova);
                Main.NewText(Language.GetTextValue("Mods.IEoRP.Score.Exposed"), Color.White);
            }
        }
        previousClock = Clock;
    }

    internal void WarnVolley(Form shape)
    {
        if (Main.dedServ) return;
        uint now = Main.GameUpdateCount;
        if (lastVolley is uint last && unchecked(now - last) < 6 || !PantheonAudio.Nearby(NPC, Main.LocalPlayer)) return;
        lastVolley = now;
        PantheonAudio.Play(shape switch {
            Form.Laser => PantheonAudio.Charge,
            Form.Slash => PantheonAudio.Slash with { Pitch = .18f, Volume = .48f },
            Form.Portal => PantheonAudio.Warning with { Pitch = .36f, Volume = .52f },
            Form.Wall => PantheonAudio.Warning with { Pitch = -.28f },
            Form.Orbit => PantheonAudio.Pulse with { Pitch = -.24f },
            _ => PantheonAudio.Warning with { Pitch = .06f * Phase, Volume = .40f }
        });
    }

    // A fan or wall can contain dozens of projectiles. Give each release
    // one transient, independently of any warning for the next attack.
    internal void ReleaseVolley(Form shape, bool warp)
    {
        uint now = Main.GameUpdateCount;
        ref uint? last = ref (warp ? ref lastWarp : ref lastRelease);
        if (last is uint tick && unchecked(now - tick) < 6 || !PantheonAudio.Nearby(NPC, Main.LocalPlayer)) return;
        last = now;
        if (warp) {
            PantheonAudio.Play(PantheonAudio.Warp);
            return;
        }
        float rise = Finale ? Math.Min(1, Clock / (float)Survival) : 0;
        PantheonAudio.Play(shape switch {
            Form.Slash => PantheonAudio.Cut,
            Form.Laser => PantheonAudio.Lance,
            Form.Wall => PantheonAudio.Lance with { Pitch = -.36f },
            Form.Orbit => PantheonAudio.Burst with { Pitch = -.22f },
            _ => PantheonAudio.Burst with { Pitch = .045f * (Phase - 1) + .28f * rise }
        });
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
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
            2 => new(111, 240, 197), 3 => new(108, 189, 255), 4 => new(236, 120, 255),
            5 => new(255, 80, 78), _ => new(255, 197, 83)
    };

    private static void Shine(SpriteBatch batch, Vector2 at, Vector2 size, float angle, Color tint, float strength)
    {
        var soft = EclipseScene.Radiance.Value;
        tint.A = 0;
        batch.Draw(soft, at, null, tint * strength, angle, soft.Size() * .5f,
            size / soft.Size(), SpriteEffects.None, 0);
    }

    private void Mantle(SpriteBatch batch, Vector2 center, float spread)
    {
        var vane = EclipseScene.Vane.Value;
        var wing = EclipseScene.Feather.Value;
        var crown = EclipseScene.Diadem.Value;
        int pairs = Phase switch { 2 => 3, 3 => 4, 4 => 5, 5 => 6, _ => 4 };
        float pulse = MathF.Sin(Clock * .035f);
        float tilt = Phase switch { 2 => .42f, 3 => -.16f, 4 => -.38f, 5 => -.61f, _ => -.24f };
        for (int side = -1; side <= 1; side += 2) {
            var flip = side > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            for (int j = pairs - 1; j >= 0; --j) {
                float f = j / (pairs - 1f);
                float ripple = MathF.Sin(Clock * .042f - f * 2.4f);
                float a = MathHelper.Lerp(1.34f, tilt + f * (Finale ? 1.77f : 1.14f) + .11f * ripple, spread);
                var pivot = center + new Vector2(side * (56 + 24 * spread + 23 * MathF.Sin(f * 3.14f)),
                    -22 + 60 * f + 8 * ripple);
                float scale = (.66f + spread * .46f) * (1 - f * .24f) * (Finale ? 1.17f : 1);
                var tip = pivot + new Vector2(139 * side, -29).RotatedBy(a * side) * scale;
                Shine(batch, tip, new(175, 69), a * side, Glow, .42f);
                batch.Draw(vane, pivot, null, Color.Lerp(Color.White, Glow, .36f + .43f * f), a * side,
                    new Vector2(side > 0 ? 22 : vane.Width - 22, 34), scale, flip, 0);
                if (!EclipseScene.Reduced) {
                    Shine(batch, tip, new(61, 6), a * side, Glow, .8f);
                    Shine(batch, tip, new(6, 48), a * side, Color.White, .85f);
                }
            }
            for (int joint = 2; joint >= 0; joint--) {
                float lift = MathF.Sin(Clock * .043f - joint * .58f);
                float angle = .76f - spread * (1.21f - joint * .47f) + .09f * lift;
                Vector2 pivot = center + new Vector2(side * (42 + joint * 4), joint * 16 - 16);
                batch.Draw(wing, pivot, null, Color.White, angle * side,
                    new Vector2(side > 0 ? 20 : wing.Width - 20, 32), 1.08f - joint * .08f, flip, 0);
            }
        }
        var crest = center - new Vector2(0, 77 + 6 * pulse);
        Shine(batch, crest, new(185, 157), 0, Glow, .66f);
        batch.Draw(crown, crest, null, Color.White, 0, crown.Size() / 2, 1f, SpriteEffects.None, 0);
        Shine(batch, crest, new(185, 7), 0, Glow, .92f);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 center = NPC.Center - screenPos;
        var ring = EclipseScene.Ring.Value;
        float spin = Clock * .012f;
        float spread = Time < 0 && Prelude > 0 ? MathHelper.SmoothStep(0, 1, (float)Clock / Prelude) : 1;
        float beat = .5f + .5f * MathF.Cos(spin * 8);
        bool exposed = Finale && Clock >= Survival;
        if (exposed) spread *= 1f - MathHelper.SmoothStep(0, .87f, (Clock - Survival) / 38f);
        if (dashAt > Clock && dashAt - Clock < Warning)
            spread *= .55f + .45f * (dashAt - Clock) / Warning;
        float size = exposed ? 1.32f : 1f;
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
        batch.Draw(body, center, null, Color.White, 0, body.Size() / 2, 1f, SpriteEffects.None, 0);
        var core = EclipseScene.Eye.Value;
        Shine(batch, center, new Vector2(135, 125) * size, 0, Glow, .48f + .21f * beat);
        Shine(batch, center, new Vector2(230, 9) * size, 0, Glow, .76f);
        var gaze = (uint)NPC.target < Main.maxPlayers && Main.player[NPC.target] is { active: true } target
            ? (target.Center - NPC.Center).SafeNormalize(Vector2.Zero) * 8 : Vector2.Zero;
        float blink = Math.Clamp(Math.Abs(Clock % 217 - 194) / 7f, .09f, 1f);
        batch.Draw(core, center + gaze, null, NPC.dontTakeDamage ? Glow : Color.White, 0f, core.Size() / 2,
            new Vector2(1.14f, blink) * size * (1 + .14f * beat), SpriteEffects.None, 0);
        return false;
    }
}
