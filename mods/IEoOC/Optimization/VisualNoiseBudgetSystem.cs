using Terraria.DataStructures;

namespace IEoOC.Optimization;

public sealed class VisualNoiseBudgetSystem : ModSystem
{
    private static float opacity = 1;
    private static float target = 1;
    [ThreadStatic] private static bool allied;
    [ThreadStatic] private static bool protectedSource;
    internal static bool ProtectedSource => protectedSource;
    internal static bool AlliedSource => allied;
    internal static float AlliedPressure { get; private set; }
    private static float pressureTarget;
    [ThreadStatic] private static Projectile? tinted;
    private static int sequence;
    private static Rectangle viewport;

    internal static bool Eligible(Projectile p) => p.friendly && !p.hostile && (uint)p.owner < Main.maxPlayers &&
        Main.player[p.owner].active && !PrioritySyncQueue.Telegraphs.Contains(p.type) &&
        (p.damage > 0 || p.minion || p.sentry) && (!Main.player[p.owner].hostile || p.owner == Main.myPlayer);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ || Protection.SafeBootGuard.Safe) return;
        if (!PrioritySyncQueue.Combat) {
            target = 1;
            opacity = MathHelper.Lerp(opacity, 1, .09f);
            pressureTarget = AlliedPressure = 0;
            if (opacity >= .999f && !viewport.IsEmpty) Reset();
            return;
        }
        viewport = new Rectangle((int)Main.screenPosition.X - 100, (int)Main.screenPosition.Y - 100,
            Main.screenWidth + 200, Main.screenHeight + 200);
        if (Main.GameUpdateCount % 8 == 0) {
            var points = ProjectileDustPool.RentTrail();
            var dust = ProjectileDustPool.RentDust();
            int count = 0, particles = 0, visible = 0, allies = 0;
            foreach (var p in Main.ActiveProjectiles) {
                points[count++] = p.Center;
                if (Inside(p.Center) && Eligible(p)) allies++;
            }
            for (int i = 0; i < Math.Min(Main.maxDustToDraw, dust.Length); i++) if (Main.dust[i].active) dust[particles++] = i;
            for (int i = 0; i < count; i++) if (Inside(points[i])) visible += 4;
            for (int i = 0; i < particles; i++) if (Inside(Main.dust[dust[i]].position)) visible++;
            var cfg = OptimizationConfig.Current;
            pressureTarget = Math.Clamp((allies * 2f / Math.Max(1, cfg.DensityThreshold)) - .5f, 0, 1);
            target = cfg.VisualBudget ? Math.Clamp(cfg.DensityThreshold * 4f / Math.Max(1, visible),
                Math.Clamp(cfg.OpacityFloor, .15f, 1f), 1f) : 1;
            ProjectileDustPool.Return(points, dust);
        }
        opacity = MathHelper.Lerp(opacity, target, .09f);
        AlliedPressure = MathHelper.Lerp(AlliedPressure, pressureTarget, .09f);
    }

    private static bool Inside(Vector2 v) => viewport.Contains((int)v.X, (int)v.Y);
    private static bool Cull(Vector2 v) => allied && opacity < .999f &&
        (!Inside(v) || unchecked(++sequence * 0x9E3779B9u) / (float)uint.MaxValue > opacity);

    internal static bool Budgeting => allied && opacity < .999f;
    internal static bool AllowVisual(Vector2 position) => !Cull(position);
    internal static bool UpdateDecoration(Vector2 position) => opacity >= .999f || Inside(position) || Main.GameUpdateCount % 6 == 0;

    internal static Action Install()
    {
        On_Projectile.AI += Simulate;
        On_Main.DrawProjDirect += Draw;
        On_Projectile.GetAlpha += Colorize;
        On_Dust.NewDust += DustEffect;
        On_Gore.NewGore_IEntitySource_Vector2_Vector2_int_float += GoreEffect;
        On_Lighting.AddLight_int_int_float_float_float += LightingEffect;
        return () => {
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
        var previous = (allied, protectedSource);
        allied = Eligible(p);
        protectedSource = !allied;
        try { orig(p); }
        finally { (allied, protectedSource) = previous; }
    }

    // Include effects created in PreDraw/PostDraw. Nested projectile draws can
    // change allegiance, so never leak the outer projectile's budget into them.
    private static void Draw(On_Main.orig_DrawProjDirect orig, Main main, Projectile p)
    {
        var previous = (allied, protectedSource);
        var oldTint = tinted;
        allied = Eligible(p);
        protectedSource = !allied;
        tinted = null;
        try { orig(main, p); }
        finally { (allied, protectedSource) = previous; tinted = oldTint; }
    }

    internal static void Tint(Projectile p, ref Color light)
    {
        if (!Budgeting || p.ModProjectile == null || !Eligible(p)) return;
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
        if (!allied || UpdateDecoration(new Vector2(x, y) * 16)) orig(x, y, r, g, b);
    }

    private static void Reset()
    {
        ProjectileDustPool.Clear();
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
