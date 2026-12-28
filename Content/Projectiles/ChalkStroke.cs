using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.DrawLayers.StarterWeaponVfx;

namespace FracturedRefrain.Content.Projectiles;

public sealed class ChalkStroke : ModProjectile
{
    private bool Triangle => Projectile.ai[2] == 1;
    private Vector2 A => Projectile.Center;
    private Vector2 B => new(Projectile.ai[0], Projectile.ai[1]);
    private Vector2 C => A + Projectile.velocity;

    public override void SetStaticDefaults()
    {
        // A can be off-screen while the opposite edge still crosses the view.
        if (Main.netMode != NetmodeID.Server)
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1130;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.timeLeft = 10;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft == 10 && (Triangle || Projectile.localAI[0] < 2) ? null : false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Projectile.localAI[0]++;
        if (Main.netMode != NetmodeID.Server)
        {
            Rectangle hitbox = target.Hitbox;
            Vector2 point = NearestStroke(hitbox, out Vector2 incoming);
            Hit(hitbox.ClosestPointInRect(point), incoming.ToRotation(),
                Triangle ? new Color(255, 202, 84, 142) : new Color(168, 239, 255, 142));
        }
    }

    internal Vector2 NearestStroke(Rectangle hitbox, out Vector2 incoming)
    {
        Vector2 point = hitbox.TopLeft() + hitbox.Size() * .5f;
        bool triangle = Triangle;
        Vector2 nearest = A, edge = Vector2.Zero;
        float best = float.PositiveInfinity;
        void Consider(Vector2 start, Vector2 end)
        {
            if (start == end)
                return;
            Vector2 candidate = Utils.ClosestPointOnLine(point, start, end);
            float distance = point.DistanceSQ(candidate);
            // Only rank edges that touched the NPC. A plain ray has just one possible source.
            if (distance < best && (!triangle || ClockLines.Hit(hitbox, start, end, 26)))
            {
                best = distance;
                nearest = candidate;
                edge = end - start;
            }
        }

        Consider(A, B);
        if (triangle)
        {
            Consider(B, C);
            Consider(C, A);
        }
        // OnHitNPC already confirmed a hit. With no nonzero edge, only the burst remains.
        incoming = edge == Vector2.Zero ? (point - A).SafeNormalize(Vector2.UnitX) : edge;
        return nearest;
    }

    public override bool? CanHitNPC(NPC target) =>
        !Triangle && Projectile.localAI[0] >= 2 ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Triangle)
            return ClockLines.Hit(targetHitbox, A, B, 8);
        return ClockLines.Hit(targetHitbox, A, B, 26) || ClockLines.Hit(targetHitbox, B, C, 26)
            || ClockLines.Hit(targetHitbox, C, A, 26) || targetHitbox.Intersects(Utils.CenteredRectangle(A, new Vector2(48)));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        float life = Math.Min(1, Projectile.timeLeft / 9f);
        float fade = Visibility(Projectile) * life;
        if (!Triangle)
        {
            DrawChalk(life, fade);
            return false;
        }

        Color gold = new Color(255, 185, 58, 195) * fade;
        if (ThinTriangle(A, B, C, out Vector2 from, out Vector2 to))
            Stroke(from, to, 15 * life, gold);
        else
        {
            Stroke(A, B, 15 * life, gold);
            Stroke(B, C, 15 * life, gold);
            Stroke(C, A, 15 * life, gold);
        }
        if (Vector2.DistanceSquared(A, B) > 16 * 16)
            Glint(B, .4f, 46, 31, gold);
        if (Vector2.DistanceSquared(A, C) > 16 * 16 && Vector2.DistanceSquared(B, C) > 16 * 16)
            Glint(C, -.4f, 46, 31, gold);

        // The last point always bursts, even on three identical clicks. Keep its center open as it fades.
        for (int i = 0; i < 3; i++)
        {
            float angle = -MathHelper.PiOver2 + i * MathHelper.TwoPi / 3;
            Vector2 tip = A + angle.ToRotationVector2() * (24 - 16 * life * life);
            Streak(tip, angle, 9 + 17 * life, 14, gold);
        }
        Glint(A, .35f, 86 * life, 64 * life, new Color(255, 229, 151, 172) * fade);
        return false;
    }

    private void DrawChalk(float life, float fade)
    {
        Vector2 delta = B - A;
        float length = delta.Length();
        float angle = delta.ToRotation();
        // Instant continuous hairline with broken, drifting chalk along the sides.
        Stroke(A, B, 5 + 4 * life, new Color(177, 229, 250, 209) * (fade * life));
        Vector2 normal = delta.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        int count = Math.Min(7, (int)(length / 36));
        for (int i = 0; i < count; i++)
        {
            float t = (i + (i % 2 == 0 ? .84f : .63f)) / count;
            Vector2 tip = A + delta * t + normal * ((i % 2 == 0 ? -1 : 1) * (7 - 5 * life));
            Streak(tip, angle, length / count * .71f, 6, Color.LightCyan * (.77f * fade));
        }
        Glint(B, angle, 58, 34, new Color(167, 235, 255, 180) * fade);
    }

    // Nearly collinear edges otherwise stack twice along the same path. Draw their span once.
    internal static bool ThinTriangle(Vector2 a, Vector2 b, Vector2 c, out Vector2 from, out Vector2 to)
    {
        float ab = Vector2.DistanceSquared(a, b), bc = Vector2.DistanceSquared(b, c), ca = Vector2.DistanceSquared(c, a);
        (from, to) = ab >= bc && ab >= ca ? (a, b) : bc >= ca ? (b, c) : (c, a);
        float area2 = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        return area2 * area2 <= 36 * Vector2.DistanceSquared(from, to);
    }
}
