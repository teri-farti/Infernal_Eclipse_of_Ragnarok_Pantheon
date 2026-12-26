namespace IEoRP.Core;

internal static class ModCallRouter
{
    internal static object Call(object[] args) => args switch {
        ["Version"] => 1,
        ["Checklist", Player player] => PantheonChecklistSystem.Rows(player).ToArray(),
        ["OpenRecipe", int item] => PantheonChecklistSystem.Open(item),
        ["Trial"] => AnchorTelemetry.Read(),
        ["ClassStats", Player player, Item item] => ClassDamageConverterSystem.Resolve(player, item),
        ["Downed", int tier] when tier is >= 0 and <= 3 => PantheonProgressionSystem.Downed(tier),
        ["RegisterElement", Func<Item, string> source] => ClassDamageConverterSystem.Register(source),
        _ => false
    };
}
