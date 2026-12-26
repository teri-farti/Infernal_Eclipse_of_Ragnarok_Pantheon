namespace IEoRP.UI;

internal static class ClassStatsTabUI
{
    internal static object State(Player player) => ClassDamageConverterSystem.Resolve(player, player.HeldItem);
}
