using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

// All projectiles of the same cast share receipts. Consuming a receipt once
// covers both volleys and beams that tick many times per mana payment.
internal sealed class PaidCast(int itemType, uint generation)
{
    internal readonly int ItemType = itemType;
    internal readonly uint Generation = generation;
    private readonly Queue<(uint Tick, int Mana)> payments = new();

    private void Expire()
    {
        while (payments.TryPeek(out var entry) && unchecked(Main.GameUpdateCount - entry.Tick) > 120)
            payments.Dequeue();
    }

    internal void Add(int amount)
    {
        Expire();
        payments.Enqueue((Main.GameUpdateCount, amount));
    }

    internal int Collect()
    {
        Expire();
        int total = 0;
        while (payments.TryDequeue(out var entry))
            total += entry.Mana;
        return total;
    }
}

public sealed partial class ClassAccessoryPlayer
{
    private int previousBottle, storedTenths, idleTicks;
    private uint generation, lastPaidTick;
    private PaidCast current;
    private bool refundPending;
    internal Projectile PayingController;

    private int Capacity => Player.statManaMax2 * (9 + 3 * Bottle) / 100 * 10;
    private bool Full => Bottle != 0 && Capacity > 0 && storedTenths >= Capacity;

    private void ClearBottle()
    {
        generation++;
        PayingController = null;
        current = null;
        previousBottle = storedTenths = idleTicks = 0;
        refundPending = false;
    }

    private void CheckBottle()
    {
        if (previousBottle != Bottle)
        {
            ClearBottle();
            previousBottle = Bottle;
        }
    }

    public override void OnConsumeMana(Item item, int manaConsumed)
    {
        if (!Owner || Bottle == 0 || manaConsumed <= 0 || !item.CountsAsClass(DamageClass.Magic))
            return;
        if (PayingController != null)
        {
            PayingController.GetGlobalProjectile<ClassAccessoryShot>().Pay(
                PayingController, item.type, generation, manaConsumed);
        }
        else
        {
            // A paid volley shares one receipt across its animation. Modded
            // channelled projectiles keep the object while paying repeatedly.
            if (!item.channel || !Player.channel || current?.ItemType != item.type)
                current = new PaidCast(item.type, generation);
            current.Add(manaConsumed);
            lastPaidTick = Main.GameUpdateCount;
        }
        idleTicks = 0;
        refundPending = true;
    }

    internal void BeginAnimation(Item item)
    {
        // ItemCheck_PayMana precedes ApplyItemAnimation. Keep this frame's
        // receipt, but a new free animation must never inherit the old one.
        if (lastPaidTick != Main.GameUpdateCount || current?.ItemType != item.type)
            current = null;
    }

    internal PaidCast FindCast(Item item) =>
        current?.ItemType == item.type && (lastPaidTick == Main.GameUpdateCount ||
            Player.ItemAnimationActive || item.channel && Player.channel)
            ? current : null;

    internal void Credit(PaidCast cast)
    {
        if (Bottle == 0 || cast == null || cast.Generation != generation)
            return;
        int amount = cast.Collect();
        if (amount <= 0)
            return;
        Store(amount * 3);
        refundPending = true;
    }

    internal void Store(int tenths)
    {
        bool wasFull = Full;
        storedTenths = Math.Min(Capacity, storedTenths + tenths);
        if (wasFull || !Full || Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < 12; i++)
            Dust.NewDustPerfect(Player.Center, DustID.BlueCrystalShard,
                Vector2.UnitX.RotatedBy(i * MathHelper.TwoPi / 12) * 2.5f).noGravity = true;
    }

    // Resolve on hit: a continuous beam can fill and benefit from its bottle
    // without recasting. Convert an additive magic bonus to the share of the
    // already equipment-scaled source damage that it represents.
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!Owner || !Full || !modifiers.DamageType.CountsAsClass(DamageClass.Magic))
            return;
        float scale = Player.GetTotalDamage(modifiers.DamageType).Additive;
        if (scale > 0f)
            modifiers.SourceDamage += (.05f + .02f * Bottle) / scale;
    }

    public override void PostUpdate()
    {
        if (!Owner || Bottle == 0 || Player.dead || Player.ghost)
            return;
        storedTenths = Math.Min(storedTenths, Capacity);
        bool held = Player.HeldItem.CountsAsClass(DamageClass.Magic);
        if ((!Player.channel && !Player.ItemAnimationActive) || !held || current?.ItemType != Player.HeldItem.type)
            current = null;
        if (held && (Player.ItemAnimationActive || Player.channel || Player.controlUseItem))
        {
            idleTicks = 0;
            return;
        }
        idleTicks = Math.Min(48, idleTicks + 1);
        if (!refundPending || idleTicks < 48)
            return;

        refundPending = false;
        int returned = Math.Min(Player.statManaMax2 - Player.statMana, storedTenths / 10);
        storedTenths = 0;
        if (returned <= 0)
            return;
        Player.statMana += returned;
        Player.ManaEffect(returned);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerMana, -1, -1, null, Player.whoAmI);
    }
}

public sealed class MoontidePickup : GlobalItem
{
    public override void UseAnimation(Item item, Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            player.GetModPlayer<ClassAccessoryPlayer>().BeginAnimation(item);
    }

    public override bool OnPickup(Item item, Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return true;
        // OnPickup runs immediately before Player.PickupItem applies the mana.
        int gain = item.type switch
        {
            ItemID.Star or ItemID.SoulCake or ItemID.SugarPlum => 100,
            ItemID.ManaCloakStar => 50,
            _ => 0
        };
        if (gain > 0 && player.GetModPlayer<ClassAccessoryPlayer>() is { Bottle: 3 } bottle)
        {
            int overflow = gain - Math.Max(0, player.statManaMax2 - player.statMana);
            if (overflow > 0)
                bottle.Store(overflow * 10);
        }
        return true;
    }
}
