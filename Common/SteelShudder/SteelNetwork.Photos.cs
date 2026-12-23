using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria.Chat;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Items.SteelShudder;
using FracturedRefrain.Content.Items.SteelShudder.Tools;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

internal readonly record struct PhotoPacket(PacketType Type, uint Seq = 0, byte Slot = 0, short X = 0, short Y = 0,
    ulong Id = 0, HangResult Result = default, byte[] Pixels = null)
{
    internal void Send(int to = -1)
    {
        var packet = ModContent.GetInstance<FracturedRefrain>().GetPacket(16 + (Pixels?.Length ?? 0));
        Write(packet);
        packet.Send(to);
    }

    internal void Write(BinaryWriter w)
    {
        w.Write((byte)Type);
        if (Type is PacketType.SteelCapture or PacketType.SteelHang or PacketType.SteelHangResult)
        {
            w.Write(Seq);
            w.Write(Slot);
        }
        if (Type == PacketType.SteelCapture)
        {
            w.Write(PhotoCodec.Version);
            w.Write(Pixels);
            return;
        }
        if (Type != PacketType.SteelHangResult)
        {
            w.Write(X);
            w.Write(Y);
        }
        w.Write(Id);
        if (Type == PacketType.SteelHangResult) w.Write((byte)Result);
        if (Type == PacketType.SteelPhotoData) w.Write(Pixels);
    }

    internal static PhotoPacket? Read(PacketType type, BinaryReader r, int size, bool server)
    {
        int expected = type switch
        {
            PacketType.SteelCapture when server => 7 + PhotoCodec.Bytes,
            PacketType.SteelHang when server => 18,
            PacketType.SteelHangResult when !server => 15,
            PacketType.SteelPhotoRequest when server => 13,
            PacketType.SteelPhotoData when !server => 13 + PhotoCodec.Bytes,
            _ => 0
        };
        if (expected == 0 || size != expected ||
            r.BaseStream.CanSeek && r.BaseStream.Length - r.BaseStream.Position < size - 1) return null;

        uint seq = 0;
        byte slot = 0;
        if (type is PacketType.SteelCapture or PacketType.SteelHang or PacketType.SteelHangResult)
        {
            seq = r.ReadUInt32();
            slot = r.ReadByte();
            if (seq == 0 || slot >= 50) return null;
        }
        if (type == PacketType.SteelCapture)
        {
            if (r.ReadByte() != PhotoCodec.Version) return null;
            return new(type, seq, slot, Pixels: r.ReadBytes(PhotoCodec.Bytes));
        }
        if (type == PacketType.SteelHangResult)
        {
            ulong photo = r.ReadUInt64();
            var result = (HangResult)r.ReadByte();
            if (photo == 0 || result > HangResult.Full) return null;
            return new(type, seq, slot, Id: photo, Result: result);
        }
        short x = r.ReadInt16(), y = r.ReadInt16();
        ulong id = r.ReadUInt64();
        if (id == 0 || !PhotoFrameEntity.InBounds(x, y)) return null;
        return new(type, seq, slot, x, y, id, Pixels: type == PacketType.SteelPhotoData ? r.ReadBytes(PhotoCodec.Bytes) : null);
    }
}

internal sealed partial class SteelNetwork
{
    private static uint sequence;
    private static (PhotoPacket Request, Item Print)? pendingHang;
    internal static bool Hanging => pendingHang.HasValue;
    private static readonly List<(Player Owner, int Index, ulong Id)> Prints = new();

