using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchBee : GlitchKingProjectile
{
    protected override int Frames => 2;
    protected override int RawDamage => 26;
    protected override int Lifetime => 225;
    protected override Point Hitbox => new(37, 29);
    protected override int DrawRange => 3600;
    private int Warning => (Fast ? 34 : 48) + Variant * 8;
    private Vector2 Direction => (Aim - Origin).SafeNormalize(Vector2.UnitY);
    protected override bool Armed => Age > Warning;

    protected override void Step()
    {
        Projectile.frame = Age / 3 % 2;
        Projectile.spriteDirection = Direction.X < 0 ? -1 : 1;
        if (Age == Warning + 1)
        {
            Projectile.velocity = Direction * (Fast ? 31 : 25);
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.7f }, Projectile.Center);
        }
    }

    protected override void DrawBehind()
    {
        if (Armed)
            return;
        Vector2 end = Origin + Direction * 3600;
        float t = Age / (float)Warning;
        Line(Origin, end, 30, Color.Orange * (0.06f + t * 0.1f));
        Line(Origin, end, 2, Color.Gold * (0.35f + t * 0.58f));
        Line(Origin + Direction * 18, Origin + Direction * (24 + t * 35), 6, Color.White * t);
    }
}
