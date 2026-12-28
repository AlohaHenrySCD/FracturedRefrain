using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed class TailorWorld : ModSystem
{
    private const string Key = nameof(DownedCrimsonTailor);
    public static bool DownedCrimsonTailor { get; private set; }
    private static int serial, received;
    private static Vector2? landing;
    private static int landingRetries;
    internal static Vector2 LastPillar;
    private static bool Tailor => NPC.AnyNPCs(ModContent.NPCType<CrimsonSeamTailor>());
    private static bool Moon => NPC.AnyNPCs(NPCID.MoonLordCore);

    public override void Load()
    {
        PacketHandler.Register(PacketType.CrimsonTailorRequest, ReceiveRequest);
        PacketHandler.Register(PacketType.CrimsonTailorRestore, ReceiveRestore);
    }

    public override void ClearWorld()
    {
        DownedCrimsonTailor = false;
        serial = received = 0;
        landing = null;
        landingRetries = 0;
        LastPillar = default;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // During single-player travel Current already names the destination. Save the
        // source flag, which is cleared on world change and only earned or loaded in the main world.
        if (DownedCrimsonTailor)
            tag[Key] = true;
    }

    public override void LoadWorldData(TagCompound tag) =>
        DownedCrimsonTailor = ShatteredFirmamentSystem.InMainWorld && tag.GetBool(Key);

    public override void NetSend(BinaryWriter writer) =>
        writer.Write(ShatteredFirmamentSystem.InMainWorld && DownedCrimsonTailor);

    public override void NetReceive(BinaryReader reader) => DownedCrimsonTailor = reader.ReadBoolean();

    private static bool Connected(int slot) => (uint)slot < Main.maxPlayers &&
        Netplay.Clients[slot] is { State: 10, PendingTermination: false };

    internal static bool Alive(Player p) => TailorRules.Living(p.active, p.dead, p.ghost, p.statLife) &&
        (Main.netMode != NetmodeID.Server || Connected(p.whoAmI));

    internal static Player Nearest(Vector2 point, float range = float.MaxValue)
    {
        Player closest = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Alive(p))
                continue;
            float distance = p.Distance(point);
            if (distance > range || (closest != null && distance == range))
                continue;
            closest = p;
            range = distance;
        }
        return closest;
    }

    // Time runs after NPC updates. Intercept before vanilla can decrement even a one-tick timer.
    public override void PreUpdateTime()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld)
            return;
        if (NPC.MoonLordCountdown <= 0)
        {
            landing = null;
            return;
        }

        switch (TailorRules.Countdown(NPC.MoonLordCountdown, DownedCrimsonTailor, NPC.downedMoonlord, Tailor, Moon))
        {
            case CountdownAction.Vanilla:
                // Vanilla targets the middle of the world. Keep the first landing at the fight.
                if (landing is Vector2 point && NPC.MoonLordCountdown == 1)
                    TryLanding(point);
                return;
            case CountdownAction.Intercept:
                Vector2 focus = NPC.MaxMoonLordCountdown == 3600 && LastPillar != default
                    ? LastPillar : new Vector2(Main.spawnTileX, Main.spawnTileY) * 16;
                Player target = Nearest(focus);
                // Keep the original retry window for a dead party or a full NPC pool.
                if ((target == null || !Spawn(target, true)) && NPC.MoonLordCountdown > 1)
                    return;
                LastPillar = default;
                break;
        }
        SetCountdown(0);
    }

    private static void TryLanding(Vector2 point)
    {
        if (!Moon && Nearest(point, TailorRules.Radius) is Player fighter)
        {
            // SpawnOnPlayer returns void and can announce an awakening even when the pool is full.
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (Main.npc[i].active)
                    continue;
                NPC.SpawnOnPlayer(fighter.whoAmI, NPCID.MoonLordCore);
                break;
            }
            if (!Moon && landingRetries > 0)
            {
                landingRetries--;
                // Vanilla decrements immediately after this hook. Never let it spawn a second core.
                SetCountdown(11);
                return;
            }
        }
        SetCountdown(0);
    }

    private static void SetCountdown(int ticks)
    {
        if (ticks > 0)
            NPC.MaxMoonLordCountdown = ticks;
        else
            landing = null;
        NPC.MoonLordCountdown = ticks;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.MoonlordHorror);
    }

    internal static bool CanRematch(Player p) =>
        ShatteredFirmamentSystem.InMainWorld && Alive(p) && !p.noItems && !p.CCed &&
        TailorRules.CanRematch(DownedCrimsonTailor, NPC.downedMoonlord,
            NPC.LunarApocalypseIsUp || NPC.MoonLordCountdown > 0, Tailor || Moon || NPC.AnyDanger());

    internal static void Request(Player p)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            PacketHandler.Request(PacketType.CrimsonTailorRequest);
        else if (CanRematch(p))
            Spawn(p, false);
    }

    private static void ReceiveRequest(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode != NetmodeID.Server || size != 1 || !Connected(sender))
            return;
        Player p = Main.player[sender];
        if (p.HeldItem.type == ModContent.ItemType<CrimsonShuttle>() && CanRematch(p))
            Spawn(p, false);
    }

    private static bool Spawn(Player p, bool chain)
    {
        int slot = NPC.NewNPC(p.GetSource_Misc(nameof(CrimsonSeamTailor)), (int)p.Center.X,
            (int)p.Center.Y - 240, ModContent.NPCType<CrimsonSeamTailor>(),
            ai1: -TailorRules.Intro, ai2: chain ? 1 : 0, ai3: ++serial, Target: p.whoAmI);
        if (slot >= Main.maxNPCs)
            return false;
        Main.npc[slot].netUpdate = true;
        return true;
    }

    internal static void Complete(bool chain, Vector2 center, int encounter)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld)
            return;
        DownedCrimsonTailor = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        if (!chain)
            return;

        foreach (Player p in Main.ActivePlayers)
        {
            if (!Alive(p) || p.Distance(center) > TailorRules.Radius)
                continue;
            Restore(p);
            if (Main.netMode == NetmodeID.Server)
            {
                ModPacket packet = ModContent.GetInstance<TailorWorld>().Mod.GetPacket();
                packet.Write((byte)PacketType.CrimsonTailorRestore);
                packet.Write(encounter);
                packet.Send(p.whoAmI);
            }
        }
        if (!Moon)
        {
            landing = center;
            landingRetries = 18;
            SetCountdown(60);
        }
    }

    private static void ReceiveRestore(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || size != 5 || Netplay.Connection.State != 10)
            return;
        int id = reader.ReadInt32();
        if (!TailorRules.AcceptRestore(size, id, received))
            return;
        received = id;
        if (Alive(Main.LocalPlayer))
            Restore(Main.LocalPlayer);
    }

    private static void Restore(Player p)
    {
        p.statLife = p.statLifeMax2;
        p.ClearBuff(BuffID.PotionSickness);
        p.potionDelay = 0;
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            NetMessage.SendData(MessageID.PlayerLifeMana, number: p.whoAmI);
            NetMessage.SendData(MessageID.PlayerBuffs, number: p.whoAmI);
        }
        if (Main.netMode != NetmodeID.Server && p.whoAmI == Main.myPlayer)
            TailorView.ShowRestore();
    }
}

public sealed class TailorPillar : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) =>
        entity.type is NPCID.LunarTowerSolar or NPCID.LunarTowerVortex or NPCID.LunarTowerNebula or NPCID.LunarTowerStardust;

    public override void OnKill(NPC npc)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && ShatteredFirmamentSystem.InMainWorld)
            TailorWorld.LastPillar = npc.Center;
    }
}