    public override void ClearWorld()
    {
        pendingHang = null;
        ReapPrints(clear: true);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server && Prints.Count > 0 && Main.GameUpdateCount % 30 == 0)
            ReapPrints();
    }

    // InstancedItem pickup is local. The server ignores SyncItem for a reserved slot,
    // so wait for the matching inventory sync or vanilla reservation expiry.
    internal static void ReapPrints(Player disconnected = null, bool clear = false)
    {
        for (int i = Prints.Count - 1; i >= 0; i--)
        {
            var (owner, index, id) = Prints[i];
            if (Main.timeItemSlotCannotBeReusedFor[index] > 0 && !Main.item[index].active &&
                Main.item[index].ModItem is PhotoPrint print && print.Picture.PhotoId == id)
            {
                if (!clear && owner != disconnected && owner.active &&
                    !Array.Exists(owner.inventory, item => item?.ModItem is PhotoPrint held && held.Picture.PhotoId == id))
                    continue;
                Main.timeItemSlotCannotBeReusedFor[index] = 0;
            }
            Prints.RemoveAt(i);
        }
    }

    internal static bool CanPrint(Player p)
    {
        ReapPrints();
        if (Prints.Count >= 32 || Prints.Count(entry => entry.Owner == p) >= 3 ||
            Array.FindIndex(p.inventory, 0, 50, item => item.IsAir) < 0)
            return false;
        // NewItem falls back to replacing an active item if no free slots remain.
        for (int i = 0; i < Main.maxItems; i++)
            if (!Main.item[i].active && Main.timeItemSlotCannotBeReusedFor[i] == 0) return true;
        return false;
    }

    internal static bool Holding(Player p, int slot) => p.active && !p.dead && !p.ghost && !p.noItems && !p.CCed &&
        (uint)slot < 50 && p.selectedItem == slot && p.inventory[slot].stack == 1;

    private static void SyncHand(Player p)
    {
        NetMessage.SendData(MessageID.PlayerControls, number: p.whoAmI);
        NetMessage.SendData(MessageID.SyncEquipment, number: p.whoAmI, number2: p.selectedItem);
    }

    internal static void Capture(Player p, byte[] pixels)
    {
        if (!Holding(p, p.selectedItem) || p.HeldItem.ModItem is not SteelCamera ||
            pixels?.Length != PhotoCodec.Bytes) return;
        if (Main.netMode == NetmodeID.SinglePlayer)
            Print(p, pixels);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            SyncHand(p);
            new PhotoPacket(PacketType.SteelCapture, ++sequence, (byte)p.selectedItem, Pixels: pixels).Send();
        }
    }

    private static void Print(Player p, byte[] pixels)
    {
        if (Main.netMode == NetmodeID.Server && !CanPrint(p))
        {
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey("Mods.FracturedRefrain.SteelShudder.PrintBusy"),
                Color.Wheat, p.whoAmI);
            return;
        }
        ulong id = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray());
        Item item = PhotoPrint.Create(new Photo(PhotoCodec.Version, id, pixels));
        int index = Item.NewItem(p.GetSource_ItemUse(p.HeldItem), p.Hitbox, item, noBroadcast: true, noGrabDelay: true);
        if (Main.netMode == NetmodeID.Server && (uint)index < Main.maxItems)
        {
            Prints.Add((p, index, id));
            Main.timeItemSlotCannotBeReusedFor[index] = 54000;
            NetMessage.SendData(MessageID.InstancedItem, p.whoAmI, number: index);
            Main.item[index].active = false;
        }
    }

    internal static void Hang(Player p, ulong id, int x, int y)
    {
        if (Hanging || !PhotoFrameEntity.InBounds(x, y) || !Holding(p, p.selectedItem) ||
            p.HeldItem.ModItem is not PhotoPrint print || !print.Picture.Valid || print.Picture.PhotoId != id) return;
        byte slot = (byte)p.selectedItem;
        if (Main.netMode == NetmodeID.SinglePlayer)
            Notify(PhotoFrameEntity.Hang(p, slot, x, y, id));
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            SyncHand(p);
            var request = new PhotoPacket(PacketType.SteelHang, ++sequence, slot, (short)x, (short)y, id);
            pendingHang = (request, p.inventory[slot]);
            p.inventory[slot] = new Item();
            request.Send();
            NetMessage.SendData(MessageID.SyncEquipment, number: p.whoAmI, number2: slot);
        }
    }

    private static void Notify(HangResult result)
    {
        if (result != HangResult.Success)
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.SteelShudder.Hang" + result));
    }

    private static void Complete(Player p, PhotoPacket msg)
    {
        if (pendingHang is not { } pending || pending.Request.Seq != msg.Seq ||
            pending.Request.Slot != msg.Slot || pending.Request.Id != msg.Id) return;
        pendingHang = null;
        if (msg.Result == HangResult.Success) return;

        int slot = p.inventory[msg.Slot].IsAir ? msg.Slot : Array.FindIndex(p.inventory, 0, 50, item => item.IsAir);
        if (slot < 0)
            p.QuickSpawnItem(p.GetSource_Misc("SteelHangRefund"), pending.Print);
        else
        {
            p.inventory[slot] = pending.Print;
            NetMessage.SendData(MessageID.SyncEquipment, number: p.whoAmI, number2: slot);
        }
        Notify(msg.Result);
    }

    internal static void RequestPhoto(PhotoFrameEntity frame) =>
        new PhotoPacket(PacketType.SteelPhotoRequest, X: frame.Position.X, Y: frame.Position.Y,
            Id: frame.Picture.PhotoId).Send();

    private static void ReceivePhoto(PacketType type, BinaryReader reader, int sender, int size)
    {
        bool server = Main.netMode == NetmodeID.Server;
        if (server ? (uint)sender >= Main.maxPlayers || Netplay.Clients[sender].State != 10 || !Main.player[sender].active
            : Main.netMode != NetmodeID.MultiplayerClient || sender != 256 || Netplay.Connection.State != 10)
            return;
        if (PhotoPacket.Read(type, reader, size, server) is not { } msg) return;

        if (type is PacketType.SteelPhotoRequest or PacketType.SteelPhotoData)
        {
            var frame = PhotoFrameEntity.At(msg.X, msg.Y);
            if (frame == null || frame.Picture.PhotoId != msg.Id || !frame.IsTileValidForEntity(msg.X, msg.Y)) return;
            if (server)
            {
                if (frame.Picture.Valid && Netplay.Clients[sender].TileSections[Netplay.GetSectionX(msg.X), Netplay.GetSectionY(msg.Y)] &&
                    Main.player[sender].GetModPlayer<SteelPlayer>().AllowPhoto(msg, Main.GameUpdateCount))
                    (msg with { Type = PacketType.SteelPhotoData, Pixels = frame.Picture.Pixels }).Send(sender);
            }
            else if (frame.RequestedUntil != 0 && Main.GameUpdateCount <= frame.RequestedUntil)
            {
                frame.RequestedUntil = 0;
                frame.Picture = frame.Picture with { Pixels = msg.Pixels };
            }
            return;
        }
        if (type == PacketType.SteelHangResult)
        {
            Complete(Main.LocalPlayer, msg);
            return;
        }

        Player p = Main.player[sender];
        SteelPlayer state = p.GetModPlayer<SteelPlayer>();
        if (msg.Seq <= state.LastPhotoSequence) return;
        state.LastPhotoSequence = msg.Seq;
        if (type == PacketType.SteelCapture)
        {
            if (!Holding(p, msg.Slot) || p.HeldItem.ModItem is not SteelCamera ||
                Main.GameUpdateCount < state.NextCapture) return;
            state.NextCapture = Main.GameUpdateCount + 30;
            Print(p, msg.Pixels);
            return;
        }
        HangResult result = PhotoFrameEntity.Hang(p, msg.Slot, msg.X, msg.Y, msg.Id);
        new PhotoPacket(PacketType.SteelHangResult, msg.Seq, msg.Slot, Id: msg.Id, Result: result).Send(sender);
    }
}
