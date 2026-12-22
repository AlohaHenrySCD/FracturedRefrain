using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchTetromino : GlitchKingProjectile
{
    protected override int Frames => 5;
    protected override int RawDamage => 30;
    protected override int Lifetime => 180;
    protected override Point Hitbox => new(60, 60);
    protected override int DrawRange => 1900;
    protected override float Scale => 1.5f;
    private int Warning => (Fast ? 30 : 45) + Variant * 4;
    protected override bool Armed => Age > Warning;
    protected override Color Tint => Armed ? Color.White : Color.White * 0.76f;

    protected override void Step()
    {
        Projectile.frame = Variant;
        if (Armed)
            Projectile.velocity.Y = Fast ? 24 : 19;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // Occupied cells of the five sprites in the source sheet's 48 px coordinate system.
        bool Cell(int x, int y, int w, int h) => targetHitbox.Intersects(new Rectangle(
            (int)(Projectile.Center.X + (x - 24) * Scale), (int)(Projectile.Center.Y + (y - 24) * Scale),
            (int)(w * Scale), (int)(h * Scale)));
        return Variant switch
        {
            0 => Cell(4, 20, 38, 8),
            1 => Cell(6, 6, 34, 34),
            2 => Cell(5, 12, 34, 10) || Cell(17, 24, 10, 10),
            3 => Cell(12, 6, 10, 34) || Cell(24, 30, 10, 10),
            _ => Cell(6, 12, 22, 10) || Cell(18, 24, 22, 10)
        };
    }

    protected override void DrawBehind()
    {
        if (Armed)
            return;
        float charge = Age / (float)Warning;
        Vector2 end = new(Origin.X, Center.Y + 800);
        Line(Origin, end, 62, Color.DeepPink * (0.07f + 0.12f * charge));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 shift = new(side * 31, 0);
            Line(Origin + shift, end + shift, 2, Color.HotPink * (0.28f + charge * 0.55f));
        }
        Line(Origin, Vector2.Lerp(Origin, end, charge), 3, Color.White * 0.55f);
    }
}
