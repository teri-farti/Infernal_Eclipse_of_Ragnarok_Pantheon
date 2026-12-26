namespace IEoOC.Commands;

internal static class RepairCommand
{
    internal static void Run(CommandCaller caller, string[] args)
    {
        string prefix = args.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
        var keys = WorldAuditSystem.Map.Zones.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (!keys.Contains(prefix)) {
            caller.Reply(DiffCommand.Text("Structures", string.Join(", ", keys)));
            return;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient) {
            var p = Core.IEoOC.Packet(Op.Repair);
            p.Write(prefix);
            p.Send();
        }
        else if (Main.netMode == NetmodeID.SinglePlayer || caller.CommandType == CommandType.Console)
            StructureRepairSystem.Request(prefix, -1);
    }
}
