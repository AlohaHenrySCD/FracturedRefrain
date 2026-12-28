using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Content.Projectiles.ClockworkMotion;

namespace FracturedRefrain.Content.Projectiles;

public sealed class OrreryDial : ModProjectile
{
    private ClockworkMotion motion;
    private Vector2 previousHand;
    private Vector2 olderHand;
    private ref float Age => ref Projectile.ai[0];
    private float Radius => Math.Min(64, 10 + Age * 3);
    private Vector2 Hand => Projectile.Center + ((Age <= 26 ? Age : 52 - Age) * .46f).ToRotationVector2() * Radius;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.timeLeft = 44;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity = Vector2.Zero;
        Projectile.netUpdate = true;
        return false;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server && Age < 39)
        {
            // Sample before movement, so a wall stop and the pull back both bend the trail.
            Vector2 hand = Hand;
            olderHand = Age <= 1 || Age == 26 || Vector2.DistanceSquared(hand, previousHand) > 64 * 64
                ? hand : previousHand;
            previousHand = hand;
        }
        Age++;
        if (Age == 17)
            Projectile.velocity = Vector2.Zero;
        if (Age == 27 || Age == 39)
            Array.Clear(Projectile.localNPCImmunity);
        if (Age >= 27 && Age < 39)
            Projectile.velocity = (Main.player[Projectile.owner].MountedCenter - Projectile.Center) * .035f;
        if (Age >= 39)
            Projectile.velocity = Vector2.Zero;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Age >= 39 ? Vector2.DistanceSquared(targetHitbox.ClosestPointInRect(Projectile.Center), Projectile.Center) <= 76 * 76
            : ClockLines.Hit(targetHitbox, Projectile.Center, Hand, 22);

    public override bool? CanHitNPC(NPC target) =>
        Collision.CanHitLine(Projectile.Center, 1, 1, target.position, target.width, target.height) ? null : false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        motion.RecordHit(target, Age >= 39 ? Projectile.Center : Hand, Age is >= 27 and < 39 ? Cyan : Gold);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Age < 39)
            DrawSweep(lightColor);
        else
            DrawBurst();
        motion.DrawHit();
        return false;
    }

    private void DrawSweep(Color light)
    {
        bool reverse = Age >= 27;
        Color tint = reverse ? Cyan : Gold;
        Vector2 center = Projectile.Center;
        Vector2 hand = Hand;
        float angle = (hand - center).ToRotation();
        float turn = reverse ? MathF.Exp((27 - Age) * .3f) : 0;
        if (Vector2.DistanceSquared(hand, previousHand) < 64 * 64)
        {
            Streak(olderHand, previousHand, tint * .32f, 12);
            Streak(previousHand, hand, tint * .74f, 19);
        }
        Glow(center, 63, tint * .32f);
        Blade(hand, angle, Radius / 74, Color.Lerp(light, Color.White, .85f));
        Streak(center, hand, tint * .65f, 13);

        // Keep the crown upright. The case tilts against travel and kicks once on reversal.
        Texture2D watch = Item<Items.Weapons.PocketOrrery>();
        float tilt = MathHelper.Clamp(Projectile.velocity.X * .013f, -.27f, .27f) + turn * .38f;
        float scale = .42f + Radius * .004f + turn * .13f - Math.Max(0, Age - 35) * .07f;
        Main.EntitySpriteDraw(watch, center - Main.screenPosition, null, Color.Lerp(light, Color.White, .75f),
            tilt, new Vector2(20, 32), scale, SpriteEffects.None);
        Star(center, angle, 19 + 23 * turn, tint);
        Star(hand, angle, 37 + 17 * turn, tint);
    }

    private void DrawBurst()
    {
        float fade = MathHelper.Clamp((45 - Age) / 6f, 0, 1);
        Vector2 center = Projectile.Center;
        float start = (52 - 38) * .46f;
        bool fallback = !ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out _);
        for (int i = 0; i < 7; i++)
        {
            float angle = start + i * MathHelper.TwoPi / 7;
            Vector2 tip = center + angle.ToRotationVector2() * 76;
            Vector2 tail = center + (angle + .21f * fade).ToRotationVector2() * (72 - 63 * fade);
            Color tint = i % 2 == 0 ? Gold : Cyan;
            if (fallback)
                Blade(tip, angle, .36f * fade, Color.White * fade);
            else
                Streak(tail, tip, tint * (.78f * fade), 22);
            Star(tip, angle, 16 + 16 * fade, tint * fade);
        }
        Glow(center, 118, Cyan * (.42f * fade));
        Star(center, start, 85 * fade, Gold * fade);
    }
}
