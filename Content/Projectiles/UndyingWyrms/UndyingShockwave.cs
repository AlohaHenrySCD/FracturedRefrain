using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingShockwave : WyrmHazard
{
    private const float Width = 18;
    private float Radius => 42 + Age * 8;
    protected override int Duration => 88;
    protected override bool Stationary => true;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        WyrmArt.Band(targetHitbox, Projectile.Center, Radius, Width);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Radius, WyrmArt.Soul(0) * .82f, Width);
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Radius, Color.White, 4);
        }
        return false;
    }
}
