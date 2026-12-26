namespace IEoOC.Core;

internal static class DiagnosticsLogger
{
    internal static string FileName => Path.Combine(Main.SavePath, "IEoOC_Diagnostics.log");
    private static readonly object Gate = new();

    internal static void Write(string text)
    {
        lock (Gate) {
            try {
                string file = FileName;
                if (File.Exists(file) && new FileInfo(file).Length >= 4_194_304)
                    File.Move(file, file + ".old", true);
                File.AppendAllText(file, $"[{DateTime.UtcNow:O}] {text}\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                ModContent.GetInstance<IEoOC>()?.Logger.Warn(e.Message);
            }
        }
    }
}
