namespace IEoRP.Core;

internal static class ModCallRouter
{
    internal static object Call(object[] args) => args switch {
        ["Version"] => 1,
        ["Checklist", Player player] => PantheonChecklistSystem.Rows(player).ToArray(),
        ["OpenRecipe", int item] => PantheonChecklistSystem.Open(item),
        // Preserve the v1 tuple shape for callers from older mod packs.
        ["Trial"] => (0, 0, 0d, 0, 0, 0, string.Empty, false),
        ["MenuMusic"] => PantheonAudio.Slot(PantheonAudio.Menu),
        ["ClassStats", Player player, Item item] => ClassDamageConverterSystem.Resolve(player, item),
        ["Downed", int tier] when tier is >= 0 and <= 3 => PantheonProgressionSystem.Downed(tier),
        ["RegisterElement", Func<Item, string> source] => ClassDamageConverterSystem.Register(source),
        _ => false
    };
}
