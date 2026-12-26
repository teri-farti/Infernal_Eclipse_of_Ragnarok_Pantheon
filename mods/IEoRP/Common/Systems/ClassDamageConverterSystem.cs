using System.Reflection;

namespace IEoRP.Common.Systems;

public sealed class ClassDamageConverterSystem : ModSystem
{
    private static readonly List<Func<Item, string>> Sources = new();
    private static FieldInfo[] elements = [];
    internal static bool Register(Func<Item, string> source) { Sources.Add(source); return true; }

    public override void PostSetupContent()
    {
        if (ModLoader.TryGetMod("Redemption", out var mod))
            elements = mod.Code.GetType("Redemption.Globals.ElementID")?.GetFields(BindingFlags.Static | BindingFlags.Public)
                .Where(f => f.FieldType == typeof(bool[]) && f.Name.StartsWith("Item", StringComparison.Ordinal)).ToArray() ?? [];
    }

    internal static (string Class, string Elements, float Multiplier, int Damage, string[] Inherits) Resolve(Player p, Item item)
    {
        // Use the effective DamageClass after other mods' SetDefaults and the same weapon pipeline as combat.
        var damageClass = item.DamageType;
        int total = p.GetWeaponDamage(item);
        var tags = elements.Where(f => f.GetValue(null) is bool[] flags && (uint)item.type < flags.Length && flags[item.type])
            .Select(f => f.Name[4..]).Concat(Sources.Select(s => s(item))).Where(s => !string.IsNullOrEmpty(s)).Distinct();
        var countsAs = ModContent.GetContent<DamageClass>().Where(c => c != damageClass && item.CountsAsClass(c))
            .Select(c => c.FullName).ToArray();
        return (damageClass.DisplayName.Value, string.Join(", ", tags), item.damage > 0 ? total / (float)item.damage : 1f, total, countsAs);
    }

    public override void Unload() { elements = []; Sources.Clear(); }
}
