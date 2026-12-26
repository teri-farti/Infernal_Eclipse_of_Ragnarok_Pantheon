using IEoOC.Diagnostics;
using IEoOC.Optimization;

namespace IEoOC.Commands;

internal static class PerfCommand
{
    internal static void Run(CommandCaller caller)
    {
        if (Main.dedServ || Protection.SafeBootGuard.Safe) { caller.Reply(DiffCommand.Text("Disabled")); return; }
        if (MiniProfilerSystem.Active) {
            foreach (var s in MiniProfilerHUD.Top)
                caller.Reply(DiffCommand.Text("Sample", s.Mod, s.UpdateMs, s.DrawMs, s.Projectiles));
            MiniProfilerSystem.Stop();
        }
        else MiniProfilerSystem.Start();
        caller.Reply(DiffCommand.Text(MiniProfilerSystem.Active ? "PerfOn" : "PerfOff"));
    }
}
