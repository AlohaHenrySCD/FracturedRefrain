using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

internal enum Shot { Arc, Pressure, Molten, Soul, Frost, Ink }

public sealed partial class WardrobePlayer
{
    private Vector2 InkOffset => new(-48 * Player.direction, -24);

    public override void DrawPlayer(Camera camera)
    {
        if (Main.netMode != NetmodeID.Server && Set == Suit.Art && !Player.dead)
            Main.PlayerRenderer.DrawPlayer(camera, Player, Player.position + InkOffset,
                Player.fullRotation, Player.fullRotationOrigin, .45f);
    }

    internal static NPC Nearest(Vector2 position, float range)
    {
        NPC target = null;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || !npc.WithinRange(position, range))
                continue;
            range = npc.Distance(position);
            target = npc;
        }
        return target;
    }

    private void AutoFire(Shot shot, int damage, int delay)
    {
        if (shotDelay != 0)
            return;
        NPC target = Nearest(Player.Center, 550);
        shotDelay = target == null ? 10 : delay;
        if (target != null)
            Fire(target, Player.Center, damage, shot);
    }

    internal void Fire(NPC npc, Vector2 position, int damage, Shot shot)
    {
        if (!Owner)
            return;
        Vector2 velocity = (npc.Center - position).SafeNormalize(Vector2.UnitY) * 18;
        Projectile.NewProjectile(Player.GetSource_Misc("Wardrobe"), position, velocity,
            ModContent.ProjectileType<WardrobeBolt>(), damage, 1, Player.whoAmI, npc.whoAmI, (int)shot);
    }

    private void Volley(NPC target, Shot kind, int damage, int count)
    {
        for (int i = 0; i < count; i++)
            Fire(target, Player.Center + new Vector2(0, (i - (count - 1) * .5f) * 32), damage, kind);
    }

    private void MaintainCompanions(int count)
    {
        int type = ModContent.ProjectileType<OrbitingPearl>();
        if (count == 0 || Player.ownedProjectileCounts[type] == count)
            return;
        int occupied = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Player.whoAmI && p.type == type && (Suit)p.ai[0] == Set)
                occupied |= 1 << (int)p.ai[1];
        for (int i = 0; i < count; i++)
            if ((occupied & (1 << i)) == 0)
                Projectile.NewProjectile(Player.GetSource_Misc("Wardrobe"), Player.Center, Vector2.Zero, type,
                    0, 0, Player.whoAmI, (int)Set, i, 20 * (i + 1));
    }

    internal bool HasPearl(int index) => index < pearls;

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) =>
        Attack(target, damageDone, false);

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (proj.owner == Player.whoAmI && proj.friendly && !proj.hostile &&
            proj.ModProjectile is not (WardrobeBolt or ParasiticBud))
            Attack(target, damageDone, true);
    }

    private void Attack(NPC target, int damage, bool ranged)
    {
        if (!Owner || Player.dead || hitDelay > 0 || damage <= 0 || !target.CanBeChasedBy() ||
            !target.WithinRange(Player.Center, 1400))
            return;
        switch (Set)
        {
            case Suit.Kiln when furnace > 0:
                target.AddBuff(BuffID.OnFire3, 240);
                break;
            case Suit.Magnet when ranged:
                hitDelay = 12;
                if (++charge >= 3)
                {
                    charge = 0;
                    Volley(target, Shot.Arc, 95, 2);
                }
                break;
            case Suit.Wake when souls < 3:
                hitDelay = 60;
                if (++souls == 3 && Variant == 0)
                {
                    souls = 0;
                    Volley(target, Shot.Soul, 195, 3);
                }
                break;
            case Suit.Grove:
                hitDelay = 30;
                int type = ModContent.ProjectileType<ParasiticBud>();
                if (Player.ownedProjectileCounts[type] >= 3)
                    break;
                Projectile.NewProjectile(Player.GetSource_Misc("Symbiosis"), target.Center, Vector2.Zero, type,
                    38, 0, Player.whoAmI, target.whoAmI, target.type);
                break;
            case Suit.Art:
                hitDelay = 24;
                Fire(target, Player.Center + InkOffset, Math.Max(1, (int)(damage * 7L / 20)), Shot.Ink);
                break;
        }
    }
}

