using IEoOC.Diagnostics;
using IEoOC.Optimization;

namespace IEoOC.Commands;

internal static class PerfCommand
{
    internal static void Run(CommandCaller caller)
    {
        if (Main.dedServ || Protection.SafeBootGuard.Safe) { caller.Reply(DiffCommand.Text("Disabled")); return; }
        if (MiniProfilerSystem.Active) {
            if (MiniProfilerHUD.Timing.Length > 0) {
                caller.Reply(MiniProfilerHUD.Timing);
                caller.Reply(MiniProfilerHUD.Collections);
                for (int i = 0; i < 5; i++) {
                    var update = MiniProfilerHUD.Update[i];
                    var draw = MiniProfilerHUD.DrawRows[i];
                    caller.Reply($"#{i + 1}  Update {update.Mod} {update.UpdateMs:F3} ms/tick   Draw {draw.Mod} {draw.DrawMs:F3} ms/frame");
                }
            }
            MiniProfilerSystem.Stop();
        }
        else MiniProfilerSystem.Start();
        caller.Reply(DiffCommand.Text(MiniProfilerSystem.Active ? "PerfOn" : "PerfOff"));
    }
}
