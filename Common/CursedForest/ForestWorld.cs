using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestWorld : ModSystem
{
    internal const string Key = "Mods.FracturedRefrain.CursedForest.";
    private const string EndingKey = "ForestEnding", InviteKey = "ForestInvitation", PortKey = "SeerInPort";
    private enum Ending : byte { None, Rescue, Slay }
    private static Ending ending;
    private static readonly bool[] Carriers = new bool[Main.maxPlayers];
    private static Ending guest;

    internal static IForestPassage Passage { get; set; }
    internal static string ParentId { get; set; }
    internal static bool Active => Passage?.Inside == true && Main.maxTilesX == Width && Main.maxTilesY == Height;
    internal static bool Fighting { get; private set; }
    internal static bool Cursed => Fighting || Array.IndexOf(Carriers, true) >= 0;
    internal static bool Marked(Player player) => Carriers[player.whoAmI];
    internal static bool Resolved => ending != Ending.None;
    internal static bool Slain => ending == Ending.Slay;
    internal static bool Rescued => ending == Ending.Rescue;
    internal static bool Invited { get; private set; }

    public override void Load()
    {
        PacketHandler.Register(PacketType.ForestConversation, ReceiveTalk);
        PacketHandler.Register(PacketType.ForestChime, ForestChimes.Receive);
        PacketHandler.Register(PacketType.ForestJourney, ForestJourney.Receive);
    }

    public override void ClearWorld()
    {
        ending = Ending.None;
        ParentId = null;
        ForestChimes.Ringing = 0;
        ForestJourney.Progress = 0;
        Fighting = Invited = false;
        guest = Ending.None;
        Array.Clear(Carriers);
    }

    // SubworldLibrary changes the destination before saving the world we are leaving.
    public override void SaveWorldData(TagCompound tag)
    {
        if (Resolved)
        {
            tag[EndingKey] = (byte)ending;
            tag["ForestChimes"] = ForestChimes.Ringing;
            tag["ForestJourney"] = (byte)ForestJourney.Progress;
        }
        if (Invited)
            tag[InviteKey] = true;
        if (guest == Ending.Slay)
            tag[PortKey] = true;
        else if (guest == Ending.Rescue)
            tag["MaskInPort"] = true;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (Active)
        {
            byte value = tag.GetByte(EndingKey);
            ending = value <= (byte)Ending.Slay ? (Ending)value : Ending.None;
            ForestChimes.Ringing = Resolved ? (byte)(tag.GetByte("ForestChimes") & 7) : (byte)0;
            ForestJourney.Progress = Resolved ? (ForestBeat)tag.GetByte("ForestJourney") : 0;
            Invited = Slain && tag.GetBool(InviteKey);
        }
        guest = tag.GetBool(PortKey) ? Ending.Slay : tag.GetBool("MaskInPort") ? Ending.Rescue : Ending.None;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((byte)ending);
        writer.Write(Invited);
        writer.Write(Fighting);
        for (int i = 0; i < Carriers.Length; i++)
            if (Carriers[i])
                writer.Write((byte)i);
        writer.Write(byte.MaxValue);
        writer.Write(ForestChimes.Ringing);
        writer.Write((byte)ForestJourney.Progress);
        writer.Write(ParentId ?? "");
    }

    public override void NetReceive(BinaryReader reader)
    {
        bool wasFighting = Fighting, wasResolved = Resolved;
        ending = (Ending)reader.ReadByte();
        Invited = reader.ReadBoolean();
        Fighting = reader.ReadBoolean();
        Array.Clear(Carriers);
        for (byte slot = reader.ReadByte(); slot != byte.MaxValue; slot = reader.ReadByte())
            Carriers[slot] = true;
        ForestChimes.Apply(reader.ReadByte());
        ForestBeat previous = ForestJourney.Progress;
        ForestJourney.Progress = (ForestBeat)reader.ReadByte();
        ParentId = reader.ReadString();
        if (Active && (wasFighting != Fighting || wasResolved != Resolved ||
            ((previous ^ ForestJourney.Progress) & ForestJourney.Terrain) != 0))
            ForestLandscape.ApplyState();
    }

    internal static void Sync()
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    internal static bool Online(Player player) => player.active && !player.dead && !player.ghost &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[player.whoAmI].State == 10);

    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (FirmamentPort.Active && Main.GameUpdateCount % 60 == 0)
            WelcomeGuest();
        if (!Active || Resolved)
            return;

        bool changed = false;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (!Online(player))
            {
                // Keep the shared curse stable through death and the checkpoint return.
                if (player.active && player.dead && (Main.netMode != NetmodeID.Server || Netplay.Clients[i].State == 10))
                    continue;
                changed |= Carriers[i];
                Carriers[i] = false;
                continue;
            }
            ForestPlayer walker = player.GetModPlayer<ForestPlayer>();
            bool marked = walker.Explore(Carriers[i]);
            if (Carriers[i] == marked)
                continue;
            Carriers[i] = marked;
            Tell(player, marked ? "Marked" : "Washed");
            changed = true;
        }
        if (changed)
            Sync();
    }

    internal static void Talk(NPC npc)
    {
        if (!Active || Fighting || !npc.active)
            return;
        if (Main.netMode == NetmodeID.SinglePlayer)
            Interact(Main.LocalPlayer, npc.whoAmI, Cursed);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = ModContent.GetInstance<ForestWorld>().Mod.GetPacket();
            packet.Write((byte)PacketType.ForestConversation);
            packet.Write((byte)npc.whoAmI);
            packet.Write((byte)(Cursed ? 1 : 0));
            packet.Send();
        }
    }

    private static void ReceiveTalk(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode != NetmodeID.Server || size != 3 || (uint)sender >= Main.maxPlayers)
            return;
        byte slot = reader.ReadByte(), layer = reader.ReadByte();
        if (layer <= 1)
            Interact(Main.player[sender], slot, layer == 1);
    }

    private static void Interact(Player player, int slot, bool seenCurse)
    {
        // Never turn a normal conversation into a boss pull because a teammate just entered the water.
        if (!Active || Fighting || seenCurse != Cursed || !Online(player) || player.noItems || player.CCed ||
            (uint)slot >= Main.maxNPCs || Main.npc[slot] is not { active: true } npc ||
            Vector2.DistanceSquared(player.Center, npc.Center) > 180 * 180)
            return;
        ForestStory.Interact(player, npc);
    }

    internal static bool StartFight()
    {
        if (!Active || Resolved || Fighting || !Cursed || !ForestJourney.Reached(ForestBeat.Stag) ||
            Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        int type = ModContent.NPCType<HangingMan>();
        if (NPC.AnyNPCs(type))
            return false;
        int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("ForestDialogue"),
            Mask * 16 + 8, Floor * 16, type);
        if ((uint)slot >= Main.maxNPCs || !Main.npc[slot].active)
            return false;
        Main.npc[slot].netUpdate = true;
        Fighting = true;
        ForestLandscape.ApplyState();
        Sync();
        foreach (Player p in Main.ActivePlayers)
            if (Online(p) && !InArena(p.Center))
                ForestPlayer.ReturnToTree(p);
        return true;
    }

    public override void PostUpdateNPCs()
    {
        if (Active && Fighting && Main.netMode != NetmodeID.MultiplayerClient && !NPC.AnyNPCs(ModContent.NPCType<HangingMan>()))
        {
            // Wipe, not a decision. Preserve personal curses until their owners wash them off.
            Fighting = false;
            ForestLandscape.ApplyState();
            Sync();
            FreeStrandedPlayers();
        }
    }

    internal static bool Rescue()
    {
        if (!Active || Resolved || Cursed || !ForestJourney.Reached(ForestBeat.Crown) ||
            Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        Resolve(Ending.Rescue);
        return true;
    }

    internal static void BossDefeated()
    {
        if (Active && Fighting && !Resolved && Main.netMode != NetmodeID.MultiplayerClient)
            Resolve(Ending.Slay);
    }

    private static void Resolve(Ending result)
    {
        ending = result;
        Fighting = false;
        Array.Clear(Carriers);
        ForestLandscape.ApplyState();
        Sync();
        FreeStrandedPlayers();
        foreach (Player player in Main.ActivePlayers)
            Tell(player, Slain ? "Freed" : "Saved");
    }

    private static void FreeStrandedPlayers()
    {
        foreach (Player p in Main.ActivePlayers)
            if (Online(p) && Collision.SolidCollision(p.position, p.width, p.height))
                ForestPlayer.ReturnToTree(p);
    }

    private static void Tell(Player player, string key)
    {
        Color color = new(252, 202, 135);
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Key + key), color, player.whoAmI);
        else
            Main.NewText(Language.GetTextValue(Key + key), color);
    }

    internal static void InviteSeer(Player player)
    {
        if (!Active || !Slain || Main.netMode == NetmodeID.MultiplayerClient || string.IsNullOrEmpty(ParentId))
            return;
        if (ForestToken.Offer<SeerPass>(player) && !Invited)
        {
            Invited = true;
            Sync();
        }
    }

    private static void WelcomeGuest()
    {
        if (guest == Ending.None && !string.IsNullOrEmpty(ParentId))
        {
            foreach (Player player in Main.ActivePlayers)
            {
                if (!Online(player))
                    continue;
                guest = ForestToken.Carries<SeerPass>(player) ? Ending.Slay :
                    ForestToken.Carries<EmeraldLeaf>(player) ? Ending.Rescue : Ending.None;
                if (guest == Ending.None)
                    continue;
                Tell(player, guest == Ending.Slay ? "Arrived" : "Passenger");
                break;
            }
        }
        if (guest == Ending.Slay)
            ForestStory.Place<ForestSeer>(Feet(FirmamentPort.Plaza + 2, FirmamentPort.Street));
        else if (guest == Ending.Rescue)
            ForestStory.Place<ForestMaskedMan>(Feet(FirmamentPort.Plaza + 2, FirmamentPort.Street));
    }
}
