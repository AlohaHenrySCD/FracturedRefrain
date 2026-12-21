using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightboneBowHoldout : WyrmPlayerShot
{
    public override void SetDefaults() => Defaults(12, 11, DamageClass.Ranged, -1);
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    // Each volley owns one animation. Never extend itemTime or consume ammunition here.
    public override void AI()
    {
        if (!Owner.active || Owner.dead || Owner.CCed || Owner.noItems || Owner.HeldItem.ModItem is not BlightboneBow)
        {
            Projectile.Kill();
            return;
        }
        if (Projectile.localAI[0]++ == 0)
            Projectile.timeLeft = (int)Projectile.ai[0];
        Projectile.Center = Owner.MountedCenter + Projectile.velocity * 24;
        Owner.heldProj = Projectile.whoAmI;
        if (Main.netMode != NetmodeID.Server)
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                Projectile.velocity.ToRotation() - MathHelper.PiOver2);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        float draw = 1 - Projectile.timeLeft / Projectile.ai[0];
        Vector2 dir = Projectile.velocity;
        Vector2 limb = dir.RotatedBy(MathHelper.PiOver2) * 27;
        Vector2 nock = Projectile.Center - dir * (12 + draw * 20);
        for (int sign = -1; sign <= 1; sign += 2)
            WyrmStripDrawer.DrawSegment(Main.spriteBatch, Projectile.Center - dir * 14 + limb * sign,
                nock, Color.Lerp(WyrmArt.Soul(1), Color.White, draw), 7);
        DrawItem(Projectile.Center, dir.ToRotation(), new Vector2(.5f), 1.28f);
        WyrmArt.Light("SoulStar", nock, WyrmArt.Soul(1), draw * 3, .22f + draw * .58f);
        return false;
    }
}
