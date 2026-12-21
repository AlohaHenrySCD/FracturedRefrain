using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class WeaveboneStaffHoldout : WyrmPlayerShot
{
    private const int Focus = 18;
    private Vector2 Cursor => new(Projectile.ai[1], Projectile.ai[2]);
    private readonly Vector2[] nodes = new Vector2[3];
    private int count;
    internal override int MarkSoul => 2;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    public override void SetDefaults() => Defaults(16, 2, DamageClass.Magic, 12);
    public override bool? CanDamage() => Projectile.ai[0] >= Focus && count > 0 ? null : false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Owner.noItems || Owner.CCed || Owner.HeldItem.ModItem is not WeaveboneStaff)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;
        if (Local)
        {
            Vector2 at = Owner.MountedCenter + WyrmArt.Limit(Main.MouseWorld - Owner.MountedCenter, 1400);
            Projectile.ai[1] = at.X;
            Projectile.ai[2] = at.Y;
            if (Projectile.ai[0] % 5 == 0)
                Projectile.netUpdate = true;
            if (!Owner.channel)
            {
                if (Projectile.ai[0] < Focus)
                    WeaveChainSigil.Place(Projectile, at);
                Projectile.Kill();
                return;
            }
        }
        Vector2 aim = (Cursor - Owner.MountedCenter).SafeNormalize(Vector2.UnitX * Owner.direction);
        Hold(aim);
        Projectile.Center = Owner.MountedCenter + aim * 66;
        if (Main.netMode != NetmodeID.Server)
            Projectile.rotation = aim.ToRotation();
        if (++Projectile.ai[0] < Focus)
            return;

        Span<int> ids = stackalloc int[3];
        count = WeaveChainSigil.Collect(Projectile.owner, ids);
        for (int i = 0; i < count; i++)
            nodes[i] = Main.projectile[ids[i]].Center;
        if (Local && (count == 0 || Projectile.ai[0] > Focus && Projectile.ai[0] % Focus == 0 &&
            !Owner.CheckMana(Owner.HeldItem, pay: true)))
        {
            if (count == 0 && Projectile.ai[0] == Focus)
                WeaveChainSigil.Place(Projectile, Cursor);
            Projectile.Kill();
            return;
        }
        Projectile.localNPCHitCooldown = 12 - (int)Math.Min(3, Owner.velocity.Length() / 4);
        if (Main.netMode != NetmodeID.Server && Projectile.ai[0] == Focus)
            SoundEngine.PlaySound(SoundID.Item15, Projectile.Center);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 0; i < count; i++)
            if (WyrmArt.IntersectsLine(targetHitbox, nodes[i], Cursor, 22))
                return true;
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color soul = WyrmArt.Soul(2);
        DrawItem(Owner.MountedCenter, Projectile.rotation + MathHelper.PiOver4, new Vector2(.06f, .94f), 1.14f);
        for (int i = 0; i < 3; i++)
        {
            float turn = Projectile.ai[0] * (i == 1 ? -.08f : .035f * (i + 1));
            WyrmStripDrawer.DrawRing(Projectile.Center, 14 + 8 * i, 2, soul, turn, .72f);
            WyrmArt.Light("SoulStar", Projectile.Center + turn.ToRotationVector2() * (14 + 8 * i), soul, turn, .25f);
        }
        for (int i = 0; i < count; i++)
            WyrmStripDrawer.DrawBeam(nodes[i], Cursor, soul, 14, 1, false);
        return false;
    }
}
