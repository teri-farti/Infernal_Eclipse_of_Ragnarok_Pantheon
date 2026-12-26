namespace IEoOC.Commands;

internal static class UnstuckCommand
{
    internal static void Run(CommandCaller caller)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) Core.IEoOC.Packet(Op.Unstuck).Send();
        else if (Main.netMode == NetmodeID.SinglePlayer || caller.CommandType == CommandType.Console)
            Protection.UnstuckFightManager.Run(-1);
    }
}
