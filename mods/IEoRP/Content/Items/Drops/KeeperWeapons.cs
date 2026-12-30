using Terraria.Audio;
using Terraria.DataStructures;

namespace IEoRP.Content.Items;

public abstract class KeeperWeapon : ModItem
{
    public sealed override string Texture => "IEoRP/Assets/Items/" + Name;
    protected virtual string? Dependency => null;
    public sealed override bool IsLoadingEnabled(Mod mod) => Dependency == null || ModLoader.HasMod(Dependency);

    protected void Configure<T>(DamageClass damageClass, int damage, int ticks, float speed, SoundStyle sound)
        where T : ModProjectile
    {
        Item.DamageType = damageClass;
        Item.width = Item.height = 44;
        Item.noMelee = true;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.damage = damage;
        Item.knockBack = 5f;
        Item.useTime = Item.useAnimation = ticks;
        Item.autoReuse = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(platinum: 1);
        Item.shoot = ProjectileType<T>();
        Item.shootSpeed = speed;
        Item.UseSound = sound;
    }
}

public sealed class Meridian : KeeperWeapon
{
    public override void SetDefaults()
    {
        Configure<DaybreakArc>(DamageClass.Melee, 2620, 15, 19, SoundID.Item71);
        Item.width = Item.height = 76;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = false;
    }
}

public sealed class Parallax : KeeperWeapon
{
    public override void SetDefaults()
    {
        Configure<ZenithArrow>(DamageClass.Ranged, 1040, 12, 21, SoundID.Item5);
        Item.useAmmo = AmmoID.Arrow;
    }

    public override Vector2? HoldoutOffset() => new(-6, 0);

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        for (int i = -1; i <= 1; i++) {
            Vector2 offset = velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * (i * 26);
            Vector2 start = Collision.CanHitLine(position, 1, 1, position + offset, 1, 1) ? position + offset : position;
            Projectile.NewProjectile(source, start, velocity - offset / 18, ProjectileType<ZenithArrow>(),
                damage, knockback, player.whoAmI, i);
        }
        return false;
    }
}

public sealed class WatcherStaff : KeeperWeapon
{
    public override void SetStaticDefaults() => ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
    public override void SetDefaults()
    {
        Configure<SunWatcher>(DamageClass.Summon, 730, 27, 1, SoundID.Item44);
        Item.useStyle = ItemUseStyleID.Swing;
        Item.mana = 10;
        Item.buffType = BuffType<WatchersPact>();
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        player.AddBuff(Item.buffType, 2);
        player.SpawnMinionOnCursor(source, player.whoAmI, type, Item.damage, knockback, Vector2.Zero, Vector2.Zero);
        return false;
    }
}

public sealed class CoronaDisc : KeeperWeapon
{
    public override void SetDefaults()
    {
        Configure<ReturningCorona>(DamageClass.Throwing, 2020, 12, 23, SoundID.Item1);
        Item.noUseGraphic = true;
        Item.useStyle = ItemUseStyleID.Swing;
    }
}

public sealed class UmbraFang : KeeperWeapon
{
    protected override string Dependency => "CalamityMod";
    public override void SetDefaults()
    {
        Configure<ShadowQuill>(Find<DamageClass>("CalamityMod/RogueDamageClass"), 1230, 13, 22, SoundID.Item39);
        Item.noUseGraphic = true;
        Item.useStyle = ItemUseStyleID.Swing;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var calamity = ModLoader.GetMod(Dependency);
        bool stealth = calamity.Call("CanStealthStrike", player) is true;
        int spread = stealth ? 3 : 1;
        for (int i = -spread; i <= spread; i++) {
            var shot = Projectile.NewProjectileDirect(source, position, velocity.RotatedBy(i * .072f), type,
                damage, knockback, player.whoAmI, stealth ? 1 : 0);
            if (stealth && shot.active) calamity.Call("SetStealthProjectile", shot, true);
        }
        if (stealth) calamity.Call("ConsumeStealth", player);
        return false;
    }
}

