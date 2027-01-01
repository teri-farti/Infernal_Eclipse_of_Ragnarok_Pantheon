namespace IEoRP.Common.Systems;

// Keep Calamity types out of the mandatory packet dispatcher, including in standalone IEoRP.
internal static class PantheonRequest
{
    internal const byte Packet = 0xA7;
    internal static Action<BinaryReader, int>? Receive;
}
