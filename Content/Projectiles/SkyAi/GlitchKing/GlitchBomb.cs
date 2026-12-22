using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchBomb : GlitchKingProjectile
{
    protected override int Frames => 3;
    protected override int RawDamage => 28;
    protected override int Lifetime => 120;
    protected override Point Hitbox => new(36, 36);
    protected override int DrawRange => 1150;
    private int Fuse => (Fast ? 52 : 74) + Variant * 7;
    protected override bool Armed => false;

    protected override void Step()
    {
        int left = Fuse - Age;
        // The spawn position is the detonation node. Finish falling before the cross lights up.
        float fall = MathHelper.Clamp(Age / 16f, 0, 1);
        Projectile.Center = Origin - Vector2.UnitY * (1 - fall * fall) *
            System.Math.Min(240, Origin.Y - Center.Y + 760);
        Projectile.frame = left > 36 ? 0 : 1 + Age / (left > 16 ? 5 : 2) % 2;
        if (left > 0)
            return;
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.24f, Volume = 0.65f }, Origin);
        for (int i = 0; i < 4; i++)
            Spawn<GlitchBeam>(Boss, Origin, (i * MathHelper.PiOver2).ToRotationVector2(), 1);
        Projectile.Kill();
    }

    protected override void DrawBehind()
    {
        if (Fuse - Age > 36)
            return;
        for (int i = 0; i < 4; i++)
        {
            Vector2 end = Origin + (i * MathHelper.PiOver2).ToRotationVector2() * GlitchBeam.Length;
            Line(Origin, end, GlitchBeam.Width, Color.Red * 0.15f);
            Line(Origin, end, 2, Color.OrangeRed * 0.72f);
        }
    }
}
