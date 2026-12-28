using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class ThunderThornsPulse : ModProjectile
{
    private const int Radius = 224;
    private const int Links = 12;
    private bool chained;
    private float Reach => Radius * MathHelper.Clamp((13 - Projectile.timeLeft) / 7f, 0, 1);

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
        if (Projectile.owner != Main.myPlayer && (uint)Projectile.owner < Main.maxPlayers)
            Main.player[Projectile.owner].GetModPlayer<AzureLoongPlayer>().StartThornsCooldown();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (chained || Main.netMode == NetmodeID.Server || Projectile.owner != Main.myPlayer)
            return;
        chained = true;
        LoongArc.CounterChain(Projectile, target, Radius);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.DistanceSquared(Projectile.Center, targetHitbox.ClosestPointInRect(Projectile.Center)) <= Reach * Reach;

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = Projectile.timeLeft / 12f;
        Vector2 center = Projectile.Center;
        for (int i = 0; i < Links; i++)
        {
            Vector2 link = (MathHelper.TwoPi * i / Links).ToRotationVector2() * Reach;
            LoongArc.DrawArc(center + link, center + link.RotatedBy(MathHelper.TwoPi / Links), fade);
            LoongArc.DrawArc(center + link - Vector2.UnitY * 112, center + link, fade, 3f);
        }
        return false;
    }
}
