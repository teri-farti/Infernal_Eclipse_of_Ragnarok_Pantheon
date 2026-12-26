using System.IO;
using System.Text.RegularExpressions;

namespace IEoOC.Protection;

internal static class BootHistory
{
    // Match the loader's diagnostic, not e.g. a mod name in a stack trace.
    private static readonly Regex Failure = new(
        @"\[tML\]: (?:Во время загрузки мода |An error occurred while loading |Error Loading Mod: )([A-Za-z_][A-Za-z0-9_]*)(?:\s|$)");
    private static readonly Regex Stage = new(
        @"\[tML\]: (?:Настройка ресурсов|Добавление ресурсов|Завершение настройки|Loading Mod|Setting up(?: content)?):?\s+([A-Za-z_][A-Za-z0-9_]*)\s+\(");

    internal static string? Read(TextReader reader)
    {
        string? failure = null, stage = null, error = null;
        while (reader.ReadLine() is { } line) {
            if (Failure.Match(line) is { Success: true } failed) failure = "Mod/" + failed.Groups[1].Value;
            if (Stage.Match(line) is { Success: true } step) stage = "Mod/" + step.Groups[1].Value;
            if (line.Contains("Exception:")) error = line[..System.Math.Min(400, line.Length)];
        }
        // tML may already have disabled the failing mod before recovery.
        return failure ?? error ?? stage;
    }
}
