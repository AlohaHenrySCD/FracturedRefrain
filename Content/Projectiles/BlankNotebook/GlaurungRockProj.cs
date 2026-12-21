using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungRockProj : NotebookShot
{
    protected override int Lifetime => 104;
    protected override int Windup => 40;
    protected override int Size => 64;
    protected override void Step() => Projectile.Center = Start + Aim * (Live ? (Age - Windup) * 24 : 0);

    protected override void Draw()
    {
        if (!Live)
            Pencil.Dash(Start, Start + Aim * 1520, width: 5);
        Sprite(Age * .09f);
    }
}
