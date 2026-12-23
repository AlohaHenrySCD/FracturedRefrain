using System;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.SteelShudder;

internal sealed class HolyRound : SteelRound;
internal sealed class DarkRound : SteelRound;
internal sealed class FireRound : SteelRound;
internal sealed class WaterRound : SteelRound;
internal sealed class IceRound : SteelRound;
internal sealed class LightningRound : SteelRound;
internal sealed class ExplosiveRound : SteelRound;

internal sealed class RoundBurst : ModProjectile
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 112;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanHitNPC(NPC target) => target.CanBeChasedBy(Projectile) &&
        target.whoAmI + 1 != Projectile.ai[1] && (Projectile.ai[0] == 0 || Projectile.ai[0] == target.whoAmI + 1) &&
        Collision.CanHitLine(Projectile.Center, 1, 1, target.Center, 1, 1) ? null : false;

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server || Projectile.timeLeft != 2) return;
        int dust = Projectile.ai[0] != 0 ? DustID.Electric : Projectile.ai[2] != 0 ? DustID.Torch : DustID.GoldFlame;
        for (int i = 0; i < 14; i++)
            Dust.NewDustPerfect(Projectile.Center, dust, Vector2.UnitX.RotatedBy(i * MathHelper.TwoPi / 14) * 4).noGravity = true;
    }
}
