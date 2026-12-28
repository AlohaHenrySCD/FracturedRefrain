using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Content.Projectiles.ClockworkMotion;

namespace FracturedRefrain.Content.Projectiles;

public sealed class HourThrust : ModProjectile
{
    private ClockworkMotion motion;
    private bool Heavy => Projectile.ai[0] == 5;
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 Tip => Projectile.Center + Aim * (Heavy ? 96 :
        76 * (.6f + .4f * MathF.Sin(MathHelper.Pi * Projectile.timeLeft / 10)));

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.timeLeft = 10;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ownerHitCheck = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.HeldItem.type != ModContent.ItemType<Items.Weapons.HourRapier>())
            Projectile.Kill();
        Projectile.Center = owner.MountedCenter;
    }

    public override bool? CanDamage() => Heavy && Projectile.timeLeft > 5 ? false : null;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        ClockLines.Hit(targetHitbox, Projectile.Center, Tip, Heavy ? 22 : 12);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        motion.RecordHit(target, Tip, Heavy ? Cyan : Gold);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 axis = Aim;
        Vector2 tip = Tip;
        float angle = axis.ToRotation();
        if (Heavy)
        {
            // Wind the ghost backwards into alignment. It only lights along the full reach when live.
            float wind = Math.Max(0, Projectile.timeLeft - 5) / 5f;
            float offset = wind * wind * 1.25f;
            Vector2 ghost = Projectile.Center + (angle + offset).ToRotationVector2() * (96 - 26 * wind);
            if (wind > 0)
            {
                Vector2 previous = Projectile.Center + (angle + offset + .32f).ToRotationVector2() * 70;
                Streak(previous, ghost, Cyan * .55f, 16);
                Blade(ghost, angle + offset, .95f, Cyan * (.62f - .42f * wind));
            }
            else
            {
                float fade = Projectile.timeLeft / 5f;
                Streak(tip, Projectile.Center, Cyan * (.7f * fade), 30);
                Blade(tip, angle, 1.25f, new Color(98, 255, 255, 95) * fade);
                Star(tip, angle, 25 + 30 * fade, Cyan * fade);
            }
        }
        else
        {
            float extension = MathF.Sin(MathHelper.Pi * Projectile.timeLeft / 10);
            float pull = Projectile.timeLeft > 5 ? -1 : 1;
            Vector2 echo = tip + axis * (pull * 14 * (1 - extension));
            Blade(echo, angle, .86f, Gold * .24f);
            Streak(Projectile.Center, tip, Gold * .48f, 15);
            Blade(tip, angle, .86f, Color.Lerp(lightColor, Color.White, .76f));
            Star(tip, angle, 16 + 18 * extension, Gold * .92f);
            for (int i = 0; i < Math.Min(4, Projectile.ai[0]); i++)
            {
                float mark = angle - 1.65f + i * .34f - extension * .18f;
                Star(Projectile.Center + mark.ToRotationVector2() * 24, mark, 15, Cyan);
            }
        }
        motion.DrawHit();
        return false;
    }
}
