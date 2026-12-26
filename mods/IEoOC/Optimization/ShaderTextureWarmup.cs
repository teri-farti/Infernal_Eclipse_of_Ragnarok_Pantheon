using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace IEoOC.Optimization;

internal static class ShaderTextureWarmup
{
    private static readonly Queue<(Mod Mod, string Name, bool Shader)> Work = new();

    internal static void Start()
    {
        if (!OptimizationConfig.Current.Warmup) return;
        foreach (var mod in ModLoader.Mods.Where(m => m.Name is "IEoRP" or "IEoL" or "Luminance" or "NoxusBoss" or "InfernumMode")) {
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
        Main.OnPostDraw += Slice;
    }

    private static void Slice(GameTime time)
    {
        if (!OptimizationConfig.Current.Warmup) { Stop(); return; }
        if (!Main.gameMenu) return;
        long at = Stopwatch.GetTimestamp();
        for (int i = 0; i < 4 && Work.TryDequeue(out var job); i++) {
            try {
                if (job.Shader) job.Mod.Assets.Request<Effect>(job.Name, AssetRequestMode.AsyncLoad);
                else job.Mod.Assets.Request<Texture2D>(job.Name, AssetRequestMode.AsyncLoad);
            }
            catch (Exception ex) { DiagnosticsLogger.Write("Warmup " + job.Name + ": " + ex.Message); }
            if (Stopwatch.GetElapsedTime(at).TotalMilliseconds >= OptimizationConfig.Current.WarmupMs) break;
        }
        if (Work.Count == 0) Stop();
    }

    internal static void Stop() { Main.OnPostDraw -= Slice; Work.Clear(); }
}
