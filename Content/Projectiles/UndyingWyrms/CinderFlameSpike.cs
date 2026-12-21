using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class CinderFlameSpike : WyrmHazard
{
    private int Delay => (int)Projectile.ai[0];
    protected override int Duration => Delay > 0 ? Delay + 14 : 100;
    protected override bool Dangerous => Age >= Delay;

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        if (Dangerous)
            Trail(0);
        if (Delay > 0 && Age == Delay)
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(0));
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Delay == 0 ? null : WyrmArt.Band(targetHitbox, Projectile.Center, 0, 96);

    public override bool PreDraw(ref Color lightColor)
    {
        lightColor = Color.White;
        if (Main.netMode != NetmodeID.Server && Delay > 0)
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, 48, Dangerous ? Color.White : WyrmArt.Soul(0), Dangerous ? 5 : 2);
        return true;
    }
}
