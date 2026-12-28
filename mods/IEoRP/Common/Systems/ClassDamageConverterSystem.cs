using System.Reflection;

namespace IEoRP.Common.Systems;

public sealed class ClassDamageConverterSystem : ModSystem
{
    private static readonly List<Func<Item, string>> Sources = new();
    private static (string Name, bool[] Flags)[] elements = [];
    private static (DamageClass Class, string Name)[] classes = [];
    internal static bool Register(Func<Item, string> source) { Sources.Add(source); return true; }

    public override void PostSetupContent()
    {
        classes = ModContent.GetContent<DamageClass>().Select(c => (c, c.FullName)).ToArray();
        if (!ModLoader.TryGetMod("Redemption", out var mod)) return;
        var fields = mod.Code.GetType("Redemption.Globals.ElementID")?.GetFields(BindingFlags.Static | BindingFlags.Public);
        if (fields == null) return;
        var tags = new List<(string, bool[])>();
        foreach (var field in fields)
            if (field.FieldType == typeof(bool[]) && field.Name.StartsWith("Item", StringComparison.Ordinal) &&
                field.GetValue(null) is bool[] flags) tags.Add((field.Name[4..], flags));
        elements = tags.ToArray();
    }

    internal static (string Class, string Elements, float Multiplier, int Damage, string[] Inherits) Resolve(Player p, Item item)
    {
        // Use the effective DamageClass after other mods' SetDefaults and the same weapon pipeline as combat.
        var damageClass = item.DamageType;
        int total = p.GetWeaponDamage(item);
        string tags = "";
        List<string>? extra = null;
        foreach (var (name, flags) in elements)
            if ((uint)item.type < flags.Length && flags[item.type])
                tags = tags.Length == 0 ? name : string.Concat(tags, ", ", name);
        foreach (var source in Sources) {
            string value = source(item);
            if (string.IsNullOrEmpty(value)) continue;
            extra ??= tags.Length == 0 ? [] : new List<string>(tags.Split(", "));
            if (!extra.Contains(value)) extra.Add(value);
        }
        if (extra != null) tags = string.Join(", ", extra);
        int count = 0;
        foreach (var (c, _) in classes) if (c != damageClass && item.CountsAsClass(c)) count++;
        string[] countsAs = count == 0 ? [] : new string[count];
        if (count != 0) {
            int i = 0;
            foreach (var (c, name) in classes)
                if (c != damageClass && item.CountsAsClass(c)) countsAs[i++] = name;
        }
        return (damageClass.DisplayName.Value, tags, item.damage > 0 ? total / (float)item.damage : 1f, total, countsAs);
    }

    public override void Unload() { elements = []; classes = []; Sources.Clear(); }
}