// These pools belong to optional mods. Bind their public player fields only when present,
// without requiring Workshop DLLs for a standalone IEoRP build.
public abstract class ResonantWeapon : KeeperWeapon
{
    protected abstract string PoolOwner { get; }
    protected abstract string PoolField { get; }
    // Only the template and field metadata are shared. Always resolve the actual player's pool on use.
    protected override bool CloneNewInstances => true;
    [CloneByReference] private ModPlayer owner = null!;
    [CloneByReference] private System.Reflection.FieldInfo pool = null!;
    [CloneByReference] private System.Reflection.FieldInfo? multiplier;

    public override void Load()
    {
        owner = Find<ModPlayer>(PoolOwner);
        pool = owner.GetType().GetField(PoolField) ?? throw new MissingFieldException(PoolOwner, PoolField);
        if (pool.FieldType == typeof(float)) multiplier = owner.GetType().GetField("voidCost");
    }

    private float Cost(ModPlayer p) => multiplier == null ? 2 : Math.Max(1f, MathF.Round(6 * (float)multiplier.GetValue(p)!));

    public override bool CanUseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer) return true;
        var p = player.GetModPlayer(owner);
        return Convert.ToSingle(pool.GetValue(p)) >= Cost(p);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var p = player.GetModPlayer(owner);
        float remaining = Convert.ToSingle(pool.GetValue(p)) - Cost(p);
        if (remaining < 0) return false;
        if (pool.FieldType == typeof(int)) pool.SetValue(p, (int)remaining);
        else pool.SetValue(p, remaining);
        return true;
    }
}

public sealed class AstralLyre : ResonantWeapon
{
    protected override string Dependency => "ThoriumMod";
    protected override string PoolOwner => "ThoriumMod/ThoriumPlayer";
    protected override string PoolField => "bardResource";
    public override void SetDefaults() =>
        Configure<Overtone>(Find<DamageClass>("ThoriumMod/BardDamage"), 2650, 16, 16, SoundID.Item47);
}

public sealed class Solace : KeeperWeapon
{
    protected override string Dependency => "ThoriumMod";
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults()
    {
        Configure<GraceRay>(Find<DamageClass>("ThoriumMod/HealerDamage"), 1720, 15, 21, SoundID.Item20);
        Item.mana = 9;
    }
}

public sealed class EclipseOrrery : KeeperWeapon
{
    protected override string Dependency => "Redemption";
    public override void SetDefaults() =>
        Configure<SigilSpear>(Find<DamageClass>("Redemption/RitualistClass"), 1530, 24, 21, SoundID.Item103);

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 reach = Main.MouseWorld - player.Center;
        var center = player.Center + reach.SafeNormalize(Vector2.Zero) * Math.Min(reach.Length(), 850f);
        for (int i = 0; i < 5; i++) {
            Vector2 dir = velocity.SafeNormalize(Vector2.UnitY).RotatedBy(i * MathHelper.TwoPi / 5);
            Projectile.NewProjectile(source, center - dir * 196, dir * 20, type,
                damage, knockback, player.whoAmI, 10 + 3 * i);
        }
        return false;
    }
}

public sealed class Eventide : ResonantWeapon
{
    protected override string Dependency => "SOTS";
    protected override string PoolOwner => "SOTS/VoidPlayer";
    protected override string PoolField => "voidMeter";
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults() =>
        Configure<VoidCollapse>(Find<DamageClass>("SOTS/VoidMagic"), 1510, 18, 19, SoundID.Item117);

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (!base.Shoot(player, source, position, velocity, type, damage, knockback)) return false;
        float ticks = Math.Clamp(MathF.Round(Vector2.Distance(position, Main.MouseWorld) / velocity.Length()), 3, 48);
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, ticks);
        return false;
    }
}
