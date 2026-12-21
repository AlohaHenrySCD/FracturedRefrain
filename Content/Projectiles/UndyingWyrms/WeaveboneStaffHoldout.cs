using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class WeaveboneStaffHoldout : WyrmPlayerShot
{
    private Vector2 sent, orbitCenter;
    private bool rightDown;
    internal Vector2 Center => new(Projectile.ai[1], Projectile.ai[2]);
    internal float Power => 1 + .45f * MathHelper.Clamp(Projectile.ai[0] / 60, 0, 1);
    internal override int MarkSoul => 2;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
    public override void SetDefaults() => Defaults(16, 2, DamageClass.Magic, 14);
    public override bool ShouldUpdatePosition() => false;

    internal static Vector2 Focus(Player player)
    {
        Vector2 cursor = player.MountedCenter + WyrmArt.Limit(Main.MouseWorld - player.MountedCenter, 1400);
        Vector2 focus = cursor;
        float range = 160;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || !n.WithinRange(cursor, range) || !n.WithinRange(player.Center, 1600))
                continue;
            range = n.Distance(cursor);
            focus = n.Center;
        }
        return focus;
    }

    internal Vector2 Vertex(int slot) =>
        orbitCenter + (Projectile.ai[0] * .047f + slot * MathHelper.TwoPi / 3).ToRotationVector2() * 178;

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
            Vector2 focus = Focus(Owner);
            // A channelled item cannot start a second use animation. Accept the press here too.
            bool right = Main.mouseRight && !Owner.mouseInterface;
            if (right && !rightDown && WeaveChainSigil.Collapse(Owner, focus))
            {
                Owner.SetDummyItemTime(1);
                Projectile.Kill();
                return;
            }
            rightDown = right;
            if (Projectile.ai[0] > 0 && (!Owner.channel ||
                Projectile.ai[0] % Owner.HeldItem.useTime == 0 && !Owner.CheckMana(Owner.HeldItem, pay: true)))
            {
                Projectile.Kill();
                return;
            }
            Projectile.ai[1] = focus.X;
            Projectile.ai[2] = focus.Y;
            if (Projectile.ai[0] % 4 == 0 && Vector2.DistanceSquared(sent, focus) > 4)
            {
                sent = focus;
                Projectile.netUpdate = true;
            }
        }
        // Keep the beam endpoints on the foe while easing the orbit through abrupt changes of aim.
        orbitCenter = Projectile.ai[0] == 0 ? Center : Center + WyrmArt.Limit((orbitCenter - Center) * .55f, 68);
        Projectile.ai[0]++;
        Vector2 aim = (Center - Owner.MountedCenter).SafeNormalize(Vector2.UnitX * Owner.direction);
        Hold(aim);
        Projectile.Center = Owner.MountedCenter + aim * 66;
        Projectile.rotation = aim.ToRotation();
    }

    // The staff owns one cutting area. Each sigil owns a separate piercing beam.
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 point = targetHitbox.Center.ToVector2();
        bool inside = true;
        for (int i = 0; i < 3; i++)
        {
            Vector2 a = Vertex(i), b = Vertex((i + 1) % 3);
            if (WyrmArt.IntersectsLine(targetHitbox, a, b, 18))
                return true;
            inside &= (b.X - a.X) * (point.Y - a.Y) >= (b.Y - a.Y) * (point.X - a.X);
        }
        return inside;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= .5f;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color soul = WyrmArt.Soul(2);
        DrawItem(Owner.MountedCenter, Projectile.rotation + MathHelper.PiOver4, new Vector2(.06f, .94f), 1.38f);
        WyrmArt.Core(Projectile.Center, soul, Projectile.ai[0] * .08f, .72f);
        WyrmArt.Core(Center, soul, -Projectile.ai[0] * .08f, Power * .92f);
        WyrmArt.Light("SoulStar", Center, Color.Lavender * .82f, Projectile.ai[0] * .035f, Power * 1.15f);
        for (int i = 0; i < 3; i++)
            WyrmStripDrawer.DrawBeam(Vertex(i), Vertex((i + 1) % 3), soul, 16, 1, false);
        return false;
    }
}
