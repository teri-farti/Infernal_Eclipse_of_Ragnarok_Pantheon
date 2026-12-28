namespace IEoRP.Content.NPCs;

public abstract partial class Encounter
{
    private void TrialScore(Player target)
    {
        switch (Tier) {
            case 1: Furnace(target); break;
            case 2: Undertow(target); break;
            case 3: Meridian(target); break;
        }
    }

    private void Furnace(Player target)
    {
        // Start with a metronome, then alternate sweeps through a moving chimney.
        int bar = Time / 180, beat = Time % 180;
        if (beat is 0 or 90)
            Fan(NPC.Center, beat == 0 ? target.Center : Lead(target), Phase + 1, .23f, 6 + Phase);
        if (Phase >= 2 && beat == 45) {
            int gap = bar % 2 == 0 ? 3 : 6;
            for (int i = 0; i < 10; i++) {
                if (Math.Abs(i - gap) <= (Gentle ? 2 : 1)) continue;
                float sign = bar % 2 == 0 ? 1 : -1;
                Fire(Center + new Vector2((i - 4.5f) * 112, sign * 510), -sign * MathHelper.PiOver2, 8);
            }
        }
        if (Phase == 3 && beat == 135) Ring(Center, 10, bar * .29f, 6.5f, Form.Orbit);
        if (Fierce && beat == 30) Fan(Center + new Vector2(0, 360), target.Center, 1, .37f, 7);
    }

    private void Undertow(Player target)
    {
        // Opposing banks take turns. The return wave uses the same fixed portal distance as the final.
        int tide = Time / 90, beat = Time % 90;
        float side = tide % 2 == 0 ? -1 : 1;
        if (beat == 0) {
            Vector2 source = Center + new Vector2(760 * side, 210 * MathF.Sin(tide * 1.4f));
            Fan(source, Lead(target), 4, .17f, 10, Phase == 3 ? Form.Portal : Form.Bolt);
        }
        if (beat == 45) {
            if (Phase == 1) Ring(NPC.Center, 10, tide * .22f, 8);
            else if (tide % 2 == 0) Lattice(tide / 2, false, 7, 139);
            else Fan(NPC.Center, target.Center, 3, .32f, 9, Form.Orbit);
        }
        if ((Phase == 3 || Fierce) && beat == 20)
            Fan(Center + new Vector2(-760 * side, 0), target.Center, 2, .28f, 10);
    }

    private void Meridian(Player target)
    {
        // Read a single axis, then the delayed orthogonal axis, then dodge the counter-cut.
        int bar = Time / 240, beat = Time % 240;
        float axis = (bar % 4) * MathHelper.PiOver4;
        if (beat == 0) {
            Beam(target.Center, axis);
            if (Phase >= 2) Beam(Lead(target), axis + MathHelper.PiOver2, Form.Laser, 22);
        }
        if (beat % 60 == 30)
            Ring(NPC.Center, 8 + Phase, Time * .0049f, 9 + Phase, beat == 90 ? Form.Orbit : Form.Bolt);
        if (beat == 120) {
            if (Phase == 3) DashPair(target, bar % 2 == 0 ? 1 : -1);
            else Fan(NPC.Center, Lead(target), 3, .18f, 13, Phase == 2 ? Form.Portal : Form.Bolt);
        }
        if (Fierce && beat == 180) Beam(target.Center, axis - .52f, Form.Slash);
    }
}
