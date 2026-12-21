using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GiantEraserSweepProj : NotebookShot
{
    protected override int Windup => 45;
    protected override int Lifetime => 143;
    protected override void Step() => Projectile.Center = Start + Aim * (Live ? (Age - 45) * 28 : 0);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Projectile.Center - Aim * 105, Projectile.Center + Aim * 105, 480);

    protected override void Draw()
    {
        if (Live)
        {
            Sprite(scale: 2.5f);
            return;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = Start + Vector2.UnitY * (240 * side);
            Pencil.Dash(edge, edge + Aim * 2560, Color.White, 6);
        }
        for (int x = 0; x < 2560; x += 100)
            Pencil.Line(Start + new Vector2(x, -230), Start + new Vector2(x + 75, 230), Pencil.Red * .55f, 4);
        Sprite(scale: 2.5f, opacity: .5f);
    }
}