public abstract class WardrobeProjectile : ModProjectile
{
    public override string LocalizationCategory => "Wardrobe.Projectiles";
    public override bool CanHitPvp(Player target) => false;
    protected Player Wearer => Main.player[Projectile.owner];

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.friendly = true;
        Projectile.timeLeft = 90;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 30;
    }

    public override bool PreAI()
    {
        if (Projectile.owner < Main.maxPlayers && Wearer.active && !Wearer.dead && !Wearer.ghost)
            return true;
        Projectile.Kill();
        return false;
    }
}

public sealed class OrbitingPearl : WardrobeProjectile
{
    public override bool? CanDamage() => false;

    public override void AI()
    {
        var wardrobe = Wearer.GetModPlayer<WardrobePlayer>();
        int index = (int)Projectile.ai[1];
        Suit suit = (Suit)Projectile.ai[0];
        bool owner = Main.myPlayer == Projectile.owner;
        if (owner && (wardrobe.Set != suit || (suit == Suit.Siren && !wardrobe.HasPearl(index))))
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 3;
        Projectile.Center = Wearer.Center + new Vector2(58, 0).RotatedBy(
            Main.GameUpdateCount * .038 + index * MathHelper.TwoPi / 3);
        if (suit != Suit.Tao)
            return;
        if (Main.netMode != NetmodeID.Server && Main.GameUpdateCount % 5 == 0)
            Dust.NewDustPerfect(Projectile.Center, DustID.Electric).noGravity = true;
        if (owner && --Projectile.ai[2] <= 0)
        {
            Projectile.ai[2] = 60;
            NPC target = WardrobePlayer.Nearest(Wearer.Center, 400);
            if (target != null)
                wardrobe.Fire(target, Projectile.Center, 66, Shot.Arc);
        }
    }
}

public sealed class ParasiticBud : WardrobeProjectile
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.timeLeft = 300;
        Projectile.penetrate = -1;
    }

    public override bool? CanHitNPC(NPC target) => target.whoAmI == (int)Projectile.ai[0] ? null : false;

    public override void AI()
    {
        int slot = (int)Projectile.ai[0];
        if ((uint)slot >= Main.maxNPCs || !Main.npc[slot].CanBeChasedBy() ||
            Main.npc[slot].type != (int)Projectile.ai[1] || !Main.npc[slot].WithinRange(Wearer.Center, 1400) ||
            (Main.myPlayer == Projectile.owner && Wearer.GetModPlayer<WardrobePlayer>().Set != Suit.Grove))
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = Main.npc[slot].Center;
        Projectile.rotation += .08f;
    }
}

public sealed class WardrobeBolt : WardrobeProjectile
{
    private Shot Kind => (Shot)Projectile.ai[1];

    // SyncProjectile narrows both damage fields to Int16 before server-side dodge and reflection checks.
    public override void SendExtraAI(BinaryWriter writer)
    {
        if (Kind != Shot.Ink)
            return;
        writer.Write(Projectile.damage);
        writer.Write(Projectile.originalDamage);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        if (Kind != Shot.Ink)
            return;
        int damage = reader.ReadInt32();
        int originalDamage = reader.ReadInt32();
        Projectile.damage = damage;
        Projectile.originalDamage = originalDamage;
    }

    public override void AI()
    {
        int slot = (int)Projectile.ai[0];
        if ((uint)slot < Main.maxNPCs && Main.npc[slot].CanBeChasedBy())
        {
            Vector2 delta = Main.npc[slot].Center - Projectile.Center;
            Projectile.velocity = delta.SafeNormalize(Vector2.UnitY) * Math.Min(delta.Length(), Kind == Shot.Arc ? 28 : 18);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server)
        {
            int dust = Kind switch
            {
                Shot.Molten => DustID.Torch,
                Shot.Pressure => DustID.Water,
                Shot.Soul => DustID.DungeonSpirit,
                Shot.Arc => DustID.Electric,
                Shot.Frost => DustID.IceTorch,
                _ => DustID.DungeonBlue
            };
            Dust.NewDustPerfect(Projectile.Center, dust, -Projectile.velocity * .08f).noGravity = true;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.myPlayer != Projectile.owner)
            return;
        if (Kind == Shot.Frost)
            target.AddBuff(BuffID.Frostburn2, 180);
        if (Kind == Shot.Molten)
            target.AddBuff(BuffID.OnFire3, 180);
    }
}
