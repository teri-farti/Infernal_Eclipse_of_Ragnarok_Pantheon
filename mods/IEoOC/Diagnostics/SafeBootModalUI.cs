namespace IEoOC.Diagnostics;

internal static class SafeBootModalUI
{
    internal static (bool Visible, string Suspect) State => (Protection.SafeBootGuard.Safe, Protection.SafeBootGuard.Suspect);
}
