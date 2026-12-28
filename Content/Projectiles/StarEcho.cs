using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.DrawLayers.StarterWeaponVfx;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StarEcho : ModProjectile
{
    private int drawTime = 23;
    internal bool ShowingCut { get; private set; }
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 Point(float t) => Projectile.Center + Aim.RotatedBy(t) * 70;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 6;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.timeLeft = 23;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        // timeLeft may already have decremented by PreDraw. Remember the actual damage tick.
        drawTime = Projectile.timeLeft;
        ShowingCut = CanDamage() != false;
        if (drawTime == 8 && !Main.gameMenu)
            for (int i = -3; i <= 3; i++)
                Dust.NewDustPerfect(Point(i * .22f), DustID.IceTorch, Aim.RotatedBy(i * .22f) * 2).noGravity = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft is <= 8 and >= 5 ? null : false;
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) => modifiers.SourceDamage *= .7f;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        ClockLines.Hit(targetHitbox, Point(-.72f), Point(0), 32) ||
        ClockLines.Hit(targetHitbox, Point(0), Point(.72f), 32);

    public override bool? CanHitNPC(NPC target) =>
        Collision.CanHitLine(Projectile.Center, 1, 1, target.position, target.width, target.height) ? null : false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode != NetmodeID.Server)
            Hit(target.Hitbox.ClosestPointInRect(Point(0)), Aim.ToRotation(), new Color(166, 240, 255, 115));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        bool waiting = drawTime > 8;
        bool cutting = ShowingCut;
        float windup = MathHelper.Clamp((23 - drawTime) / 14f, 0, 1);
        float strength = Visibility(Projectile) * (waiting ? .34f + .22f * windup : cutting ? 1 : .075f * drawTime);
        Color ice = new Color(101, 204, 255, 158) * strength;
        float bearing = Aim.ToRotation();

        // Keep the whole footprint readable. Only the highlight sweeps across it.
        Vector2 from = Point(-.72f);
        for (int i = 0; i < 6; i++)
        {
            Vector2 to = Point((i - 2) * .24f);
            float taper = 1 - Math.Abs(i - 2.5f) * .22f;
            Stroke(from, to, (cutting ? 29 : 11) * taper, ice);
            if (cutting)
                Stroke(from, to, 11 * taper, new Color(232, 255, 255, 230) * strength);
            from = to;
        }
        if (waiting)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float t = side * (.72f - .64f * windup * windup);
                Streak(Point(t), bearing + t - side * MathHelper.PiOver2, 24, 9, Color.LightCyan * strength);
            }
        }
        else if (cutting)
        {
            float t = (6.5f - drawTime) * .42f;
            Glint(Point(t), bearing + t, 94, 42, new Color(181, 245, 255, 90) * (.83f * strength));
        }
        Glint(Point(0), bearing, waiting ? 48 : 66, 30, Color.White * strength);
        return false;
    }
}
