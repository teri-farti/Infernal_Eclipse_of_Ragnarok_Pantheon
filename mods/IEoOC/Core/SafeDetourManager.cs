namespace IEoOC.Core;

internal static class SafeDetourManager
{
    private static readonly Stack<(string Name, Action Remove)> Hooks = new();
    internal static IEnumerable<string> Active => Hooks.Select(h => h.Name);

    internal static void Add(string name, Func<Action> install)
    {
        if (CompatibilityConfig.Current?.DisabledPatches?.Split(',', StringSplitOptions.TrimEntries)
            .Contains(name, StringComparer.OrdinalIgnoreCase) == true) {
            DiagnosticsLogger.Write($"PatchId={name} disabled by config");
            return;
        }
        try {
            Hooks.Push((name, install()));
            DiagnosticsLogger.Write($"PatchId={name} active");
        }
        catch (Exception ex) { DiagnosticsLogger.Write($"PatchId={name} disabled: {ex}"); }
    }

    internal static void Clear()
    {
        while (Hooks.TryPop(out var hook)) {
            try { hook.Remove(); }
            catch (Exception ex) { DiagnosticsLogger.Write($"Detach PatchId={hook.Name}: {ex}"); }
        }
    }
}
