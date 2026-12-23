using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Buffs.ShamanGrove;
using FracturedRefrain.Content.Items.ShamanGrove;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.ShamanGrove;

internal enum GroveReply : byte { Normal, Gift, Replace, Full }

public sealed class GrovePlayer : ModPlayer
{
    internal byte TalkedMask { get; private set; }
    internal bool ReceivedEmeraldLeaf { get; private set; }
    private int pickupDelay, immersed;

    public override void UpdateDead() => immersed = 0;
    public override void OnEnterWorld() => immersed = 0;

    private bool Eroding => Player.HasBuff<GroveErosion>() &&
        !Player.buffImmune[ModContent.BuffType<GroveErosion>()];

    public override void PostUpdateEquips()
    {
        if (Eroding)
            Player.moveSpeed *= .88f;
    }

    public override void UpdateBadLifeRegen()
    {
        if (!Eroding)
            return;
        if (Player.lifeRegen > 0)
            Player.lifeRegen = 0;
        Player.lifeRegenTime = 0;
        Player.lifeRegen -= 12;
    }

    public override void NaturalLifeRegen(ref float regen)
    {
        if (Eroding)
            regen = 0;
    }

    public override void SaveData(TagCompound tag)
    {
        if (TalkedMask != 0)
            tag[nameof(TalkedMask)] = TalkedMask;
        if (ReceivedEmeraldLeaf)
            tag[nameof(ReceivedEmeraldLeaf)] = true;
    }

    public override void LoadData(TagCompound tag) =>
        Restore(tag.GetByte(nameof(TalkedMask)), tag.GetBool(nameof(ReceivedEmeraldLeaf)));

    internal void Restore(byte met, bool received)
    {
        TalkedMask = met;
        ReceivedEmeraldLeaf = received && met == byte.MaxValue;
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        // Character files live on the client. Only send a snapshot during the join handshake.
        if (newPlayer && Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            GrovePackets.Load(this);
    }

    public override void PostUpdate()
    {
        if (pickupDelay > 0)
            pickupDelay--;

        // Vanilla syncs the owner's buff list and life to the other players.
        if (Player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return;
        int erosion = ModContent.BuffType<GroveErosion>();
        if (Player.buffImmune[erosion] || Player.HasBuff<MiasmaWard>())
        {
            Player.ClearBuff(erosion);
            immersed = 0;
        }
        else if (!Grove.TouchesCursedWater(Player))
            immersed = 0;
        else if (++immersed >= 30)
        {
            immersed = 30;
            Player.AddBuff(erosion, 120);
        }
    }

    internal GroveReply Talk(GroveResident resident)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !resident.CanTalk(Player))
            return GroveReply.Normal;
        TalkedMask |= (byte)(1 << resident.Id);
        if (resident.Id != GroveResident.Chief || TalkedMask != byte.MaxValue || pickupDelay > 0)
            return GroveReply.Normal;
        int type = ModContent.ItemType<EmeraldLeaf>();
        if (ReceivedEmeraldLeaf && Player.HasItem(type))
            return GroveReply.Normal;
        for (int i = 0; i < 50; i++)
        {
            if (!Player.inventory[i].IsAir)
                continue;
            // As in NPC.DropItemInstanced, reserve one drop slot and send it to this player only.
            int slot = Item.NewItem(resident.NPC.GetSource_GiftOrReward(), Player.Hitbox, type,
                noBroadcast: true, noGrabDelay: true);
            if (slot >= Main.maxItems)
                break;
            if (Main.netMode == NetmodeID.Server)
            {
                Main.timeItemSlotCannotBeReusedFor[slot] = 54000;
                NetMessage.SendData(MessageID.InstancedItem, Player.whoAmI, number: slot);
                Main.item[slot].active = false;
            }
            GroveReply reply = ReceivedEmeraldLeaf ? GroveReply.Replace : GroveReply.Gift;
            ReceivedEmeraldLeaf = true;
            pickupDelay = 90;
            return reply;
        }
        return GroveReply.Full;
    }
}
