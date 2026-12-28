using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// Both weapons pick one target at release. Only the shooter's input is used.
// A missed throw must continue past its target, never orbit or acquire a new one.
internal static class ReturnFlight
{
    internal const int OutwardTicks = 24;

    internal static int Focus(Vector2 from)
    {
        NPC focus = ArsenalWeapon.Nearest(Main.MouseWorld, 128);
        return focus != null && focus.WithinRange(from, 800) &&
            Collision.CanHitLine(from, 1, 1, focus.position, focus.width, focus.height)
            ? focus.whoAmI + 1 : 0;
    }

    internal static void Guide(Projectile p, float focus, float turn)
    {
        int slot = (int)focus - 1;
        if ((uint)slot >= Main.maxNPCs) return;
        NPC target = Main.npc[slot];
        if (!target.CanBeChasedBy()) return;
        Vector2 delta = target.Center - p.Center;
        // Derive the cutoff from geometry. Remote clients do not record the shooter's hits.
        if (Vector2.Dot(delta, p.velocity) <= 0 || delta.LengthSquared() > 800 * 800 ||
            p.Hitbox.Intersects(target.Hitbox)) return;
        float change = MathHelper.WrapAngle(delta.ToRotation() - p.velocity.ToRotation());
        p.velocity = p.velocity.RotatedBy(Math.Clamp(change, -turn, turn));
    }

    internal static bool Recall(Projectile p, Player owner, float speed)
    {
        Vector2 delta = owner.MountedCenter - p.Center;
        if (delta.LengthSquared() <= speed * speed)
        {
            p.Kill();
            return false;
        }
        p.velocity = delta.SafeNormalize(Vector2.UnitX) * speed;
        return true;
    }

    internal static bool RepeatedSegment(Projectile p, NPC n) =>
        (uint)n.realLife < Main.maxNPCs && p.localNPCImmunity[n.realLife] != 0;

    internal static void Mark(Projectile p, NPC n)
    {
        if ((uint)n.realLife < Main.maxNPCs)
            p.localNPCImmunity[n.realLife] = -1;
    }
}
