using System;
using System.Collections.Generic;
using System.Linq;
using IEoL.Core;
using IEoL.Menu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace IEoL.Compatibility;

[Autoload(Side = ModSide.Client)]
public sealed class RenderCoordinator : ModSystem
{
    private static readonly string[] PackNames = ["Calamity Texture Pack", "Vanilla+ Textures", "Stormdark UI",
        "Toxi Dark Health and Mana", "Toxi Dark Inventory Slots", "Toxi Dark Minimap", "Boss Colored Relics",
        "Calamity Music (Updated)"];
    internal static readonly HashSet<string> Packs = new(StringComparer.OrdinalIgnoreCase);
    private static long nextCheck;
    private static bool colored, invalidate, inMenu, wasActive;
    private static string subworld = "";
    private static float eclipse;
    private static bool skyBusy;
    private static GraphicsDevice? device;
    private static Func<string>? currentSubworld;
    private static bool external, coloredMod;
    private static int keeperType;
    private static ReLogic.Content.Asset<Texture2D>? relic;

    public override void PostSetupContent()
    {
        external = ModLoader.HasMod("RealisticSky") || ModLoader.HasMod("Lights") || ModLoader.HasMod("FixRetroLighting");
        coloredMod = ModLoader.HasMod("ColoredCalRelics") || ModLoader.HasMod("ColoredFargoRelics") ||
            ModLoader.HasMod("ColouredModsRelics");
        if (ModLoader.TryGetMod("IEoOC", out var engine))
            currentSubworld = engine.Call("SubworldReader") as Func<string>;
        keeperType = ModContent.TryFind<ModNPC>("IEoRP/PantheonBoss", out var keeper) ? keeper.Type : -1;
    }

    public override void Load()
    {
        Main.OnPreDraw += Prepare;
        Main.OnResolutionChanged += Resized;
        Main.OnRenderTargetsReleased += Invalidate;
    }

    private static void Resized(Vector2 size) => Invalidate();
    private static void DeviceReset(object? sender, EventArgs args) => Invalidate();
    private static void Invalidate() => invalidate = true;

    private static void RefreshPacks()
    {
        if (Environment.TickCount64 < nextCheck) return;
        nextCheck = Environment.TickCount64 + 1500;
        Packs.Clear();
        if (Main.AssetSourceController?.ActiveResourcePackList is { } list)
            foreach (var pack in list.EnabledPacks) {
                // Infernum's display name has a different color tag on every letter.
                if (pack.FileName == "2984690452") Packs.Add("Calamity Infernum Music Pack V3");
                else if (PackNames.Contains(pack.Name, StringComparer.OrdinalIgnoreCase)) Packs.Add(pack.Name);
            }
        colored = coloredMod || Packs.Contains("Boss Colored Relics");
    }

    internal static object Relic() => !Main.dedServ && colored && !GraphicsCapabilities.SafeBoot
        ? (relic ??= ModContent.Request<Texture2D>("IEoL/Assets/ColoredRelic")).Value : false;

    private static void Prepare(GameTime time)
    {
        if (Main.dedServ) return;
        var current = Main.instance.GraphicsDevice;
        if (device != current) {
            if (device != null) device.DeviceReset -= DeviceReset;
            device = current;
            device.DeviceReset += DeviceReset;
            Invalidate();
        }
        bool active = Main.hasFocus && !current.IsDisposed && current.GraphicsDeviceStatus == GraphicsDeviceStatus.Normal;
        bool menu = Main.gameMenu && MenuLoader.CurrentMenu is BlackHoleModMenu && !GraphicsCapabilities.SafeBoot;
        if (invalidate || wasActive != active || inMenu != menu) {
            BlackHoleRenderer.Reset();
            wasActive = active;
            inMenu = menu;
            invalidate = false;
        }
        if (!active) return;
        RefreshPacks();
        // Never capture the world or bind a target inside another mod's pass.
        // Lights, Daybreak and Luminance retain their own target lifetimes.
        if (menu && subworld.Length == 0 && current.GetRenderTargets().Length == 0) BlackHoleRenderer.Prepare(current);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;
        if (Main.GameUpdateCount % 30 == 0 && currentSubworld != null) {
            var next = currentSubworld();
            if (next != subworld) { subworld = next; Invalidate(); }
        }
        bool keeper = false;
        skyBusy = subworld.Length != 0;
        foreach (var npc in Main.ActiveNPCs) {
            if (npc.type == keeperType) keeper = true;
            else if (npc.boss || npc.ModNPC?.Mod.Name is "InfernumMode" or "NoxusBoss") skyBusy = true;
        }
        eclipse = MathHelper.Lerp(eclipse, keeper && !skyBusy && !GraphicsCapabilities.SafeBoot ? 1f : 0f, .04f);
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (Main.gameMenu || eclipse < .005f || skyBusy) return;
        // Blend only the background, preserving projectile and tile lighting.
        backgroundColor = Color.Lerp(backgroundColor, new Color(48, 23, 58), eclipse * (external ? .18f : .54f));
    }

    public override void OnWorldUnload()
    {
        subworld = "";
        eclipse = 0;
        skyBusy = false;
        Invalidate();
    }

    public override void Unload()
    {
        Main.OnPreDraw -= Prepare;
        Main.OnResolutionChanged -= Resized;
        Main.OnRenderTargetsReleased -= Invalidate;
        if (device != null) device.DeviceReset -= DeviceReset;
        device = null;
        currentSubworld = null;
        relic = null;
        Packs.Clear();
        BlackHoleRenderer.Reset();
    }
}
