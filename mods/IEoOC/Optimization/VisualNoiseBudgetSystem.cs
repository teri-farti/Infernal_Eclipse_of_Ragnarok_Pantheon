using Terraria.DataStructures;

namespace IEoOC.Optimization;

public sealed class VisualNoiseBudgetSystem : ModSystem
{
    private static float opacity = 1;
    private static float target = 1;
    [ThreadStatic] private static bool allied;
    [ThreadStatic] private static bool small;
    [ThreadStatic] private static bool protectedSource;
    internal static bool ProtectedSource => protectedSource;
    internal static bool AlliedSource => allied;
    internal static float AlliedPressure { get; private set; }
    private static float pressureTarget;
    [ThreadStatic] private static Projectile? tinted;
    private static int sequence;
    private static Rectangle viewport;
    private static uint sampledAt = uint.MaxValue;
    private static bool enabled;

    internal static bool Eligible(Projectile p) => p.friendly && !p.hostile && (uint)p.owner < Main.maxPlayers &&
        Main.player[p.owner].active && !PrioritySyncQueue.IsTelegraph(p.type) &&
        (p.damage > 0 || p.minion || p.sentry) && (!Main.player[p.owner].hostile || p.owner == Main.myPlayer);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ || Protection.SafeBootGuard.Safe || sampledAt == Main.GameUpdateCount) return;
        sampledAt = Main.GameUpdateCount;
        var cfg = OptimizationConfig.Current;
        enabled = cfg.VisualBudget && PrioritySyncQueue.Combat;
        AdaptiveBossPerfController.Tick(PrioritySyncQueue.Combat, cfg.VisualBudget);
        if (!enabled) {
            target = 1;
            opacity = MathHelper.Lerp(opacity, 1, .09f);
            pressureTarget = AlliedPressure = 0;
            if (opacity >= .999f) { opacity = 1; viewport = Rectangle.Empty; }
            return;
        }
        bool sample = viewport.IsEmpty || Main.GameUpdateCount % 8 == 0;
        var zoom = Main.GameViewMatrix.Zoom;
        int padX = 256 + (int)(Main.screenWidth * .5f * (1f / Math.Clamp(zoom.X, .1f, 1f) - 1f));
        int padY = 256 + (int)(Main.screenHeight * .5f * (1f / Math.Clamp(zoom.Y, .1f, 1f) - 1f));
        viewport = new Rectangle((int)Main.screenPosition.X - padX, (int)Main.screenPosition.Y - padY,
            Main.screenWidth + 2 * padX, Main.screenHeight + 2 * padY);
        if (sample) {
            int visible = 0, allies = 0;
            foreach (var p in Main.ActiveProjectiles) {
                if (!Inside(p.Center)) continue;
                visible += 4;
                if (Eligible(p)) allies++;
            }
            int limit = Math.Min(Main.maxDustToDraw, Main.maxDust);
            for (int i = 0; i < limit; i++)
                if (Main.dust[i].active && Inside(Main.dust[i].position)) visible++;
            pressureTarget = Math.Clamp((allies * 2f / Math.Max(1, cfg.DensityThreshold)) - .5f, 0, 1);
            target = Math.Clamp(cfg.DensityThreshold * 4f / Math.Max(1, visible),
                Math.Clamp(cfg.OpacityFloor, .15f, 1f), 1f);
        }
        opacity = MathHelper.Lerp(opacity, target, .09f);
        AlliedPressure = MathHelper.Lerp(AlliedPressure, Math.Max(pressureTarget, AdaptiveBossPerfController.Budget.Pressure), .09f);
    }

    private static bool Inside(Vector2 v) => viewport.Contains((int)v.X, (int)v.Y);
    private static bool Cull(Vector2 v) => Budgeting &&
        (!Inside(v) || unchecked(++sequence * 0x9E3779B9u) / (float)uint.MaxValue >
            Math.Min(opacity, 1f - .72f * AdaptiveBossPerfController.Budget.Pressure));

    internal static bool Budgeting => allied && enabled;
    internal static bool AllowVisual(Vector2 position) => !Cull(position);
    internal static bool UpdateDecoration(Vector2 position) => !enabled || Inside(position) || Main.GameUpdateCount % 6 == 0;

    internal static Action Install()
    {
        Main.OnPostDraw += AdaptiveBossPerfController.Frame;
        On_Projectile.AI += Simulate;
        On_Main.DrawProjDirect += Draw;
        On_Projectile.GetAlpha += Colorize;
        On_Dust.NewDust += DustEffect;
        On_Gore.NewGore_IEntitySource_Vector2_Vector2_int_float += GoreEffect;
        On_Lighting.AddLight_int_int_float_float_float += LightingEffect;
        return () => {
            Main.OnPostDraw -= AdaptiveBossPerfController.Frame;
            AdaptiveBossPerfController.Reset();
            On_Projectile.AI -= Simulate;
            On_Main.DrawProjDirect -= Draw;
            On_Projectile.GetAlpha -= Colorize;
            On_Dust.NewDust -= DustEffect;
            On_Gore.NewGore_IEntitySource_Vector2_Vector2_int_float -= GoreEffect;
            On_Lighting.AddLight_int_int_float_float_float -= LightingEffect;
        };
    }

    private static void Simulate(On_Projectile.orig_AI orig, Projectile p)
    {
        var previous = (allied, protectedSource, small);
        allied = Eligible(p);
        small = allied && p.width <= 24 && p.height <= 24 && !p.minion && !p.sentry;
        protectedSource = !allied;
        try { orig(p); }
        finally { (allied, protectedSource, small) = previous; }
    }

    // Include effects created in PreDraw/PostDraw. Nested projectile draws can
    // change allegiance, so never leak the outer projectile's budget into them.
    private static void Draw(On_Main.orig_DrawProjDirect orig, Main main, Projectile p)
    {
        // Only short vanilla shots. Custom draw hooks can extend far beyond the hitbox.
        if (enabled && p.type is ProjectileID.WoodenArrowFriendly or ProjectileID.Bullet &&
            p.ModProjectile == null && p.scale <= 2 && !Inside(p.Center) && Eligible(p)) return;
        var previous = (allied, protectedSource, small);
        var oldTint = tinted;
        allied = Eligible(p);
        small = allied && p.width <= 24 && p.height <= 24 && !p.minion && !p.sentry;
        protectedSource = !allied;
        tinted = null;
        try { orig(main, p); }
        finally { (allied, protectedSource, small) = previous; tinted = oldTint; }
    }

    internal static void Tint(Projectile p, ref Color light)
    {
        if (opacity >= .999f || !Budgeting || p.ModProjectile == null) return;
        // Only pass premultiplied light to custom renderers. Leave alpha,
        // AI, beam shaders, SpriteBatch state and the draw decision untouched.
        light *= opacity;
        tinted = p;
    }

    private static Color Colorize(On_Projectile.orig_GetAlpha orig, Projectile p, Color light)
    {
        var color = orig(p, light);
        return tinted != p && opacity < .999f && Eligible(p) ? color * opacity : color;
    }

    private static int DustEffect(On_Dust.orig_NewDust orig, Vector2 v, int w, int h, int type,
        float x, float y, int alpha, Color color, float scale) =>
        Cull(v) ? Main.maxDust : orig(v, w, h, type, x, y, alpha, color, scale);

    private static int GoreEffect(On_Gore.orig_NewGore_IEntitySource_Vector2_Vector2_int_float orig,
        IEntitySource source, Vector2 v, Vector2 speed, int type, float scale) =>
        Cull(v) ? Main.maxGore : orig(source, v, speed, type, scale);

    private static void LightingEffect(On_Lighting.orig_AddLight_int_int_float_float_float orig,
        int x, int y, float r, float g, float b)
    {
        if (Budgeting && small) {
            if (!UpdateDecoration(new Vector2(x, y) * 16)) return;
            if (AdaptiveBossPerfController.Budget.Pressure >= .8f &&
                ((Main.GameUpdateCount + x + y) & 1) != 0 && Math.Max(r, Math.Max(g, b)) <= .35f) return;
        }
        orig(x, y, r, g, b);
    }

    private static void Reset()
    {
        ProjectileDustPool.Clear();
        AdaptiveBossPerfController.Reset();
        sampledAt = uint.MaxValue;
        enabled = false;
        opacity = target = 1;
        pressureTarget = AlliedPressure = 0;
        sequence = 0;
        viewport = Rectangle.Empty;
    }

    public override void OnWorldUnload() => Reset();
    public override void Unload() => Reset();
}

[Autoload(Side = ModSide.Client)]
public sealed class AlliedProjectileTint : GlobalProjectile
{
    public override bool PreDraw(Projectile projectile, ref Color lightColor)
    {
        VisualNoiseBudgetSystem.Tint(projectile, ref lightColor);
        return true;
    }
}
