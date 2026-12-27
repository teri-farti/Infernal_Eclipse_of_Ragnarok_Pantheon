using System.Reflection;
using Microsoft.Xna.Framework.Graphics;

namespace IEoOC.Compatibility.CrashFixes;

// These versions subscribe directly to static Main events without unsubscribing.
// Snapshot at unload, since the subscriber may load after IEoOC. Never replace the event.
internal static class RenderEventCleanup
{
    private static Func<IEnumerable<T>> Subscribers<T>(string name, Type owner) where T : Delegate
    {
        var field = typeof(Main).GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
        if (field?.FieldType != typeof(T)) throw new MissingFieldException(typeof(Main).FullName, name);
        return () => ((T?)field.GetValue(null))?.GetInvocationList().OfType<T>()
            .Where(d => d.Method.DeclaringType == owner) ?? [];
    }

    internal static void Install()
    {
        if (ModLoader.TryGetMod("EbonianMod", out var ebonian) && ebonian.Version == new Version(2, 0, 3))
            SafeDetourManager.Add("Client/EbonianResolution", () => {
                var handlers = Subscribers<Action<Vector2>>(nameof(Main.OnResolutionChanged), ebonian.GetType());
                var blur = ebonian.GetType().GetField("blurrender") ?? throw new MissingFieldException("blurrender");
                return () => {
                    foreach (var handler in handlers()) Main.OnResolutionChanged -= handler;
                    if (blur.GetValue(ebonian) is RenderTarget2D target)
                        Main.QueueMainThreadAction(() => { if (!target.IsDisposed) target.Dispose(); });
                };
            });

        if (ModLoader.TryGetMod("CalamityHunt", out var hunt) && hunt.Version == new Version(1, 2, 3))
            SafeDetourManager.Add("Client/HuntTileTargets", () => {
                var owner = hunt.Code.GetType("CalamityHunt.Common.Systems.TileEdgeHighlight", true)!;
                var init = Subscribers<ResolutionChangeEvent>(nameof(Main.OnRenderTargetsInitialized), owner);
                var release = Subscribers<Action>(nameof(Main.OnRenderTargetsReleased), owner);
                return () => {
                    foreach (var handler in init()) Main.OnRenderTargetsInitialized -= handler;
                    foreach (var handler in release()) {
                        Main.OnRenderTargetsReleased -= handler;
                        Main.QueueMainThreadAction(handler);
                    }
                };
            });
    }
}
