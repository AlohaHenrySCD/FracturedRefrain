using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungClawSlashProj : NotebookShot
{
    protected override int Lifetime => 44;
    private Vector2 Offset(int index) => new Vector2(-Aim.Y, Aim.X) * (index * 40);
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = -1; i <= 1; i++)
            if (Pencil.Touches(targetHitbox, Start + Offset(i) - Aim * 188, Start + Offset(i) + Aim * 188, 18))
                return true;
        return false;
    }

    protected override void Draw()
    {
        if (Live)
            Sprite(Aim.ToRotation());
        else
            for (int i = -1; i <= 1; i++)
                Pencil.Dash(Start + Offset(i) - Aim * 188, Start + Offset(i) + Aim * 188);
    }
}
