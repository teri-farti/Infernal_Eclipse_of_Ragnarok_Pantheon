using System.Diagnostics;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using Terraria.UI;
using Terraria.GameContent.UI.Chat;

namespace IEoOC.Compatibility;

// Match local publishers, never words in a chat line. Servers, commands and
// player chat can legitimately contain the same text in any language.
[Autoload(Side = ModSide.Client)]
public sealed class WorldEntryChat : ModSystem
{
    // Ragnarok schedules StartText up to 3600 ticks after player entry.
    // Existing saves keep their own config when the launcher installs an update.
    private const int EntryWindow = 1800, RagnarokWindow = 3900;
    private int remaining;
    private Action<GameTime>? configTip;
    private object? ui;
    private FieldInfo? keyPrompt;

    public override void Load()
    {
        On_RemadeChatMonitor.AddNewMessage += Add;
        On_InGameNotificationsTracker.AddNotification += Notify;
    }

    public override void PostSetupContent()
    {
        if (SafeBootGuard.Safe || !ModLoader.TryGetMod("Redemption", out var redemption) ||
            redemption.Version is not { Major: 0, Minor: 8, Build: 0, Revision: 5080 or 5090 or 5100 }) return;

        // Redemption registers its own full-screen layer after IEoOC. Follow
        // its native opt-out branch without changing the saved config, any
        // other HUD layers, or the delivery of real network errors.
        SafeDetourManager.Add("Compatibility/RedemptionMPNotice", () => {
            var type = redemption.Code.GetType("Redemption.RedeSystem", true)!;
            var method = type.GetMethod("ModifyInterfaceLayers", [typeof(List<GameInterfaceLayer>)])!;
            return new ILHook(method, il => {
                var c = new ILCursor(il);
                c.GotoNext(MoveType.After,
                    i => i.Operand is Mono.Cecil.FieldReference { Name: "DisableMPWarning" },
                    i => i.OpCode == OpCodes.Brtrue || i.OpCode == OpCodes.Brtrue_S);
                var after = (ILLabel)c.Prev!.Operand;
                int start = c.Index;
                c.GotoNext(i => i.MatchLdstr("Redemption: MP Warning"));
                if (after.Target == null || c.Index >= il.Body.Instructions.IndexOf(after.Target))
                    throw new InvalidProgramException("Changed Redemption warning layer");
                c.Index = start;
                c.Emit(OpCodes.Br, after);
            }).Dispose;
        });
    }

    public override void Unload()
    {
        OnWorldUnload();
        On_RemadeChatMonitor.AddNewMessage -= Add;
        On_InGameNotificationsTracker.AddNotification -= Notify;
    }

    public override void OnWorldLoad()
    {
        remaining = RagnarokWindow;
        // The WotG help screen bypasses both chat and the notification tracker.
        // Leave the player's photosensitivity and graphics settings intact.
        if (configTip == null && ModLoader.TryGetMod("NoxusBoss", out var gods)) {
            var draw = gods.Code.GetType("NoxusBoss.Core.Graphics.UI.AnnoyingConfigMessageSystem")?
                .GetMethod("DrawAnimationWrapper", BindingFlags.Static | BindingFlags.NonPublic |
                    BindingFlags.Public, [typeof(GameTime)]);
            if (draw?.ReturnType == typeof(void)) {
                configTip = draw.CreateDelegate<Action<GameTime>>();
                Main.OnPostDraw -= configTip;
            }
        }
        // ImproveGame checks this once, in its delayed UI setup coroutine.
        if (keyPrompt == null && ModLoader.TryGetMod("ImproveGame", out var qol)) {
            var type = qol.Code.GetType("ImproveGame.Common.Configs.UIConfigs");
            var instance = type?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static |
                BindingFlags.NonPublic)?.GetValue(null);
            var flag = type?.GetField("FckKeybindPopup");
            if (instance != null && flag?.GetValue(instance) is false) {
                ui = instance;
                keyPrompt = flag;
                flag.SetValue(instance, true);
            }
        }
    }

    private void RestorePrompt()
    {
        keyPrompt?.SetValue(ui, false);
        keyPrompt = null;
        ui = null;
    }

    public override void OnWorldUnload()
    {
        remaining = 0;
        RestorePrompt();
        if (configTip != null) Main.OnPostDraw += configTip;
        configTip = null;
    }

    private void Notify(On_InGameNotificationsTracker.orig_AddNotification orig, IInGameNotification notice)
    {
        var type = notice.GetType();
        if (remaining > RagnarokWindow - EntryWindow && (type.Namespace == "InfernalEclipseAPI.Content.UI.Notificatons" ||
            type.FullName is "FargowiltasCrossmod.Content.Calamity.UI.InfernumNotification" or
                "ThrowerUnification.Content.UI.BalancingNotification" or
                "FargowiltasSouls.Content.UI.NoDLCNotification" or
                "FargowiltasSouls.Content.UI.NoMusicNotification")) {
            Mod.Logger.Debug($"World entry panel: {type.Name}");
            return;
        }
        orig(notice);
    }

    public override void PostUpdateEverything()
    {
        if (remaining > 0 && --remaining == RagnarokWindow - 120) RestorePrompt();
    }

    private void Add(On_RemadeChatMonitor.orig_AddNewMessage orig, RemadeChatMonitor chat,
        string text, Color color, int widthLimit)
    {
        if ((remaining > 0 || Main.netMode == NetmodeID.MultiplayerClient && color == Color.Red) &&
            IsEntryNotice(remaining > RagnarokWindow - EntryWindow)) {
            Mod.Logger.Debug($"World entry notice: {text}");
            return;
        }
        orig(chat, text, color, widthLimit);
    }

    private static bool IsEntryNotice(bool joining)
    {
        // Only inspect messages during login, never scan a stack on a game tick.
        var trace = new StackTrace(false);
        for (int i = 1; i < trace.FrameCount; ++i) {
            var method = trace.GetFrame(i)?.GetMethod();
            var owner = method?.DeclaringType?.FullName;
            // Vault may time out after the login window. Its own Warn log and
            // all network recovery logic still run after the chat callback.
            if (owner == "InnoVault.GameSystem.VaultLoadingProgress" &&
                method?.Name is "EmitTimeoutWarning" or "Tick") return true;
            if (owner == "RagnarokMod.Utils.RagnarokModPlayer" && method?.Name == "HandleTextChatMessages") return true;
            if (!joining) continue;
            if (owner == "MagicStorage.StoragePlayer" && method?.Name == "PreUpdate" ||
                owner == "InfernumMode.Core.GlobalInstances.Players.MultiplayerWarningPlayer" ||
                method?.Name == "HandleTextChatMessages" && owner == "CalamityMod.CalPlayer.CalamityPlayer") return true;
            if (method?.Name == "OnEnterWorld" && owner is
                "FixedAchievements.Common.FAMod.FixedAchievementsPlayer" or
                "InfernalEclipseAPI.Core.Players.InfernalPlayer" or "SOTS.SOTSPlayer" or
                "FargowiltasSouls.Core.ModPlayers.FargoSoulsPlayer" or "Redemption.Globals.Players.RedePlayer" or
                "WHummusMultiModBalancing.ScalingWarningMessage" or "TerrariaAmbience.Content.Players.AmbientPlayer" or
                "ThoriumRework.ThoriumPlayer") return true;
        }
        return false;
    }
}
