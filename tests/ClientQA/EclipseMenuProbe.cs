using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.GameContent.UI.States;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace ClientQA;

internal static class EclipseMenuProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Check(UIWorldCreation page, string folder, Action<string> log)
    {
        page.Recalculate();
        var widgets = All(page).ToArray();
        // The probe draws all states in one frame, before the next asset transfer.
        foreach (var button in widgets.Where(b => b.GetType().GetProperty("OptionValue")?.GetValue(b)?.ToString() is "Masochist" or "Eternity"))
            if (button.GetType().GetField("_iconTexture", Members)?.GetValue(button) is ReLogic.Content.Asset<Texture2D> asset)
                asset.Wait?.Invoke();
        var rp = ModLoader.GetMod("IEoRP");
        var system = rp.GetContent<ModSystem>().Single(x => x.Name == "PantheonWorld");
        var creating = system.GetType().GetField("Creating", Static)!;
        var selection = rp.Code.GetType("IEoRP.Common.Systems.PantheonCreation", true)!.GetField("choice", Static)!;
        var oldMode = Main.GameMode;
        var device = Main.instance.GraphicsDevice;
        var previous = device.GetRenderTargets();
        using var sb = new SpriteBatch(device);
        try {
            foreach (var (name, summary, basis) in new[] {
                ("Infernum", "InfernumSummary", "Expert"), ("Ragnarok", "RagnarokSummary", "Master"),
                ("Pantheon", "Summary", "Master") }) {
                var row = widgets.OfType<GroupOptionButton<bool>>().Single(b => b.Description?.Key == "Mods.IEoRP.PantheonMode." + summary);
                var area = row.GetDimensions().ToRectangle();
                if (area.Width < 200 || area.Height < 30 || row.Parent.Children.Any(s => s != row && s.GetDimensions().ToRectangle().Intersects(area)))
                    throw new Exception("Overlapping difficulty " + name);
                row.LeftClick(new UIMouseEvent(row, area.Center.ToVector2()));
                string[] lit = row.Parent.Children.Where(b => b.GetType().GetProperty("IsSelected")?.GetValue(b) is true)
                    .Select(b => b is GroupOptionButton<bool> o ? o.Description.Key.Split('.').Last() :
                        b.GetType().GetProperty("OptionValue")?.GetValue(b)?.ToString() ?? "").ToArray();
                if (!row.IsSelected || !lit.Contains(basis) || selection.GetValue(null)?.ToString() != name ||
                    lit.Contains("Masochist") != (name == "Pantheon") ||
                    lit.Contains("RagnarokSummary") != (name != "Infernum"))
                    throw new Exception("Bad highlights for " + name + " " + string.Join(", ", lit));
                Draw(page, "create-" + name);
                creating.SetValue(null, selection.GetValue(null));
                system.PreWorldGen();
                system.PostWorldGen();
                if (Main.GameMode != (basis == "Expert" ? 1 : 2) || creating.GetValue(null)?.ToString() != "None")
                    throw new Exception("Generation difficulty " + name);
                var modeSystem = ModLoader.GetMod("CalamityMod").Code.GetType("CalamityMod.Systems.DifficultyModeSystem", true)!;
                var actual = modeSystem.GetProperty("GetCurrentDifficulty")!.GetValue(null)?.GetType().Name;
                if (actual != name + "Difficulty") throw new Exception($"Expected {name}, got {actual}");
                if (name != "Pantheon") {
                    // Simulate first world data before any Pantheon switch on this client.
                    using var bytes = new MemoryStream();
                    using var writer = new BinaryWriter(bytes);
                    system.NetSend(writer);
                    var infernum = rp.Code.GetType("IEoRP.Common.Systems.PantheonRules", true)!.GetProperty("Infernum", Static)!;
                    infernum.SetValue(null, false);
                    bytes.Position = 0;
                    using var reader = new BinaryReader(bytes);
                    system.NetReceive(reader);
                    if (!(bool)infernum.GetValue(null)!) throw new Exception("Missing Infernum sync for " + name);
                }
                var file = new WorldFileData(Path.Combine(folder, "config.json"), false) {
                    Name = "Eclipse QA", GameMode = Main.GameMode, CreationTime = DateTime.Now
                };
                file.SetWorldSize(8400, 2400);
                var headers = (Dictionary<string, TagCompound>)typeof(WorldFileData).GetProperty("ModHeaders", Members)!.GetValue(file)!;
                foreach (var id in new[] { "FargowiltasSouls/ModeHandler", "InfernumMode/WorldSaveSystem",
                    "InfernalEclipseAPI/RagnarokWorldIconManager", "IEoRP/PantheonWorld", "CalamityMod/WorldSelectionDifficultySystem" }) {
                    var tag = new TagCompound();
                    ModContent.Find<ModSystem>(id).SaveWorldHeader(tag);
                    if (tag.Count > 0) headers[id] = tag;
                }
                if (headers.ContainsKey(system.FullName) != (name == "Pantheon"))
                    throw new Exception("Header mismatch " + name);
                var item = new UIWorldListItem(file, 0, true);
                var registered = (System.Collections.IEnumerable)ModLoader.GetMod("Daybreak").Code
                    .GetType("Daybreak.Common.Features.InfoIcons.InfoIcons", true)!.GetField("worldIcons", Static)!.GetValue(null)!;
                string[] VisibleIcons() => registered.Cast<object>().Where(x => (bool)x.GetType().GetMethod("IsVisible")!.Invoke(x, [file])!)
                    .Select(x => (string)x.GetType().GetProperty("Texture")!.GetValue(x)!).ToArray();
                var icons = VisibleIcons();
                log("World icons " + name + " " + string.Join(", ", icons));
                if (!icons.Any(s => s.Contains("InfernumMode/")) ||
                    icons.Any(s => s.EndsWith("/RagnarokIcon")) != (name != "Infernum") ||
                    icons.Contains("FargowiltasCrossmod/Assets/EternityRevIcon") != (name == "Pantheon") ||
                    icons.Contains("FargowiltasCrossmod/Assets/MasoDeathIcon") != (name == "Pantheon") ||
                    icons.Contains("IEoRP/Assets/Menu/PantheonModeSmall") != (name == "Pantheon"))
                    throw new Exception("Missing world icons for " + name);
                item.Width.Set(660, 0);
                item.Recalculate();
                var args = new object?[] { null, null };
                var difficulty = typeof(AWorldListItem).GetMethod("GetDifficulty", Members)!;
                difficulty.Invoke(item, args);
                string key = name == "Pantheon" ? "ShortName" : name;
                string expected = Terraria.Localization.Language.GetTextValue("Mods.IEoRP.PantheonMode." + key);
                if (!Equals(expected, args[0])) throw new Exception($"World name {name}: {args[0]}");
                Draw(item, "world-" + name);
                log($"Creation {name} [{string.Join(", ", lit)}] world {args[0]}");
                if (name == "Pantheon") {
                    headers.Remove(system.FullName);
                    difficulty.Invoke(item, args);
                    if (!Equals(expected, args[0])) throw new Exception("1.7.0 world");
                    foreach (string fargo in new[] { "Eternity", "Masochist" }) {
                        var button = widgets.Single(b => b.GetType().GetProperty("OptionValue")?.GetValue(b)?.ToString() == fargo);
                        button.LeftClick(new UIMouseEvent(button, button.GetDimensions().Center()));
                        if (row.IsSelected || selection.GetValue(null)?.ToString() != "None")
                            throw new Exception("Pantheon selection survived " + fargo);
                        headers.Clear();
                        const string id = "FargowiltasSouls/ModeHandler";
                        ModContent.Find<ModSystem>(id).SaveWorldHeader(headers[id] = new TagCompound());
                        file.GameMode = fargo == "Masochist" ? 2 : 1;
                        var visible = VisibleIcons();
                        if (!visible.Contains("FargowiltasCrossmod/Assets/EternityRevIcon") ||
                            visible.Contains("FargowiltasCrossmod/Assets/MasoDeathIcon") != (fargo == "Masochist") ||
                            visible.Any(s => s.StartsWith("IEoRP/")))
                            throw new Exception("Unexpected icons for " + fargo);
                        var fargoItem = new UIWorldListItem(file, 0, true);
                        fargoItem.Width.Set(660, 0);
                        fargoItem.Recalculate();
                        difficulty.Invoke(fargoItem, args);
                        if (!Equals(Terraria.Localization.Language.GetTextValue($"Mods.FargowiltasSouls.UI.{fargo}Short"), args[0]))
                            throw new Exception($"Fargo world {fargo}: {args[0]}");
                        Draw(fargoItem, "world-" + fargo);
                        log($"World {args[0]} {string.Join(", ", visible)}");
                    }
                }
            }
        }
        finally {
            device.SetRenderTargets(previous);
            Main.GameMode = oldMode;
            system.OnWorldUnload();
        }

        void Draw(UIElement ui, string fileName)
        {
            using var target = ui is UIWorldListItem ? new RenderTarget2D(device, 660, 96) : new RenderTarget2D(device, 1280, 720);
            device.SetRenderTarget(target);
            device.Clear(new Color(10, 12, 24));
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
            ui.Draw(sb);
            sb.End();
            device.SetRenderTargets(previous);
            using var stream = File.Create(Path.Combine(folder, fileName + ".png"));
            target.SaveAsPng(stream, target.Width, target.Height);
        }

        static IEnumerable<UIElement> All(UIElement root)
        {
            foreach (var child in root.Children) {
                yield return child;
                foreach (var item in All(child)) yield return item;
            }
        }
    }
}
