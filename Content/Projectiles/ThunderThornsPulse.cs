using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class ThunderThornsPulse : ModProjectile
{
    private const int Radius = 112;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Radius * 2;
        Projectile.friendly = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.timeLeft = 12;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server || Projectile.timeLeft != 12)
            return;

        SoundEngine.PlaySound(SoundID.Item122, Projectile.Center);
        if (Projectile.owner != Main.myPlayer && Projectile.owner < Main.maxPlayers)
            Main.player[Projectile.owner].GetModPlayer<AzureLoongPlayer>().StartThornsCooldown();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.DistanceSquared(Projectile.Center, targetHitbox.ClosestPointInRect(Projectile.Center)) <= Radius * Radius;

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft / 12f;
        Vector2 center = Projectile.Center;
        for (int i = 0; i < 16; i++)
        {
            Vector2 start = (MathHelper.TwoPi * i / 16).ToRotationVector2() * Radius;
            LoongArc.DrawArc(center + start, center + start.RotatedBy(MathHelper.TwoPi / 16), fade);
        }
        lightColor = Color.White * fade;
        return true;
    }
}
