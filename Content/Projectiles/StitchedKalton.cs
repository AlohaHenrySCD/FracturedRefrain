using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedKalton : PlayerKalton
{
    private byte targetSlot;
    private ushort breaks;
    private bool breakPending;
    private float previousDurability, previousSpin;

    protected override float DetectRange => 960f;
    protected override StarryEncorePlayer State(Player owner) => owner.GetModPlayer<StitchedStarlightPlayer>();

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.localNPCHitCooldown = 8;
    }

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers || !Projectile.TryGetOwner(out Player owner) || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.owner == Main.myPlayer)
        {
            // Player damage and right-click resets may occur before Projectile.Update clears netUpdate.
            if (breakPending || previousDurability != Projectile.ai[1] || previousSpin < Projectile.ai[2])
                Projectile.netUpdate = true;
            breakPending = false;
            if (owner.HeldItem.ModItem is StitchedStarlightValise)
            {
                Projectile.damage = owner.GetWeaponDamage(owner.HeldItem);
                Projectile.CritChance = owner.GetWeaponCrit(owner.HeldItem);
            }
        }
        base.AI();
        previousDurability = Projectile.ai[1];
        previousSpin = Projectile.ai[2];
    }

    protected override NPC FindBestTarget(Vector2 ownerCenter)
    {
        if (Projectile.owner != Main.myPlayer)
        {
            int index = targetSlot - 1;
            return (uint)index < Main.maxNPCs && Main.npc[index].active ? Main.npc[index] : null;
        }

        NPC target = base.FindBestTarget(ownerCenter);
        byte next = target == null ? (byte)0 : (byte)(target.whoAmI + 1);
        if (next != targetSlot)
        {
            targetSlot = next;
            Projectile.netUpdate = true;
        }
        return target;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        base.OnHitNPC(target, hit, damageDone);
        if (Projectile.owner == Main.myPlayer)
            Projectile.netUpdate = true;
    }

    // A stable coin flip per break, keyed to this world and companion. No client RNG.
    internal bool TryRevive()
    {
        breaks++;
        breakPending = true;
        uint key = (uint)Main.worldID ^ (uint)Projectile.owner << 24 ^ (uint)Projectile.identity << 8;
        key = unchecked(key + 0x9e3779b9u * breaks);
        key = unchecked((key ^ (key >> 16)) * 0x7feb352du);
        key = unchecked((key ^ (key >> 15)) * 0x846ca68bu);
        return (key & 0x80000000u) == 0;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(targetSlot);
        writer.Write(breaks);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        targetSlot = reader.ReadByte();
        breaks = reader.ReadUInt16();
    }
}
