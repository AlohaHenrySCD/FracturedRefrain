using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class CinderCorridorPillar : WyrmHazard
{
    private const int Warning = 56;
    private const float Width = 32;
    private Vector2 End => Projectile.Center + new Vector2(Projectile.ai[0], Projectile.ai[1]);
    protected override bool Stationary => true;
    protected override int Duration => Warning + 36;
    protected override bool Dangerous => Age >= Warning;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    internal bool Near(Vector2 point, float margin) =>
        WyrmArt.IntersectsLine(Utils.CenteredRectangle(point, Vector2.One * margin * 2), Projectile.Center, End, Width);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Dangerous && WyrmArt.IntersectsLine(targetHitbox, Projectile.Center, End, Width);

    public override void AI() => BeamSound(Warning, 0);

    public override bool PreDraw(ref Color lightColor)
    {
        WyrmStripDrawer.DrawBeam(Projectile.Center, End, WyrmArt.Soul(0), Width, Age / (float)Warning, !Dangerous);
        return false;
    }
}
