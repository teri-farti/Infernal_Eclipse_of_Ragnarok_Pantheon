using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace IEoOC.Optimization;

internal static class ShaderTextureWarmup
{
    private static readonly Queue<(Mod Mod, string Name, bool Shader)> Work = new();

    private static readonly List<Func<bool>> Pending = new();
    private static int total;
    private static string current = "";
    private static long started;

    internal static void Start()
    {
        Stop();
        if (Main.dedServ || !OptimizationConfig.Current.Warmup) return;
        foreach (var mod in ModLoader.Mods.Where(m => m.Name is "IEoRP" or "Luminance" or "NoxusBoss" or "InfernumMode")) {
            int textures = 0;
            var files = mod.GetFileNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files.OrderByDescending(f => f.EndsWith(".xnb") || f.EndsWith(".fxc"))) {
                // NoxusBoss ships FXC. An XNB in an effects folder can be a texture instead.
                bool shader = file.EndsWith(".fxc") || file.EndsWith(".xnb") &&
                    files.Contains(Path.ChangeExtension(file, ".fx")) && !files.Contains(Path.ChangeExtension(file, ".fxc"));
                if (!shader && (!(file.EndsWith(".png") || file.EndsWith(".rawimg")) ||
                    !(file.Contains("Boss") || file.Contains("Noise") || file.Contains("Shader")) ||
                    ++textures > OptimizationConfig.Current.TextureLimit)) continue;
                Work.Enqueue((mod, file[..file.LastIndexOf('.')], shader));
            }
        }
        total = Work.Count;
        started = Environment.TickCount64;
        if (total > 0) Main.OnPostDraw += Slice;
    }

    private static void Slice(GameTime time)
    {
        if (!Main.gameMenu || Environment.TickCount64 - started > 60000 ||
            Main.instance?.GraphicsDevice is not { IsDisposed: false } device ||
            OptimizationConfig.Current?.Warmup != true) { Stop(); return; }
        // PostSetupContent also runs on a cancelled load. Only the title menu
        // can start consuming this queue. A reload can dispose dependencies
        // before IEoOC.Unload gets a chance to detach OnPostDraw.
        if (Main.menuMode != 0) return;
        Pending.RemoveAll(loaded => loaded());
        long at = Stopwatch.GetTimestamp();
        for (int i = 0; i < 4 && Pending.Count < 16 && Work.TryDequeue(out var job); i++) {
            try {
                if (job.Mod.Assets is not { IsDisposed: false } assets) { Stop(); return; }
                current = job.Mod.Name;
                if (job.Shader) Track(assets.Request<Effect>(job.Name, AssetRequestMode.AsyncLoad));
                else Track(assets.Request<Texture2D>(job.Name, AssetRequestMode.AsyncLoad));
            }
            catch (Exception ex) { DiagnosticsLogger.Write("Warmup " + job.Name + ": " + ex.Message); }
            if (Stopwatch.GetElapsedTime(at).TotalMilliseconds >= OptimizationConfig.Current.WarmupMs) break;
        }
        int done = total - Work.Count - Pending.Count;
        if (done == total || Environment.TickCount64 - started > 60000) { Stop(); return; }
        // OnPostDraw runs outside the UI batch and before async transfers.
        if (!Main.hasFocus || device.GetRenderTargets().Length != 0) return;
        int w = Math.Min(420, device.Viewport.Width - 24);
        if (w < 100) return;
        var ui = new EclipsePanel(12, device.Viewport.Height - 106, 1f);
        Main.spriteBatch.Begin();
        try {
            ui.Fill(0, 0, w, 42, EclipsePanel.Ink * .9f);
            ui.Label(DiffCommand.Text("Warmup", current, done, total), 10, 5, w - 20, Color.White, .78f);
            ui.Fill(10, 30, w - 20, 3, Color.White * .15f);
            ui.Fill(10, 30, (w - 20) * done / total, 3, EclipsePanel.Accent);
        }
        finally { Main.spriteBatch.End(); }
    }

    private static void Track<T>(Asset<T> asset) where T : class
    {
        if (!asset.IsLoaded) Pending.Add(() => asset.IsLoaded);
    }

    internal static void Stop() { Main.OnPostDraw -= Slice; Work.Clear(); Pending.Clear(); }
}
