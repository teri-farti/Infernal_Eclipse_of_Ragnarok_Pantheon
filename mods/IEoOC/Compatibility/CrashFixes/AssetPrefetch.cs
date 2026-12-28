#if IEO_BOOT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;

internal static partial class StartupHook
{
    private static ILHook? prefetch;

    // Recorded requests and the shaders enumerated by Luminance. Keep the original
    // calls (including their waits and error handling) and reuse the same repository.
    private static void InstallPrefetch()
    {
        if (Terraria.Main.dedServ || prefetch != null) return;
        try {
            var requests = new Dictionary<string, List<(string Type, string Path)>>();
            using var stream = typeof(StartupHook).Assembly.GetManifestResourceStream("AssetRequests.tsv")!;
            using var reader = new StreamReader(stream);
            List<(string Type, string Path)>? entries = null;
            while (reader.ReadLine() is { } line) {
                var fields = line.Split('\t');
                if (line.StartsWith('#') || line.Length == 0) continue;
                if (line.StartsWith('@')) {
                    requests.Add(line[1..], entries = []);
                    continue;
                }
                if (fields.Length < 3 || entries == null) throw new InvalidDataException("AssetRequests.tsv");
                foreach (string name in fields[2..]) entries.Add((fields[0], fields[1] + name));
            }
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var getFile = typeof(Mod).GetProperty("File", flags)!.GetMethod!.CreateDelegate<Func<Mod, TmodFile>>();
            var prepare = typeof(Mod).GetMethod("PrepareAssets", flags)!;
            prefetch = new ILHook(prepare, il => {
                var c = new ILCursor(il);
                if (!c.TryGotoNext(MoveType.After, i => i.MatchCall<Mod>("set_Assets")))
                    throw new InvalidProgramException("Changed asset repository setup");
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Action<Mod>>(mod => {
                    if (Terraria.Main.dedServ || !ModLoader.HasMod("IEoOC")) return;
                    if (mod.Name == "ModLoader" && requests.TryGetValue("Terraria", out var images)) {
                        try {
                            int queued = 0;
                            // Main.LoadBackground initializes backgroundWidth/Height only
                            // when State == NotLoaded. Bypassing it can leave a zero divisor.
                            foreach (var (_, path) in images)
                                if ((path.StartsWith("Images/Item_", StringComparison.Ordinal) ||
                                     path.StartsWith("Images/UI/", StringComparison.Ordinal) ||
                                     path == "Images/Misc/Perlin") && ModContent.HasAsset("Terraria/" + path)) {
                                    Terraria.Main.Assets.Request<Texture2D>(path, AssetRequestMode.AsyncLoad);
                                    queued++;
                                }
                            Log("AssetPrefetch/Terraria", $"queued={queued}/{images.Count}");
                        }
                        catch (Exception ex) { Log("AssetPrefetch/Terraria", "disabled: " + ex.Message); }
                    }
                    if (getFile(mod) is not { } file) return;
                    string key = mod.Name + "/" + Convert.ToHexString(file.Hash);
                    if (!requests.TryGetValue(key, out var batch)) return;
                    long start = Stopwatch.GetTimestamp();
                    int count = 0;
                    string id = "AssetPrefetch/" + mod.Name;
                    try {
                        foreach (var (type, path) in batch) {
                            if (!mod.HasAsset(path)) continue;
                            switch (type) {
                                case "Texture2D": mod.Assets.Request<Texture2D>(path, AssetRequestMode.AsyncLoad); break;
                                case "Effect": mod.Assets.Request<Effect>(path, AssetRequestMode.AsyncLoad); break;
                                case "DynamicSpriteFont": mod.Assets.Request<DynamicSpriteFont>(path, AssetRequestMode.AsyncLoad); break;
                                case "SoundEffect": mod.Assets.Request<SoundEffect>(path, AssetRequestMode.AsyncLoad); break;
                                default: continue;
                            }
                            count++;
                        }
                        double queueMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        // Transfer once for a batch whose consumers can run immediately
                        // during Autoload. The repository has just been created and only
                        // contains the batch. PostSetupContent-only consumers can overlap
                        // their loading with the other mods.
                        long transfer = Stopwatch.GetTimestamp();
                        if (count > 0 && mod.Assets.PendingAssets > 0 && mod.Name is
                            "InfernumMode" or "PrettyRarities" or "TerrariaAmbience" or "CalamityHunt" or "NoxusBoss" or
                            "Fargowiltas" or "BossChecklist" or "ParticleLibrary" or "SOTS" or "FargowiltasSouls" or
                            "CatalystMod" or "CalamityRuTranslate" or "Consolaria" or "ContinentOfJourney" or
                            "InfernalEclipseWeaponsDLC" or "ImproveGame" or "InfernalEclipseAPI" or "Redemption" or
                            "CalamityEntropy" or "CalamityMod" or "ThoriumMod")
                            mod.Assets.TransferAllAssets();
                        Log(id, $"queued={count}/{batch.Count} queueMs={queueMs:F2} transferMs={Stopwatch.GetElapsedTime(transfer).TotalMilliseconds:F2}");
                    }
                    catch (Exception ex) { Log(id, "disabled: " + ex.Message); }
                });
            });
            Log("AssetPrefetch", "active");
        }
        catch (Exception ex) { Log("AssetPrefetch", "disabled: " + ex.Message); }
    }
}
#endif
