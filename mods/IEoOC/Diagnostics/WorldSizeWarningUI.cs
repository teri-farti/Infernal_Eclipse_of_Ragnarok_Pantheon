using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent.UI.States;

namespace IEoOC.Diagnostics;

[Autoload(Side = ModSide.Client)]
public sealed class WorldSizeWarningUI : ModSystem
{
    private static readonly FieldInfo? Size = typeof(UIWorldCreation).GetField("_optionSize",
        BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);

    internal static double Estimate(int width, int height) =>
        WorldSizeAdapter.Crowding(width, height, ProgressionChestGuard.Sources.Count(ModLoader.HasMod));

    public override void Load() => On_UIWorldCreation.Draw += Draw;
    public override void Unload() => On_UIWorldCreation.Draw -= Draw;

    private static void Draw(On_UIWorldCreation.orig_Draw orig, UIWorldCreation page, SpriteBatch batch)
    {
        orig(page, batch);
        if (Main.dedServ || Size?.GetValue(page) is not { } choice) return;
        var (w, h) = Convert.ToInt32(choice) switch { 0 => (4200, 1200), 1 => (6400, 1800), _ => (0, 0) };
        if (w == 0 || !WorldSizeAdapter.Crowded(w, h, Estimate(w, h))) return;
        var ui = new EclipsePanel((Main.screenWidth - 510) / 2, Main.screenHeight >= 684 ? 614 : 85, 1f);
        ui.Frame(510, 62);
        ui.Icon("IEoOC/Assets/UI/WorldSize", 11, 12, 38);
        ui.Label(DiffCommand.Text("Crowded"), 59, 9, 435, Color.Orange);
        ui.Label(DiffCommand.Text("ChooseLarge", WorldSizeAdapter.Padding(w, h, 100)), 59, 32, 435, Color.White);
    }
}
