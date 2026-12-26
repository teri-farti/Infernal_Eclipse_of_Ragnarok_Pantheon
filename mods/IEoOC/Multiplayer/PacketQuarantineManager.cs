using System.Buffers;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Multiplayer;

internal static class PacketQuarantineManager
{
    internal static readonly QuarantineWindow Window = new();

    internal static Action Install()
    {
        // Intercept only dispatch. Keep tML's handshake, framing and network diagnostics intact.
        var target = typeof(ModNet).GetMethod("HandleModPacket", BindingFlags.NonPublic | BindingFlags.Static,
            [typeof(BinaryReader), typeof(int), typeof(int)]) ?? throw new MissingMethodException("HandleModPacket");
        var hook = new ILHook(target, il => {
            var c = new ILCursor(il);
            c.GotoNext(i => i.MatchCallvirt<Mod>(nameof(Mod.HandlePacket)));
            c.Remove();
            c.Emit(OpCodes.Ldarg_2);
            c.EmitDelegate<Action<Mod, BinaryReader, int, int>>(Dispatch);
        });
        return hook.Dispose;
    }

    private static void Dispatch(Mod mod, BinaryReader input, int sender, int length)
    {
        var config = CompatibilityConfig.Current;
        int count = length - 1 - (ModNet.NetModCount < 256 ? 1 : 2);
        var stream = input.BaseStream;
        if (count < 0 || count > ushort.MaxValue || !stream.CanSeek || count > stream.Length - stream.Position)
            return;
        long end = stream.Position + count;
        if (ClientSideSyncGuard.Filter(mod)) { stream.Position = end; return; }
        if (!config.Quarantine) { mod.HandlePacket(input, sender); return; }

        // Never expose the next frame, even to a handler which overreads or closes its reader.
        var buffer = ArrayPool<byte>.Shared.Rent(count);
        int id = -1;
        try {
            stream.ReadExactly(buffer, 0, count);
            if (count != 0) id = buffer[0];
            if (Window.Blocked((mod.Name, id, sender), Environment.TickCount64)) return;
            using var frame = new BinaryReader(new MemoryStream(buffer, 0, count, false));
            mod.HandlePacket(frame, sender);
        }
        catch (Exception e) when (e is EndOfStreamException or IndexOutOfRangeException or
            InvalidOperationException or NullReferenceException or FormatException or InvalidDataException) {
            long until = Window.Fail((mod.Name, id, sender), Environment.TickCount64,
                Math.Clamp(config.ErrorThreshold, 2, 100), Math.Clamp(config.WindowSeconds, 1, 120) * 1000L,
                Math.Clamp(config.TimeoutSeconds, 1, 600) * 1000L);
            DiagnosticsLogger.Write($"{mod.Name} PacketId={id} peer={sender} quarantineUntil={until} {e}");
        }
        finally {
            stream.Position = end;
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
}
