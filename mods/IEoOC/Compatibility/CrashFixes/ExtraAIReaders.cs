using System.Reflection;
using System.Text;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Compatibility.CrashFixes;

// These versions send four-byte fields but receive them with BinaryReader.Read (one character).
// Hook the loader call sites so MonoMod's cached trampolines never need a collectible mod type.
internal static class ExtraAIReaders
{
    private sealed class StateReader(Stream stream) : BinaryReader(stream, Encoding.UTF8, leaveOpen: true)
    {
        public override int Read() => ReadInt32();
    }

    private static readonly Dictionary<Type, Action<ModProjectile, BinaryReader>> Readers = new();

    internal static void Install()
    {
        ExtraAIFormats.Install();
        if (ModLoader.TryGetMod("FargowiltasSouls", out var swarm) && swarm.Version is { Major: 2, Minor: 0, Build: 0, Revision: 15 or 16 or 17 or 19 })
            SafeDetourManager.Add("ExtraAI/Retiglaive", () => {
                var type = swarm.Code.GetType("FargowiltasSouls.Content.Projectiles.Weapons.SwarmDrops.Retiglaive", true)!;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                var timer = type.GetField("AfterShotTimer", flags);
                var velocity = type.GetField("AfterShotVelocity", flags);
                if (timer?.FieldType != typeof(int) || velocity?.FieldType != typeof(Vector2) ||
                    type.GetMethod("ReceiveExtraAI", flags)?.DeclaringType != typeof(ModProjectile))
                    throw new MissingFieldException("Retiglaive layout changed");
                Readers.Add(type, (shot, reader) => {
                    int time = reader.ReadInt32();
                    var vector = reader.ReadVector2();
                    timer.SetValue(shot, time);
                    velocity.SetValue(shot, vector);
                });
                return () => Readers.Remove(type);
            });

        if (ModLoader.TryGetMod("EbonianMod", out var ebonian) && ebonian.Version == new Version(2, 0, 3))
            SafeDetourManager.Add("ExtraAI/Flylad", () => {
                var type = ebonian.Code.GetType("EbonianMod.NPCs.Overworld.Starlads.Flylad", true)!;
                return Replace<ModNPC>(typeof(NPCLoader), (npc, reader) => {
                    if (npc.GetType() != type) {
                        npc.ReceiveExtraAI(reader);
                        return;
                    }
                    // Keep the original assignments and three ReadSingle calls.
                    using var state = new StateReader(reader.BaseStream);
                    npc.ReceiveExtraAI(state);
                });
            });

        if (ModLoader.TryGetMod("ContinentOfJourney", out var journey) && journey.Version == new Version(0, 8, 71, 33))
            SafeDetourManager.Add("ExtraAI/Acceptance", () => {
                var type = journey.Code.GetType("ContinentOfJourney.Projectiles.Acceptance", true)!;
                var field = type.GetField("ai4", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field?.FieldType != typeof(float)) throw new MissingFieldException(type.FullName, "ai4");
                Readers.Add(type, (shot, reader) => field.SetValue(shot, reader.ReadSingle()));
                return () => Readers.Remove(type);
            });

        if (ModLoader.TryGetMod("FargowiltasSouls", out var souls) && souls.Version is { Major: 2, Minor: 0, Build: 0, Revision: 15 or 16 or 17 or 19 })
            foreach (var name in new[] { "Projectiles.Eternity.Environment.LifelightEnvironmentStar",
                "Bosses.Lifelight.LifeRunespearExplosion", "Bosses.Lifelight.LifeTpTelegraph" })
                SafeDetourManager.Add("ExtraAI/" + name.Split('.')[^1], () => {
                    var type = souls.Code.GetType("FargowiltasSouls.Content." + name, true)!;
                    Readers.Add(type, (shot, reader) => shot.Projectile.localAI[0] = reader.ReadSingle());
                    return () => Readers.Remove(type);
                });

        if (Readers.Count != 0)
            SafeDetourManager.Add("ExtraAI/ProjectileDispatch", () =>
                Replace<ModProjectile>(typeof(ProjectileLoader), (shot, reader) => {
                    if (Readers.TryGetValue(shot.GetType(), out var read)) read(shot, reader);
                    else shot.ReceiveExtraAI(reader);
                }));
    }

    private static Action Replace<T>(Type loader, Action<T, BinaryReader> read)
    {
        var method = loader.GetMethod("ReceiveExtraAI", BindingFlags.Public | BindingFlags.Static)
            ?? throw new MissingMethodException(loader.FullName, "ReceiveExtraAI");
        return new ILHook(method, il => {
            var c = new ILCursor(il);
            if (!c.TryGotoNext(i => i.MatchCallvirt<T>("ReceiveExtraAI")))
                throw new InvalidProgramException("Missing ExtraAI dispatch in " + il.Method.FullName);
            c.Remove();
            c.EmitDelegate(read);
        }).Dispose;
    }
}
