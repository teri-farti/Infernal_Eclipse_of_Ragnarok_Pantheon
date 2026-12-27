using System;
using System.IO;
using System.Runtime.InteropServices;

namespace IEoL.Core;

internal static class PowerProfileDetector
{
    internal static bool Deck => Environment.GetEnvironmentVariable("SteamDeck") == "1" ||
        Environment.GetEnvironmentVariable("SteamOS") == "1" || LinuxHandheld;

    private static readonly bool LinuxHandheld = DetectHandheld();

    internal static bool IsHandheld(string model) =>
        Array.Exists(new[] { "Jupiter", "Galileo", "Steam Deck", "ROG Ally", "Legion Go",
            "83E1", "AYANEO", "GPD WIN", "Claw A1M", "Claw 8 AI+" },
            name => model.Contains(name, StringComparison.OrdinalIgnoreCase));

    private static bool DetectHandheld()
    {
        if (!OperatingSystem.IsLinux()) return false;
        try {
            return IsHandheld(File.ReadAllText("/sys/class/dmi/id/product_name").Trim());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
    private static long next;
    private static bool? cached;

    [StructLayout(LayoutKind.Sequential)]
    private struct Power
    {
        public byte AC, Flags, Percent, Saver;
        public uint Seconds, Capacity;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out Power status);

    [DllImport("/System/Library/Frameworks/IOKit.framework/IOKit")]
    private static extern double IOPSGetTimeRemainingEstimate();

    internal static bool? FromEstimate(double seconds) => seconds switch {
        -2 => false, >= 0 when double.IsFinite(seconds) => true, _ => null
    };

    internal static bool? OnBattery()
    {
        if (Environment.TickCount64 < next) return cached;
        next = Environment.TickCount64 + 5000;
        cached = null;
        if (OperatingSystem.IsWindows() && GetSystemPowerStatus(out var status) && status.AC < 2)
            cached = status.AC == 0;
        if (OperatingSystem.IsMacOS()) {
            try { cached = FromEstimate(IOPSGetTimeRemainingEstimate()); }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return null; }
        }
        if (OperatingSystem.IsLinux()) {
            try {
                const string path = "/sys/class/power_supply";
                if (Directory.Exists(path))
                    foreach (string dir in Directory.EnumerateDirectories(path)) {
                        var type = Path.Combine(dir, "type");
                        var scope = Path.Combine(dir, "scope");
                        if (!File.Exists(type) || File.ReadAllText(type).Trim() != "Battery" ||
                            File.Exists(scope) && File.ReadAllText(scope).Trim() == "Device") continue;
                        var file = Path.Combine(dir, "status");
                        if (!File.Exists(file)) continue;
                        string value = File.ReadAllText(file).Trim();
                        if (value == "Discharging") { cached = true; break; }
                        if (value is "Charging" or "Full") cached = false;
                    }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
        return cached;
    }

    internal static void Clear() { next = 0; cached = null; }
}
