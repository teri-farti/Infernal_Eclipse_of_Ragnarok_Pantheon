namespace IEoOC.Diagnostics;

internal static class PauseMenuReportButton
{
    internal static string Click() => BugReportExporter.Export();
}
