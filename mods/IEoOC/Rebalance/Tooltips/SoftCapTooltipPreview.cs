namespace IEoOC.Rebalance;

public sealed class SoftCapTooltipPreview : GlobalItem
{
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.dedServ || !OptimizationConfig.Current.ShowSoftCapTooltips || !WeaponBalance.Applies(item)) return;
        var (raw, applied) = WeaponBalance.Preview(Main.LocalPlayer, item);
        if (raw > applied + .0001f)
            tooltips.Add(new TooltipLine(Mod, "SoftCap", DiffCommand.Text("Cap",
                MathF.Round(raw * 100), MathF.Round(applied * 100))) {
                    OverrideColor = Color.Lerp(EclipsePanel.Accent, new Color(255, 142, 82),
                        Math.Clamp((raw - applied) / Math.Max(raw, .001f), 0, 1))
                });
    }
}
