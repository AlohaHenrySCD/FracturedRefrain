using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchBeam : GlitchKingProjectile
{
    internal const int Length = 880, Width = 28;
    protected override int Frames => 2;
    protected override int RawDamage => 28;
    protected override int Lifetime => 145;
    protected override Point Hitbox => new(27, 27);
    protected override int DrawRange => 1100;
    private Vector2 End => Origin + Projectile.velocity * Length;
    public override bool ShouldUpdatePosition() => Variant == 0;

    protected override void Step()
    {
        Projectile.frame = 1;
        if (Variant != 0 && Age > 16)
            Projectile.Kill();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Variant == 0)
            return null;
        float distance = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Origin, End, Width, ref distance);
    }

    protected override void DrawBehind()
    {
        if (Variant == 0)
        {
            Line(Projectile.Center, Projectile.Center - Projectile.velocity * 2, 7, Color.Cyan * 0.52f);
            return;
        }
        Line(Origin, End, Width, Color.OrangeRed * 0.88f);
        Line(Origin, End, 15, Color.Gold);
        Line(Origin, End, 6, Color.White);
        for (int i = 24 + Age % 4 * 8; i < Length; i += 48)
        {
            Vector2 p = Origin + Projectile.velocity * i;
            Line(p, p + Projectile.velocity * 12, 21, Color.LightYellow * 0.7f);
        }
    }
}
