using System.IO;
using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed partial class SteelNetwork : ModSystem
{
    public override void Load()
    {
        PacketHandler.Register(PacketType.SteelProfile, ReadProfile);
        PacketHandler.Register(PacketType.SteelStatus, ReadStatus);
        PacketHandler.Register(PacketType.SteelAttack, ReadAttack);
        foreach (PacketType type in new[] { PacketType.SteelCapture, PacketType.SteelHang, PacketType.SteelHangResult,
            PacketType.SteelPhotoRequest, PacketType.SteelPhotoData })
            PacketHandler.Register(type, (reader, sender, size) => ReceivePhoto(type, reader, sender, size));
    }

    private static ModPacket Packet() => ModContent.GetInstance<FracturedRefrain>().GetPacket();

    internal static void WriteProfile(BinaryWriter w, SteelPlayer s)
    {
        w.Write((byte)PacketType.SteelProfile);
        w.Write(s.Flags);
    }

    internal static void Profile(SteelPlayer s)
    {
        var packet = Packet();
        WriteProfile(packet, s);
        packet.Send();
    }

    internal static void WriteStatus(BinaryWriter w, SteelPlayer s)
    {
        w.Write((byte)PacketType.SteelStatus);
        w.Write((byte)s.Player.whoAmI);
        w.Write(s.Flags);
        w.Write(s.Stage);
        w.Write(s.CaseId);
    }

    internal static void Status(SteelPlayer s, int to = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;
        var packet = Packet();
        WriteStatus(packet, s);
        packet.Send(to);
    }

    internal static void Attack(SteelAttack hit)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            hit.TryStrike(Main.LocalPlayer);
            return;
        }
        var packet = Packet();
        hit.Write(packet);
        packet.Send();
    }

    private static bool Joined(int sender) => Main.netMode == NetmodeID.Server && SteelLawSystem.Active &&
        (uint)sender < Main.maxPlayers && Main.player[sender].active && Netplay.Clients[sender].State == 10;

    private static void ReadProfile(BinaryReader r, int sender, int size)
    {
        if (size != 2 || !Joined(sender)) return;
        byte flags = r.ReadByte();
        if (flags > 3) return;
        SteelPlayer state = Main.player[sender].GetModPlayer<SteelPlayer>();
        state.Merge(flags);
        Status(state);
    }

    private static void ReadStatus(BinaryReader r, int sender, int size)
    {
        if (size != 8 || Main.netMode != NetmodeID.MultiplayerClient || sender != 256 || !SteelLawSystem.Active)
            return;
        byte slot = r.ReadByte(), flags = r.ReadByte(), stage = r.ReadByte();
        int id = r.ReadInt32();
        if (slot >= Main.maxPlayers || flags > 3 || stage > 3 ||
            (stage == 0 ? id != 0 : id is <= 0 or > 0xffffff || flags != 3))
            return;
        SteelPlayer s = Main.player[slot].GetModPlayer<SteelPlayer>();
        if (slot == Main.myPlayer && !s.Warned && (flags & 2) != 0)
            SteelPlayer.ShowTicket();
        s.Merge(flags);
        s.Stage = stage;
        s.CaseId = id;
    }

    private static void ReadAttack(BinaryReader r, int sender, int size)
    {
        if (size == 20 && Joined(sender))
            SteelAttack.Read(r).TryStrike(Main.player[sender]);
    }

    private static bool ValidStrike(BinaryReader reader, long end)
    {
        // Reserve direction, knockback and flags before decoding the three 7-bit integers.
        long tail = end - 6;
        if (ReadStrikeInt(reader, tail) <= 0 || ReadStrikeInt(reader, tail) <= 0 ||
            (uint)ReadStrikeInt(reader, tail) >= DamageClassLoader.DamageClassCount ||
            reader.BaseStream.Position != tail)
            return false;
        int direction = reader.ReadSByte();
        float knockback = reader.ReadSingle();
        byte flags = reader.ReadByte();
        return direction is >= -1 and <= 1 && float.IsFinite(knockback) && knockback >= 0 && (flags & ~7) == 0;
    }

    // Only canonical nonnegative Int32 values are valid here. Negative strikes are server-only.
    private static int ReadStrikeInt(BinaryReader reader, long limit)
    {
        int value = 0;
        for (int shift = 0; shift <= 28 && reader.BaseStream.Position < limit; shift += 7)
        {
            byte part = reader.ReadByte();
            if (shift == 28 && part > 7)
                return -1;
            value |= (part & 127) << shift;
            if (part < 128)
                return shift > 0 && part == 0 ? -1 : value;
        }
        return -1;
    }

    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
    {
        if (messageType != MessageID.DamageNPC || Main.netMode != NetmodeID.Server || !SteelLawSystem.Active)
            return false;
        var stream = reader.BaseStream;
        long start = stream.Position;
        try
        {
            if (start < 3) return true;
            stream.Position = start - 3;
            int bytes = reader.ReadUInt16();
            if (bytes < 5 || start - 3 + bytes > stream.Length) return true;
            stream.Position = start;
            int slot = reader.ReadInt16();
            if ((uint)slot >= Main.maxNPCs) return true;
            return Main.npc[slot].ModNPC switch
            {
                SteelResident => true,
                SteelUnit unit => !Joined(playerNumber) || !unit.Targets(Main.player[playerNumber]) ||
                    !ValidStrike(reader, start - 3 + bytes),
                _ => false
            };
        }
        catch (EndOfStreamException) { return true; }
        finally { stream.Position = start; }
    }
}
