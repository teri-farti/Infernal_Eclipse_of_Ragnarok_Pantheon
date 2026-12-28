using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace IEoOC.Optimization;

internal static class ShaderTextureWarmup
{
    private static readonly Queue<(Mod Mod, string Name, bool Shader)> Work = new();

    private static readonly List<(Asset<Texture2D>? Image, Asset<Effect>? Shader)> Pending = new(16);
    private static readonly string[] CombatPaths = ["Boss", "Nameless", "Avatar", "ExoMech", "Ares", "Thanatos",
        "Artemis", "Apollo", "Mutant", "Calamitas", "Pantheon", "VoidDestroyer", "Deity", "Providence"];
    private static int total;
    private static string current = "";
    private static uint lastTick;
    private static bool enteredWorld;
    private static long nextLabel;
    private static string label = "";

    internal static void Start()
    {
        Stop();
        if (Main.dedServ || !OptimizationConfig.Current.Warmup) return;
        var images = new Queue<(Mod Mod, string Name, bool Shader)>();
        foreach (var mod in ModLoader.Mods) {
            if (mod.Name is not ("IEoRP" or "Luminance" or "NoxusBoss" or "InfernumMode" or "CalamityMod" or
                "CalamityEntropy" or "WoTM" or "FargowiltasSouls" or "Lights" or "RealisticSky" or "ParticleLibrary")) continue;
            int textures = 0;
            var files = mod.GetFileNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files) {
                // NoxusBoss ships FXC. An XNB in an effects folder can be a texture instead.
                bool shader = file.EndsWith(".fxc") || file.EndsWith(".xnb") &&
                    files.Contains(Path.ChangeExtension(file, ".fx")) && !files.Contains(Path.ChangeExtension(file, ".fxc"));
                if (!shader) {
                    if (!(file.EndsWith(".png") || file.EndsWith(".rawimg"))) continue;
                    bool boss = mod.Name is "IEoRP" or "Luminance" or "NoxusBoss" or "WoTM";
                    if (!boss)
                        foreach (var token in CombatPaths)
                            if (file.Contains(token, StringComparison.OrdinalIgnoreCase)) { boss = true; break; }
                    if (!boss && (!(file.Contains("Noise") || file.Contains("Shader") || file.Contains("Particle")) ||
                        ++textures > OptimizationConfig.Current.TextureLimit)) continue;
                }
                string path = file[..file.LastIndexOf('.')];
                if (seen.Add(path) && mod.HasAsset(path)) (shader ? Work : images).Enqueue((mod, path, shader));
            }
        }
        while (images.TryDequeue(out var image)) Work.Enqueue(image);
        total = Work.Count;
        lastTick = uint.MaxValue;
        enteredWorld = false;
        nextLabel = 0;
        if (total > 0) {
            DiagnosticsLogger.Write($"Warmup scheduled {total} assets");
            Main.OnPostDraw += Slice;
        }
    }

    private static void Slice(GameTime time)
    {
        if (Main.instance?.GraphicsDevice is not { IsDisposed: false } device ||
            OptimizationConfig.Current?.Warmup != true) { Stop(); return; }
        if (Main.gameMenu) {
            if (Main.menuMode != 0 || enteredWorld) return;
        }
        else {
            enteredWorld = true;
            if (Main.gamePaused || PrioritySyncQueue.Combat || lastTick == Main.GameUpdateCount) return;
            lastTick = Main.GameUpdateCount;
        }
        Pending.RemoveAll(static p => p.Image?.IsLoaded == true || p.Shader?.IsLoaded == true);
        long at = Stopwatch.GetTimestamp();
        int batch = Main.gameMenu ? 12 : 2;
        for (int i = 0; i < batch && Pending.Count < 16 && Work.TryDequeue(out var job); i++) {
            try {
                if (job.Mod.Assets is not { IsDisposed: false } assets) { Stop(); return; }
                current = job.Mod.Name;
                if (job.Shader) {
                    var effect = assets.Request<Effect>(job.Name, AssetRequestMode.AsyncLoad);
                    if (!effect.IsLoaded) Pending.Add((null, effect));
                }
                else {
                    var image = assets.Request<Texture2D>(job.Name, AssetRequestMode.AsyncLoad);
                    if (!image.IsLoaded) Pending.Add((image, null));
                }
            }
            catch (Exception ex) { DiagnosticsLogger.Write("Warmup " + job.Name + ": " + ex.Message); }
            if (Stopwatch.GetElapsedTime(at).TotalMilliseconds >= OptimizationConfig.Current.WarmupMs) break;
        }
        int done = total - Work.Count - Pending.Count;
        if (done == total) { DiagnosticsLogger.Write($"Warmup processed {total} assets"); Stop(); return; }
        // OnPostDraw runs outside the UI batch and before async transfers.
        if (!Main.gameMenu || !Main.hasFocus || device.GetRenderTargets().Length != 0) return;
        if (Environment.TickCount64 >= nextLabel) {
            label = DiffCommand.Text("Warmup", current, done, total);
            nextLabel = Environment.TickCount64 + 150;
        }
        int w = Math.Min(420, device.Viewport.Width - 24);
        if (w < 100) return;
        var ui = new EclipsePanel(12, device.Viewport.Height - 106, 1f);
        Main.spriteBatch.Begin();
        try {
            ui.Fill(0, 0, w, 42, EclipsePanel.Ink * .9f);
            ui.Label(label, 10, 5, w - 20, Color.White, .78f);
            ui.Fill(10, 30, w - 20, 3, Color.White * .15f);
            ui.Fill(10, 30, (w - 20) * done / total, 3, EclipsePanel.Accent);
        }
        finally { Main.spriteBatch.End(); }
    }

    internal static void LeaveWorld() => enteredWorld = false;
    internal static void Stop() { Main.OnPostDraw -= Slice; Work.Clear(); Pending.Clear(); }
}
