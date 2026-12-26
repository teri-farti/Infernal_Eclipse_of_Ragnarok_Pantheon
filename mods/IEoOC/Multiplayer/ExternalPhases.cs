using System.Reflection;

namespace IEoOC.Multiplayer;

// Read known public encounter state. Authoritative private state still travels through SendExtraAI.
internal static class ExternalPhases
{
    internal static void Install()
    {
        foreach (var (mod, name) in new[] {
            ("NoxusBoss", "NamelessDeityBoss"), ("NoxusBoss", "AvatarOfEmptiness"),
            ("InfernumMode", "BereftVassal"), ("FargowiltasSouls", "MutantBoss"),
            ("CalamityMod", "SupremeCalamitas")
        }) {
            if (!ModContent.TryFind<ModNPC>(mod, name, out var npc)) continue;
            var type = npc.GetType();
            var phase = type.GetProperty("CurrentPhase");
            var timer = type.GetProperty("FightTimer");
            var arena = type.GetField("safeBox");
            var attack = type.GetProperty("CurrentAttack") ?? type.GetProperty("CurrentState");
            var phaseTwo = type.GetProperty("WaitingForPhase2Transition");
            var phaseThree = type.GetProperty("WaitingForPhase3Transition");
            var change = type.GetField("phaseChange");
            bool failed = false;
            BossReconnectResync.Providers.TryAdd(npc.Type, n => {
                int stage = (int)n.ai[0];
                int tick = (int)n.ai[1];
                bool safe = n.dontTakeDamage || n.immortal;
                Rectangle rect = Rectangle.Empty;
                if (failed || n.ModNPC == null) return (stage, rect, tick, safe);
                try {
                    if (name == "MutantBoss") {
                        safe |= stage is -1 or 10;
                        stage = stage < 0 ? 3 : stage >= 10 ? 2 : 1;
                    }
                    if (phase?.GetValue(n.ModNPC) is int p) stage = p;
                    if (timer?.GetValue(n.ModNPC) is int t) tick = t;
                    if (arena?.GetValue(n.ModNPC) is Rectangle r && r.Width > 0 && r.Height > 0) rect = r;
                    if (change?.GetValue(n.ModNPC) is int c) stage = c;
                    safe |= phaseTwo?.GetValue(n.ModNPC) is true || phaseThree?.GetValue(n.ModNPC) is true;
                    if (attack?.GetValue(n.ModNPC) is Enum state) {
                        var key = state.ToString();
                        safe |= key is "IdleState" or "Awaken" or "Teleport" || key.Contains("Transition") ||
                            key.Contains("DeathAnimation") || key.Contains("Intro");
                    }
                }
                catch (Exception ex) when (ex is TargetInvocationException or ArgumentException or TargetException) {
                    failed = true;
                    DiagnosticsLogger.Write($"Phase adapter {mod}/{name} disabled: {ex.Message}");
                }
                return (stage, rect, tick, safe);
            });
        }
    }
}
