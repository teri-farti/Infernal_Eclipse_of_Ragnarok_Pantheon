namespace IEoOC.Core;

internal static class SafeDetourManager
{
    private static readonly Stack<(string Name, Action Remove)> Hooks = new();
    internal static IEnumerable<string> Active => Hooks.Select(h => h.Name);

    internal static void Add(string name, Func<Action> install)
    {
        try { Hooks.Push((name, install())); }
        catch (Exception ex) { DiagnosticsLogger.Write($"Disabled {name}: {ex}"); }
    }

    internal static void Clear()
    {
        while (Hooks.TryPop(out var hook)) {
            try { hook.Remove(); }
            catch (Exception ex) { DiagnosticsLogger.Write($"Detach {hook.Name}: {ex}"); }
        }
    }
}
