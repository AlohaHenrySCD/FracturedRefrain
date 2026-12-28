using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.DrawLayers.StarterWeaponVfx;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FloatstonePebble : ModProjectile
{
    public override string LocalizationCategory => "Floatstone.Projectiles";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        // Center the hitbox on the stone at (7, 6), leaving the string below it.
        DrawOffsetX = -2;
        DrawOriginOffsetY = -1;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = true;
        Projectile.aiStyle = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 55;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (Projectile.ai[0] == 2)
        {
            Projectile.timeLeft = System.Math.Min(Projectile.timeLeft, 10);
            Projectile.scale = .65f;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        bool charged = Projectile.ai[0] == 1;
        bool chip = Projectile.ai[0] == 2;
        float visibility = Visibility(Projectile);
        Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float angle = forward.ToRotation();
        Vector2 tip = Projectile.Center;
        int age = (chip ? 10 : 55) - Projectile.timeLeft;
        float length = System.Math.Min(charged ? 68 : chip ? 30 : 36, age * (chip ? 8 : 16));
        Color tint = charged ? new Color(255, 171, 43, 175) :
            chip ? new Color(255, 213, 98, 176) : new Color(146, 193, 219, 147) * .7f;
        Streak(tip, angle, length, charged ? 21 : 11, tint * visibility);
        lightColor = Color.Lerp(lightColor, Color.White, charged || chip ? .72f : .32f);
        if (charged)
        {
            // Three grains shed sideways and fade within the tail, without persistent dust.
            Vector2 normal = new(-forward.Y, forward.X);
            for (int i = 0; i < 3; i++)
            {
                float t = (age + i * 3) % 9 / 9f;
                float distance = 7 + 48 * t;
                if (distance > length)
                    continue;
                Vector2 grain = tip - forward * distance + normal * ((i == 1 ? -1 : 1) * (5 + 7 * t));
                Glint(grain, angle, 29, 18, new Color(255, 220, 102, 90) * ((1 - t) * visibility));
            }
            Glint(tip, angle + MathHelper.PiOver2, 70, 32, new Color(255, 220, 123, 120) * visibility);
        }
        else if (chip)
            Glint(tip, angle, 43, 23, new Color(255, 220, 123, 125) * visibility);
        return true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode != NetmodeID.Server && Projectile.ai[0] != 2)
        {
            bool split = Projectile.ai[0] == 1;
            Hit(Projectile.Center, Projectile.velocity.ToRotation(),
                split ? new Color(255, 201, 75, 120) : new Color(176, 218, 241, 152), split);
        }
        if (Projectile.ai[0] != 1 || Projectile.owner != Main.myPlayer)
            return;
        for (int i = -1; i <= 1; i++)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(i * .85f) * 8,
                Type, Projectile.damage / 2, 1, Projectile.owner, 2);
    }
}
