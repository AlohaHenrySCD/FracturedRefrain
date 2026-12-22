using System;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchPaddleBall : GlitchKingProjectile
{
    protected override int Frames => 2;
    protected override int RawDamage => 25;
    protected override int Lifetime => 620;
    protected override Point Hitbox => new(32, 32);
    protected override float Scale => 1.4f;
    private int sounded;

    protected override void Step()
    {
        Vector2 pos = Projectile.Center - Center;
        Vector2 next = pos + Projectile.velocity;
        bool side = Math.Abs(next.X) >= 1560;
        bool deck = Math.Abs(next.Y) >= 792;
        if ((side || deck) && Variant < 4)
        {
            if (side)
                Projectile.velocity.X *= -1;
            if (deck)
                Projectile.velocity.Y *= -1;
            Projectile.ai[2]++;
            if (Authority)
                Projectile.netUpdate = true;
        }
        if (Main.netMode != NetmodeID.Server && Variant > sounded)
        {
            sounded = Variant;
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.5f + 0.3f * Variant, Volume = 0.75f }, Projectile.Center);
        }
        if (Variant >= 4)
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 8);
    }

    protected override void DrawBehind() =>
        Line(Projectile.Center, Projectile.Center - Projectile.velocity * 2.5f, 10, Color.HotPink * 0.33f);
}
