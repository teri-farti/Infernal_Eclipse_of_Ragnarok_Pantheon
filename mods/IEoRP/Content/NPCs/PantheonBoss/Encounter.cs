namespace IEoRP.Content.NPCs;

public abstract partial class Encounter : ModNPC
{
    protected abstract int Tier { get; }
    internal int Trial => Tier;
    internal int Phase => (int)NPC.ai[0];
    internal int Clock => (int)NPC.ai[1];
    internal Vector2 Center => new(NPC.ai[2], NPC.ai[3]);
    internal bool Encore;
    internal int Phases => Tier == 0 ? 5 : 3;
    internal int Prelude => Tier != 0 ? 72 : Phase == 1 && !Encore ? 210 : Phase == 5 ? 0 : 60;
    internal int Time => Clock - Prelude;
    internal const int Survival = 1200;
    internal bool Finale => Tier == 0 && Phase == 5;
    private bool Shield => Phase == 0 || Time < 0 || Finale && Clock < Survival;
    internal (int, Rectangle, int, bool) State => (Phase,
        new Rectangle((int)Center.X - 1100, (int)Center.Y - 660, 2200, 1320), Clock, Shield);
    internal float Boundary(int phase) => Tier != 0 ? (3 - phase) / 3f : phase switch {
        1 => .75f, 2 => .5f, 3 => .25f, 4 => .05f, _ => 0
    };
    private int Floor => (int)(NPC.lifeMax * Boundary(Phase));
    private sbyte difficulty;
    private bool Fierce => difficulty > 0;
    private bool Gentle => difficulty < 0;
    private int Warning => (Tier == 1 ? 54 : Tier == 2 ? 48 : 42) + (Gentle ? 12 : 0);
    private Vector2 dash;
    private int dashAt;
    private int announcedPhase, previousClock;
    private uint? lastVolley;
    private bool collapsed;

    public override string Texture => "IEoRP/Assets/Boss/" + Name;

    public override void SetDefaults()
    {
        NPC.width = NPC.height = Tier == 0 ? 108 : 76;
        NPC.boss = true;
        if (!Main.dedServ && !CrossModRefs.ExternalBar)
            NPC.BossBar = GetInstance<PantheonBossBar>();
        NPC.aiStyle = -1;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.knockBackResist = 0;
        NPC.netAlways = true;
        NPC.dontTakeDamage = true;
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
            if (Tier != 0) AnchorTelemetry.Stop();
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
        if (Tier != 0) AnchorTelemetry.Tick(NPC, Tier, Phase);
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
        var orbit = (Clock * .016f).ToRotationVector2();
        var goal = Time < 0 || Finale ? Center - new Vector2(0, 320) :
            Center + point * .65f + orbit * new Vector2(430, 155) - new Vector2(0, 205);
        if (dashAt > 0 && Clock < dashAt + 18)
            NPC.velocity = Clock < dashAt ? Vector2.Zero : dash;
        else NPC.velocity = Vector2.Lerp(NPC.velocity, (goal - NPC.Center) * .065f, .18f);
        if (Time < 0 || Finale && Clock >= Survival) return;
        Gravity();
        if (!server) return;
        if (Tier == 0) PantheonScore(target);
        else TrialScore(target);
        if (Time % 90 == 0 && !State.Item2.Contains(target.Center.ToPoint()))
            Fan(target.Center - new Vector2(0, 490), target.Center, 2, .27f, Tier == 0 ? 15 : 8);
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
        if (Tier == 0 && Phase == 4 && range < Horizon)
            pull += .12f + .19f * (1f - range / Horizon);
        var inward = delta / range;
        if (pull > 0 && Vector2.Dot(player.velocity, inward) < 7)
            player.velocity += inward * pull * (Gentle ? .65f : 1);
    }

    internal float Horizon => 820 - Math.Min(540, Math.Max(0, Time) * .55f);

    private void UpdateCues()
    {
        bool nearby = PantheonAudio.Nearby(NPC, Main.LocalPlayer);
        if (announcedPhase != Phase) {
            if (nearby && (announcedPhase != 0 || Clock <= 8)) {
                if (Tier != 0) PantheonAudio.Play(PantheonAudio.Wave with { Pitch = (Phase - 1) * .1f });
                else PantheonAudio.Play(Phase == 1 ? PantheonAudio.Awaken : PantheonAudio.Fracture);
                Main.NewText(Language.GetTextValue($"Mods.IEoRP.Score.T{Tier}P{Phase}"), Glow);
            }
            announcedPhase = Phase;
            previousClock = Clock;
        }
        if (nearby && Tier == 0) {
            if (Phase == 1 && previousClock < Prelude - 30 && Clock >= Prelude - 30)
                PantheonAudio.Play(PantheonAudio.Roar, NPC.Center);
            if (Finale && previousClock < Survival && Clock >= Survival) {
                PantheonAudio.Play(PantheonAudio.Collapse);
                Main.NewText(Language.GetTextValue("Mods.IEoRP.Score.Exposed"), Color.White);
            }
        }
        previousClock = Clock;
    }

    internal void WarnVolley()
    {
        if (Main.dedServ) return;
        uint now = Main.GameUpdateCount;
        if (lastVolley is uint last && unchecked(now - last) < 6 || !PantheonAudio.Nearby(NPC, Main.LocalPlayer)) return;
        lastVolley = now;
        PantheonAudio.Play(PantheonAudio.Warning);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ || NPC.life > 0 || Phase != Phases || Shield || collapsed) return;
        collapsed = true;
        if (Tier != 0) AnchorTelemetry.Stop(true);
        else if (PantheonAudio.Nearby(NPC, Main.LocalPlayer)) PantheonAudio.Play(PantheonAudio.Collapse);
    }

    public override void OnKill()
    {
        ClearShots();
        if (Tier != 0) AnchorTelemetry.Stop(true);
        if (Main.netMode != NetmodeID.MultiplayerClient) PantheonProgressionSystem.Win(Tier);
    }

    internal Color Glow => Tier switch {
        1 => new(255, 143, 64), 2 => new(88, 247, 215), 3 => new(182, 152, 255),
        _ => Phase switch {
            2 => new(111, 240, 197), 3 => new(108, 189, 255), 4 => new(236, 120, 255),
            5 => new(255, 80, 78), _ => new(255, 197, 83)
        }
    };

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 center = NPC.Center - screenPos;
        var ring = Request<Texture2D>("IEoRP/Assets/Boss/RuneRing").Value;
        float spin = Clock * .012f;
        int layers = Tier == 0 ? 3 : 2;
        for (int i = 0; i < layers; i++) {
            float turn = spin * (1 + i * .24f) * (i % 2 == 0 ? 1 : -1);
            batch.Draw(ring, center, null, Glow * (.87f - .15f * i), turn,
                ring.Size() / 2, (NPC.width * 1.37f + 32 * i) / ring.Width, SpriteEffects.None, 0);
        }
        var body = TextureAssets.Npc[NPC.type].Value;
        batch.Draw(body, center, null, Color.White, 0, body.Size() / 2, 1f, SpriteEffects.None, 0);
        var core = Request<Texture2D>("IEoRP/Assets/Boss/Eye").Value;
        batch.Draw(core, center, null, NPC.dontTakeDamage ? Glow * .42f : Color.White, 0f, core.Size() / 2,
            (Tier == 0 ? 1 : .72f) * (1 + .07f * MathF.Sin(spin * 8)), SpriteEffects.None, 0);
        return false;
    }
}
