using System.Threading.Tasks;
using Terraria.ModLoader.IO;

namespace IEoRP.Common.Systems;

public sealed class PantheonProgressionSystem : ModSystem
{
    private static int[]? bossTypes, summons;
    internal static int[] BossTypes => bossTypes ??= [NPCType<PantheonBoss>(), NPCType<CinderAnchor>(), NPCType<TideAnchor>(), NPCType<AstralAnchor>()];
    internal static int[] Summons => summons ??= [ItemType<PantheonEclipseCore>(), ItemType<CinderKey>(), ItemType<TideKey>(), ItemType<AstralKey>()];
    internal static readonly HashSet<string> Defeated = new();
    private static byte flags;
    private static bool firstSummon;
    private static (Player Player, Task<bool> Backup)? pending;
    private static long next;
    internal static bool Downed(int tier) => (flags & (1 << tier)) != 0;
    internal static void Win(int tier) { flags |= (byte)(1 << tier); Sync(); }
    internal static void Sync()
    {
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }

    internal static void Cancel()
    {
        pending = null;
        AnchorTelemetry.Stop(silent: true);
    }

    internal static bool Available(int tier)
    {
        if (pending.HasValue || !Main.dedServ && Main.gameMenu) return false;
        foreach (var n in Main.ActiveNPCs) if (n.boss) return false;
        return tier switch {
            0 => NPC.downedMoonlord && CrossModRefs.Active.All(s => s.BossType > 0),
            1 => NPC.downedBoss3,
            2 => NPC.downedPlantBoss,
            3 => NPC.downedAncientCultist,
            _ => false
        };
    }

    internal static void Request(Player player, int tier)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)tier > 3 || !player.active || player.dead || player.ghost || Environment.TickCount64 < next) return;
        // The codex may be held instead of an anchor key. Validate inventory
        // and progression on the server, just like a direct key use.
        if (!(tier == 0 ? player.HeldItem.type == Summons[0] : player.HasItem(Summons[tier])) || !Available(tier)) return;
        next = Environment.TickCount64 + 2000;
        if (tier == 0 && !firstSummon) {
            pending = (player, (Task<bool>)CrossModRefs.Engine.Call("Snapshot", "PantheonEclipseCore", player.whoAmI));
            return;
        }
        Spawn(player, tier);
    }

    public override void PostUpdateEverything()
    {
        if (pending is not { } job || !job.Backup.IsCompleted) return;
        pending = null;
        var player = job.Player;
        if (!player.active || player.dead || player.ghost || (uint)player.whoAmI >= Main.maxPlayers ||
            Main.player[player.whoAmI] != player) return;
        if (!job.Backup.IsCompletedSuccessfully || !job.Backup.Result) {
            if (Main.netMode == NetmodeID.Server)
                Terraria.Chat.ChatHelper.SendChatMessageToClient(NetworkText.FromKey("Mods.IEoOC.BackupFailed"), Color.Orange, player.whoAmI);
            else Main.NewText(Language.GetTextValue("Mods.IEoOC.BackupFailed"));
            return;
        }
        if (player.HasItem(Summons[0]) && Available(0)) Spawn(player, 0);
    }

    private static void Spawn(Player player, int tier)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int key = Summons[tier];
        var item = player.inventory.FirstOrDefault(i => i.type == key && !i.IsAir) ?? player.HeldItem;
        int slot = NPC.NewNPC(player.GetSource_ItemUse(item), (int)player.Center.X, (int)player.Center.Y - 350,
            BossTypes[tier], Target: player.whoAmI);
        if (slot >= Main.maxNPCs) return;
        if (tier == 0) {
            ((Encounter)Main.npc[slot].ModNPC).Encore = firstSummon;
            firstSummon = true;
        }
        Main.npc[slot].netUpdate = true;
        Sync();
    }

    public override void ClearWorld()
    {
        flags = 0;
        firstSummon = false;
        Defeated.Clear();
        next = 0;
        Cancel();
        AnchorTelemetry.Clear();
    }
    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        tag["flags"] = flags;
        tag["summoned"] = firstSummon;
        tag["defeated"] = Defeated.ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        flags = tag.GetByte("flags");
        firstSummon = tag.GetBool("summoned");
        Defeated.UnionWith(tag.GetList<string>("defeated"));
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(flags);
        writer.Write(firstSummon);
        writer.Write((ushort)Defeated.Count);
        foreach (var name in Defeated) writer.Write(name);
    }

    public override void NetReceive(BinaryReader reader)
    {
        flags = reader.ReadByte();
        firstSummon = reader.ReadBoolean();
        Defeated.Clear();
        int n = reader.ReadUInt16();
        for (int i = 0; i < n; i++) Defeated.Add(reader.ReadString());
    }
}
