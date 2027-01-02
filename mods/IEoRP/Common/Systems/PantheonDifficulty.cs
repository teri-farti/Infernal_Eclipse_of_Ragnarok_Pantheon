using CalamityMod.Systems;
using CalamityMod.UI.ModeIndicator;
using CalamityMod.World;
using MonoMod.RuntimeDetour;
using ReLogic.Content;
using System.Reflection;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.ModLoader.IO;

namespace IEoRP.Common.Systems;

[ExtendsFromMod("CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
public sealed class PantheonDifficulty : DifficultyMode
{
    internal static LocalizedText Text(string key) => Language.GetText($"Mods.IEoRP.PantheonMode.{key}");
    public override LocalizedText Name => Text("Name");
    public override LocalizedText ShortDescription => Text("Summary");
    public override LocalizedText ExpandedDescription => Text("Details");
    public override Color ChatTextColor => new(255, 166, 68);
    public override SoundStyle ActivationSound => new("IEoRP/Assets/Sounds/PantheonAwakening") {
        Volume = .82f, MaxInstances = 1
    };
    public override int BackBoneGameModeID => Main.getGoodWorld ? 1 : 2;
    public override float DifficultyScale => 1f;
    public override Asset<Texture2D> Texture => ModContent.Request<Texture2D>("IEoRP/Assets/Menu/PantheonMode");
    public override Asset<Texture2D> TextureDisabled => ModContent.Request<Texture2D>("IEoRP/Assets/Menu/PantheonModeOff");
    public override Asset<Texture2D> OutlineTexture => ModContent.Request<Texture2D>("IEoRP/Assets/Menu/PantheonModeOutline");
    public override bool IsBasedOn(DifficultyMode mode) => mode.GetType().Name is
        "MasterDifficulty" or "DeathDifficulty" or "RevengeanceDifficulty" or "InfernumDifficulty" or
        "RagnarokDifficulty" or "EternityRevDifficulty" or "MasoDeathDifficulty";
    public override bool Enabled {
        get => PantheonWorld.Active;
        set => PantheonWorld.SetMode(value);
    }
}

[ExtendsFromMod("CalamityMod", "FargowiltasSouls", "FargowiltasCrossmod", "InfernalEclipseAPI", "InfernumMode", "RagnarokMod")]
public sealed class PantheonWorld : ModSystem
{
    private const string Key = "PantheonDifficulty";
    internal static bool Active { get; private set; }
    internal static EclipseChoice Creating;
    private static readonly FieldInfo MenuOpen = typeof(ModeIndicatorUI).GetField("menuOpen", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly FieldInfo JourneyTier = typeof(DifficultyModeSystem).GetField("_newGameModeID", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly ulong[] NextRequest = new ulong[Main.maxPlayers];
    private readonly List<IDisposable> hooks = new();
    private delegate void Change(DifficultyMode mode, bool broadcast);
    private delegate void SwitchHook(Change orig, DifficultyMode mode, bool broadcast);

    public override void PostSetupContent()
    {
        PantheonRules.Install(hooks);
        DifficultyModeSystem.Difficulties.Add(GetInstance<PantheonDifficulty>());
        DifficultyModeSystem.CalculateDifficultyData();
        hooks.Add(new Hook(typeof(ModeIndicatorUI).GetMethod(nameof(ModeIndicatorUI.SwitchToDifficulty))!,
            (SwitchHook)Switch));
        PantheonRequest.Receive = Receive;
        if (!Main.dedServ) PantheonCreation.Install();
    }

    public override void Unload()
    {
        PantheonRequest.Receive = null;
        for (int i = hooks.Count - 1; i >= 0; --i) hooks[i].Dispose();
        hooks.Clear();
    }

    private static bool Locked()
    {
        ModeIndicatorUI.GetLockStatus(out _, out bool locked);
        if (locked) return true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss && !npc.friendly) return true;
        return false;
    }

    // Only the server commits transitions. The native selector sends a different packet
    // and invokes every intermediate difficulty setter, some of which broadcast again.
    private static void Switch(Change orig, DifficultyMode mode, bool broadcast)
    {
        bool entering = mode is PantheonDifficulty;
        if (!Active && !entering) {
            orig(mode, broadcast);
            return;
        }
        if (Active == entering || Locked()) return;
        if (Main.netMode == NetmodeID.MultiplayerClient) {
            if (!broadcast) return;
            var packet = GetInstance<PantheonWorld>().Mod.GetPacket();
            packet.Write(PantheonRequest.Packet);
            packet.Write(Active);
            packet.Write(mode.FullName);
            packet.Send();
            MenuOpen.SetValue(null, false);
            return;
        }
        if (Main.netMode == NetmodeID.Server && !broadcast) return;
        if (entering) {
            SetMode(true);
            if (!Main.dedServ) {
                MenuOpen.SetValue(null, false);
                SoundEngine.PlaySound(mode.ActivationSound);
                Main.NewText(mode.Name.Value, mode.ChatTextColor);
            }
            else ChatHelper.BroadcastChatMessage(NetworkText.FromKey(mode.Name.Key), mode.ChatTextColor);
        }
        else {
            // Calamity turns off the top tier first, then applies the selected tier.
            orig(mode, false);
        }
        PantheonProgressionSystem.Sync();
    }

    private static void Receive(BinaryReader reader, int sender)
    {
        // tML shares the whole MessageBuffer between packets. The bounded UTF-8
        // name written by BinaryWriter has its own one-byte length prefix.
        int previous = reader.ReadByte();
        int length = reader.ReadByte();
        if (length is 0 or >= 128) return;
        string name = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(length));
        if (previous != (Active ? 1 : 0) || Main.player[sender].dead || Main.GameUpdateCount < NextRequest[sender]) return;
        NextRequest[sender] = Main.GameUpdateCount + 30;
        var mode = DifficultyModeSystem.Difficulties.Find(d => d.FullName == name);
        if (mode == null || (mode is PantheonDifficulty) == Active) return;
        if (mode.GetForTheWorthyDisplay == (Main.getGoodWorld
            ? DifficultyMode.FTWDisplayMode.NotForTheWorthy : DifficultyMode.FTWDisplayMode.OnlyForTheWorthy)) return;
        ModeIndicatorUI.SwitchToDifficulty(mode, true);
    }

    internal static void SetMode(bool value)
    {
        if (!value && !Active) return;
        Active = value;
        if (value) {
            int tier = Main.getGoodWorld ? 1 : 2;
            if (Main.GameMode != GameModeID.Creative) Main.GameMode = tier;
            else if (Main.netMode != NetmodeID.MultiplayerClient) {
                JourneyTier.SetValue(null, tier);
                DifficultyModeSystem.AlignJourneyDifficultySlider();
            }
            CalamityWorld.revenge = CalamityWorld.death = true;
        }
        PantheonRules.Apply(value);
    }

    public override void ClearWorld()
    {
        if (Active) PantheonRules.ReleaseVanilla();
        Active = false;
        Array.Clear(NextRequest);
    }

    public override void OnWorldUnload()
    {
        ClearWorld();
        Creating = EclipseChoice.None;
    }

    private static void ApplyCreationChoice()
    {
        if (Creating == EclipseChoice.Pantheon) SetMode(true);
        else if (Creating is EclipseChoice.Infernum or EclipseChoice.Ragnarok) {
            bool master = Creating == EclipseChoice.Ragnarok;
            Main.GameMode = master ? GameModeID.Master : GameModeID.Expert;
            CalamityWorld.revenge = true;
            CalamityWorld.death = master;
            PantheonRules.SelectStandalone(master);
        }
    }

    public override void PreWorldGen() => ApplyCreationChoice();

    public override void PostWorldGen()
    {
        ApplyCreationChoice();
        Creating = EclipseChoice.None;
    }

    public override void SaveWorldHeader(TagCompound tag)
    {
        if (Active) tag[Key] = true;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Active) tag[Key] = true;
    }

    public override void LoadWorldData(TagCompound tag) => Active = tag.GetBool(Key);

    public override void PostWorldLoad()
    {
        Creating = EclipseChoice.None;
        if (Active) SetMode(true);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Active);
        writer.Write(PantheonRules.Infernum);
    }

    public override void NetReceive(BinaryReader reader)
    {
        bool wasActive = Active;
        Active = reader.ReadBoolean();
        bool infernum = reader.ReadBoolean();
        if (Active) {
            SetMode(true);
            if (!wasActive && !Main.gameMenu && Main.LocalPlayer.active)
                SoundEngine.PlaySound(GetInstance<PantheonDifficulty>().ActivationSound);
        }
        else {
            if (wasActive) PantheonRules.ReleaseVanilla();
            // A new client can join an Infernum or Ragnarok world directly.
            // WorldSaveSystem persists Infernum to disk but has no NetSend.
            PantheonRules.Infernum = infernum;
        }
    }

    public override void PreUpdateEntities()
    {
        if (Active && (!PantheonRules.Complete || !CalamityWorld.death || !CalamityWorld.revenge))
            SetMode(true);
    }
}
