namespace IEoOC.Commands;

internal static class WorldAuditCommand
{
    internal static void Run(CommandCaller caller)
    {
        foreach (string row in WorldAuditSystem.Report().Split('\n')) caller.Reply(row);
    }
}
