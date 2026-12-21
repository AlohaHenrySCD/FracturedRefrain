using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GunKatArcProj : NotebookShot
{
    protected override int Lifetime => 101;
    protected override void Step() => Projectile.Center = Start + Aim * (Live ? (Age - Windup) * 34 : 0);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Projectile.Center - Aim * 40, Projectile.Center + Aim * 40, 18);

    protected override void Draw()
    {
        if (!Live)
            Pencil.Dash(Start, Start + Aim * 2350);
        else
            Sprite(Aim.ToRotation());
    }
}
