namespace IEoOC.Rebalance;

public sealed class SoftCapTooltipPreview : GlobalItem
{
    private static (float Raw, float Applied, GameCulture Culture) last;
    private static string caption = "";

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.dedServ || !OptimizationConfig.Current.ShowSoftCapTooltips || !WeaponBalance.Applies(item)) return;
        var (raw, applied) = WeaponBalance.Preview(Main.LocalPlayer, item);
        if (raw <= applied + .0001f) return;
        var next = (MathF.Round(raw * 100), MathF.Round(applied * 100), Language.ActiveCulture);
        if (last != next) {
            last = next;
            caption = DiffCommand.Text("Cap", last.Raw, last.Applied);
        }
        // Downstream hooks may mutate or retain each line. Only reuse the immutable text.
        tooltips.Add(new TooltipLine(Mod, "SoftCap", caption) {
            OverrideColor = Color.Lerp(EclipsePanel.Accent, new Color(255, 142, 82),
                Math.Clamp((raw - applied) / Math.Max(raw, .001f), 0, 1))
        });
    }
}
