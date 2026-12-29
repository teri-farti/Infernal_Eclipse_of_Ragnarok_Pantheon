using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace IEoOC.Compatibility.CrashFixes;

internal static class WorkshopSetup
{
    internal static void Install()
    {
        // SOTS draws the dirt separately at a fractional camera position. Match
        // TileDrawing.DrawSingleTile's pixel origin for the peanut overlay.
        if (!Main.dedServ && ModLoader.TryGetMod("SOTS", out var sots) &&
            sots.Version == new Version(0, 25, 1, 10))
            SafeDetourManager.Add("Client/SotsPeanutGround", () => {
                var draw = sots.Code.GetType("SOTS.Items.PeanutOreTile", true)!
                    .GetMethod(nameof(ModTile.PreDraw), [typeof(int), typeof(int), typeof(Microsoft.Xna.Framework.Graphics.SpriteBatch)])!;
                return new ILHook(draw, il => {
                    var c = new ILCursor(il);
                    c.GotoNext(i => i.MatchCall<Vector2>("get_Zero"), i => i.MatchLdcI4(0),
                        i => i.MatchCall("SOTS.SOTSTile", "DrawSlopedGlowMask"));
                    c.Remove();
                    c.EmitDelegate<Func<Vector2>>(() => {
                        Vector2 camera = Main.Camera.UnscaledPosition;
                        return Main.screenPosition - new Vector2((int)camera.X, (int)camera.Y);
                    });
                }).Dispose;
            });

        // WotG can place a sound source above the map during a boss intro.
        // Skip that occlusion ray only. The sound itself can still play.
        if (!Main.dedServ && ModLoader.TryGetMod("TerrariaAmbience", out var audio) &&
            audio.Version == new Version(0, 3, 7, 1))
            SafeDetourManager.Add("Client/AmbienceWorldBounds", () => {
                var ray = audio.Code.GetType("TerrariaAmbience.Sounds.SoundFilters.SoundFilterSystem", true)!
                    .GetMethod("TileLine", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
                if (ray.ReturnType != typeof(void) || ray.GetParameters() is not
                    [{ ParameterType: var a }, { ParameterType: var b }, _] || a != typeof(Point) || b != typeof(Point))
                    throw new InvalidProgramException("Changed TerrariaAmbience occlusion ray");
                return new ILHook(ray, il => {
                    var c = new ILCursor(il);
                    var start = c.Next!;
                    c.Emit(OpCodes.Ldarg_0);
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Func<Point, Point, bool>>(static (from, to) =>
                        Terraria.WorldGen.InWorld(from.X, from.Y, 1) && Terraria.WorldGen.InWorld(to.X, to.Y, 1));
                    c.Emit(OpCodes.Brtrue, start);
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });

        // SyncDisconnectedPlayer invokes mod callbacks before RemoteClient.Reset.
        // tML checks broadcasts, but a direct ModPacket.Send can still reach the
        // closed socket of that slot. Leave login, kicks and all live peers alone.
        if (Main.dedServ)
            SafeDetourManager.Add("Server/DisconnectedRecipient", () => {
                var send = typeof(ModPacket).GetMethod(nameof(ModPacket.Send), [typeof(int), typeof(int)])!;
                return new ILHook(send, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(MoveType.After, i => i.MatchCall<ModPacket>("Finish")) || c.Next == null)
                        throw new InvalidProgramException("Changed ModPacket.Send header");
                    var next = c.Next;
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Func<int, bool>>(slot => {
                        if (Main.netMode != NetmodeID.Server || (uint)slot >= Main.maxPlayers ||
                            Netplay.Clients[slot] is not { PendingTermination: true } peer || peer.IsConnected())
                            return false;
                        DiagnosticsLogger.Write($"PatchId=Server/DisconnectedRecipient skipped closed slot={slot}");
                        return true;
                    });
                    c.Emit(OpCodes.Brfalse, next);
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });

        if (!Main.dedServ && ModLoader.TryGetMod("ColoredFargoRelics", out var relics) &&
            relics.Version == new Version(0, 22) && ModLoader.TryGetMod("FargowiltasSouls", out var relicOwner) &&
            relicOwner.Version is { Major: 2, Minor: 0, Build: 0, Revision: 15 or 16 or 17 })
            SafeDetourManager.Add("Client/FargoRelicAssets", () => {
                var method = relics.Code.GetType("ColoredFargoRelics.CERSystem", true)!.GetMethod("PostSetupContent", Type.EmptyTypes)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    foreach (var category in new[] { "Items", "Tiles" }) {
                        if (!c.TryGotoNext(MoveType.After, i => i.MatchCallvirt<Mod>("GetContent")))
                            throw new InvalidProgramException("Missing relic enumeration");
                        // Original art remains active for new bosses without a coloured counterpart.
                        string Stem(string key) => category == "Tiles" && key.EndsWith("Tile", StringComparison.Ordinal)
                            ? key[..^4] : key;
                        c.EmitDelegate<Func<IEnumerable<ILoadable>, IEnumerable<ILoadable>>>(all =>
                            all.Where(x => x is ModType t && ModContent.HasAsset($"ColoredFargoRelics/Assets/{category}/{Stem(t.Name)}")));
                        if (!c.TryGotoNext(MoveType.After, i => i.MatchCallvirt<ModType>("get_Name")))
                            throw new InvalidProgramException("Missing relic asset name");
                        c.EmitDelegate<Func<string, string>>(Stem);
                    }
                }).Dispose;
            });

        if (ModLoader.TryGetMod("HomewardRagnarok", out var homeward) && homeward.Version == new Version(0, 9, 7) &&
            ModLoader.TryGetMod("FargowiltasSouls", out var fargo) && fargo.Version is { Major: 2, Minor: 0, Build: 0, Revision: 15 or 16 or 17 })
            SafeDetourManager.Add("Homeward/MutantSummon", () => {
                var method = homeward.Code.GetType("HomewardRagnarok.CompatRecipes", true)!.GetMethod("AddRecipes", Type.EmptyTypes)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdstr("AbominationnVoodooDoll"),
                        i => i.Operand is Mono.Cecil.MethodReference { Name: "Find" }))
                        throw new InvalidProgramException("Homeward summon lookup changed");
                    c.Next!.Operand = "MutantsCurse";
                }).Dispose;
            });

        if (ModLoader.TryGetMod("CalamityRuTranslate", out var ru) && ru.Version is { Major: 3, Minor: 2, Build: 1, Revision: 165 or 166 })
            SafeDetourManager.Add("Ru/ArmorPreview", () => {
                var type = ru.Code.GetType("CalamityRuTranslate.Core.ArmorSetBonusPreview.ArmorSetBonusPreviewSystem", true)!;
                var method = type.GetMethod("AddSetBonusForItem", BindingFlags.Static | BindingFlags.NonPublic)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdsfld(type, "ArmorSetBonuses")))
                        throw new InvalidProgramException("Armor preview changed");
                    var field = (Mono.Cecil.FieldReference)c.Next!.Operand;
                    c.Index = 0;
                    var first = c.Next!;
                    c.Emit(OpCodes.Ldsfld, field);
                    c.Emit(OpCodes.Brtrue, first);
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });

        if (Main.dedServ && ModLoader.TryGetMod("FixedAchievements", out var achievements) &&
            achievements.Version == new Version(1, 5, 2))
            SafeDetourManager.Add("Server/AchievementListener", () => {
                var method = achievements.GetType().GetMethod("Load", Type.EmptyTypes)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdarg(0), i => i.MatchCall(achievements.GetType(), "RegisterAchievementHook")))
                        throw new InvalidProgramException("Achievement listener changed");
                    c.RemoveRange(2);
                }).Dispose;
            });

        if (ModLoader.TryGetMod("CalamityCrossmodVulnerabilities", out var compatibility) &&
            compatibility.Version == new Version(1, 3))
            SafeDetourManager.Add("Vulnerabilities/NpcNames", () => {
                var type = compatibility.Code.GetType("CalamityCrossmodVulnerabilities.GlobalVulnerabilities", true)!;
                return new ILHook(type.GetMethod("SetDebuffVulnerability")!, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.Operand is Mono.Cecil.MethodReference { Name: "TryFind" },
                        i => i.MatchPop())) throw new InvalidProgramException("Expected unguarded NPC lookup");
                    var resume = c.Next!.Next.Next;
                    c.Index++;
                    c.Remove();
                    c.Emit(OpCodes.Brtrue, resume);
                    c.Emit(OpCodes.Ret);
                    c.Index = 0;
                    c.Emit(OpCodes.Ldarg_1);
                    c.Emit(OpCodes.Ldarg_2);
                    c.EmitDelegate<Func<Mod, string, string>>((mod, key) => (mod.Name, key) switch {
                        ("FargowiltasSouls", "LifeChallenger") => "Lifelight",
                        ("ThoriumMod", "TheGrandThunderBirdv2") => "TheGrandThunderBird",
                        ("ThoriumMod", "QueenJelly") => "QueenJellyfish",
                        ("ThoriumMod", "TheBuriedWarrior") => "BuriedChampion",
                        ("ThoriumMod", "ThePrimeScouter") => "StarScouter",
                        ("ThoriumMod", "FallenDeathBeholder") => "FallenBeholder",
                        ("ThoriumMod", "FallenDeathBeholder2") => "FallenBeholder2",
                        ("ThoriumMod", "Abyssion") => "ForgottenOne",
                        ("ThoriumMod", "AbyssionCracked") => "ForgottenOneCracked",
                        ("ThoriumMod", "AbyssionReleased") => "ForgottenOneReleased",
                        _ => key
                    });
                    c.Emit(OpCodes.Starg, il.Method.Parameters[2]);
                }).Dispose;
            });
        if (Main.dedServ && ModLoader.TryGetMod("Redemption", out var arena) && arena.Version == new Version(0, 8, 0, 5090))
            SafeDetourManager.Add("Server/RedemptionArena", () => {
                var method = arena.Code.GetType("Redemption.Globals.ArenaSystem", true)!.GetMethod("SendSyncArena",
                    BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.Operand is Mono.Cecil.MethodReference { Name: "GetPacket", DeclaringType.FullName: "Redemption.Redemption" }))
                        throw new InvalidProgramException("Arena packet creation changed");
                    c.Index = 0;
                    var first = c.Next!;
                    c.EmitDelegate<Func<bool>>(() => arena.NetID >= 0);
                    c.Emit(OpCodes.Brtrue, first);
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });
        if (Main.dedServ && ModLoader.TryGetMod("Redemption", out var red) &&
            red.Version == new Version(0, 8, 0, 5090)) {
            SafeDetourManager.Add("Server/RedemptionDialogue", () => {
                var type = red.Code.GetType("Redemption.UI.ChatUI.ChatUISystem", true)!;
                return new ILHook(type.GetMethod("PreUpdateEntities", Type.EmptyTypes)!, il => {
                    // ChatUISystem.Load initializes the dialogue queue on a server. UISystem
                    // itself only exists on clients. Keep the queue count check and update loop.
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdsfld<Main>(nameof(Main.dedServ))) ||
                        !c.TryGotoNext(i => i.OpCode == OpCodes.Call && i.Operand is Mono.Cecil.GenericInstanceMethod {
                            Name: "IsActive", DeclaringType.FullName: "Redemption.Globals.UI.UISystem",
                            Parameters.Count: 0, ReturnType.FullName: "System.Boolean"
                        } m && m.GenericArguments.Single().FullName == "Redemption.UI.ChatUI.ChatUI") ||
                        !il.Body.Instructions.Any(i => i.MatchLdsfld("Redemption.UI.ChatUI.ChatUI", "Dialogue")))
                        throw new InvalidProgramException("Unknown dialogue update");
                    c.Next!.OpCode = OpCodes.Ldc_I4_1;
                    c.Next.Operand = null;
                }).Dispose;
            });
            SafeDetourManager.Add("Server/RedemptionPlayerTarget", () => {
                var type = red.Code.GetType("Redemption.Globals.Hooks.PlayerTarget", true)!;
                return new ILHook(type.GetMethod("Unload", Type.EmptyTypes)!, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdsfld(type, "PlayerIndexLookup")))
                        throw new InvalidProgramException("PlayerTarget cleanup changed");
                    c.Index = 0;
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });
        }
        if (Main.dedServ && ModLoader.TryGetMod("TerrariaAmbience", out var ambience) &&
            ambience.Version == new Version(0, 3, 7, 1)) {
            SafeDetourManager.Add("Server/AmbienceSoundFilter", () => {
                var type = ambience.Code.GetType("TerrariaAmbience.Sounds.SoundFilters.SoundFilterSystem", true)!;
                return new ILHook(type.GetMethod("PostUpdateEverything", Type.EmptyTypes)!, il => {
                    // This tick only projects the listener through GameViewMatrix and updates
                    // reverb. The dedicated server has no camera, even with nonzero soundVolume.
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdsfld<Main>(nameof(Main.soundVolume))) ||
                        !c.TryGotoNext(i => i.MatchCall(type, "UpdateReverbParams")))
                        throw new InvalidProgramException("Ambience listener changed");
                    c.Index = 0;
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });
            SafeDetourManager.Add("Server/AmbienceTrackRestore", () => {
                var type = ambience.Code.GetType("TerrariaAmbience.Common.Systems.RemoveDefaultWindAndRainSystem", true)!;
                var method = type.GetMethod("Unload", Type.EmptyTypes)!;
                return new ILHook(method, il => {
                    // Load does not capture audio tracks on a dedicated server.
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdsfld<Main>(nameof(Main.audioSystem))))
                        throw new InvalidProgramException("Ambience audio restore changed");
                    c.Index = 0;
                    c.Emit(OpCodes.Ret);
                }).Dispose;
            });
        }

        if (ModLoader.TryGetMod("InfernalEclipseAPI", out var api) && api.Version == new Version(0, 10, 8, 2) &&
            ModLoader.TryGetMod("FargowiltasSouls", out var souls) && souls.Version is { Major: 2, Minor: 0, Build: 0, Revision: 15 or 16 or 17 })
            SafeDetourManager.Add("Infernum/LifelightCard", () => {
                var method = api.Code.GetType("InfernalEclipseAPI.Core.Systems.ModIntegrationsSystem", true)!
                    .GetMethod("AddInfernumCards", BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    // The second string is the card's translation key and must stay unchanged.
                    if (!c.TryGotoNext(i => i.MatchLdstr("LifeChallenger"),
                        i => i.Operand is Mono.Cecil.MethodReference { Name: "Find" }))
                        throw new InvalidProgramException("Lifelight NPC lookup changed");
                    c.Next!.Operand = "Lifelight";
                }).Dispose;
            });

        // The Avatar also targets NPCs. Such a target is valid in Terraria
        // but cannot be used to index Main.player in the relic teleport check.
        if (ModLoader.TryGetMod("InfernalEclipseAPI", out api) && api.Version == new Version(0, 10, 8, 2)
            && ModLoader.HasMod("NoxusBoss"))
            SafeDetourManager.Add("Compatibility/AvatarRelicTarget", () => {
                var relic = api.Code.GetType("InfernalEclipseAPI.Common.GlobalNPCs.InfernalRelics.WrathInfernalRelics", true)!;
                var method = relic.GetMethod("PreAI", [typeof(NPC)])!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(MoveType.After, i => i.MatchCallvirt<NPC>("get_HasValidTarget")) ||
                        c.Next?.OpCode.Code is not (Code.Brfalse or Code.Brfalse_S) ||
                        !il.Instrs.Any(i => i.MatchLdfld<NPC>("target")))
                        throw new InvalidProgramException("Changed Avatar teleport check");
                    c.Emit(OpCodes.Ldarg_1);
                    c.EmitDelegate<Func<bool, NPC, bool>>(static (valid, npc) =>
                        valid && (uint)npc.target < Main.maxPlayers);
                }).Dispose;
            });

        if (!ModLoader.TryGetMod("CalamityMod", out var cal) || cal.Version != new Version(2, 2, 4)) return;
        foreach (var (name, version, path) in new[] {
            ("CatalystMod", new Version(1, 1, 8), "CatalystMod.CatalystMod"),
            ("FargowiltasCrossmod", new Version(1, 3, 0, 2), "FargowiltasCrossmod.Core.Calamity.Systems.CalDLCCompatibilityMisc")
        }) {
            if (!ModLoader.TryGetMod(name, out var owner) || owner.Version != version) continue;
            SafeDetourManager.Add("AutoCooldowns/" + name, () => {
                var method = owner.Code.GetType(path, true)!.GetMethod("PostSetupContent", Type.EmptyTypes)!;
                return new ILHook(method, il => {
                    var c = new ILCursor(il);
                    if (!c.TryGotoNext(i => i.MatchLdstr("RegisterModCooldowns")) ||
                        !c.TryGotoNext(i => i.MatchCallvirt<Mod>(nameof(Mod.Call)), i => i.MatchPop()))
                        throw new InvalidProgramException("Cooldown registration changed");
                    c.Remove();
                    c.EmitDelegate<Func<Mod, object[], object?>>((target, args) =>
                        target == cal && args is ["RegisterModCooldowns", Mod source] && source == owner
                            ? null : target.Call(args));
                }).Dispose;
            });
        }
    }
}
