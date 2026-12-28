using ReLogic.Content;
using Terraria.DataStructures;

namespace IEoRP.Content.NPCs;

public sealed class PantheonBossBar : ModBossBar
{
    private (int Phase, int Count, GameCulture Culture) last;
    private string phase = "", percent = "";
    private float lastProgress = -1;
    public override Asset<Texture2D> GetIconTexture(ref Rectangle? iconFrame) =>
        Request<Texture2D>("IEoRP/Assets/Boss/Head");

    public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams)
    {
        if (Main.dedServ || npc.ModNPC is not Encounter fight || CrossModRefs.ExternalBar) return true;
        var ui = new EclipsePanel((int)drawParams.BarCenter.X - 226, (int)drawParams.BarCenter.Y - 28, 1f);
        ui.Frame(452, 56);
        ui.Icon("IEoRP/Assets/Boss/Head", 9, 8, 40);
        ui.Label(npc.TypeName, 59, 7, 200, Color.White);
        var key = (Math.Max(1, (int)npc.ai[0]), fight.Phases, Language.ActiveCulture);
        if (last != key) {
            last = key;
            phase = CrossModRefs.Text("Phase", last.Phase, last.Count);
            lastProgress = -1;
        }
        ui.Label(phase, 260, 7, 99, fight.Glow, .8f, 1);
        float progress = MathHelper.Clamp(drawParams.Life / Math.Max(1, drawParams.LifeMax), 0, 1);
        if (lastProgress != progress) {
            lastProgress = progress;
            percent = progress.ToString("P1");
        }
        ui.Label(percent, 362, 7, 75, Color.White, .78f, 1);
        ui.Fill(59, 33, 378, 10, Color.Black * .75f);
        ui.Fill(59, 33, (int)(378 * progress), 10, fight.Glow);
        for (int i = 1; i < fight.Phases; i++)
            ui.Fill(58 + (int)(fight.Boundary(i) * 378), 31, 3, 14, EclipsePanel.Ink);
        if (fight.Finale && fight.Clock < Encounter.Survival)
            ui.Fill(59, 45, 378 * (Encounter.Survival - fight.Clock) / Encounter.Survival, 3, Color.White);
        return false;
    }
}
