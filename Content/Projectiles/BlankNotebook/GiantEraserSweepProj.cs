using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GiantEraserSweepProj : NotebookShot
{
    private const float Width = 480, Length = 2560;
    protected override int Windup => 45;
    private NotebookFlight Flight => new(Windup, 98);
    protected override int Lifetime => Flight.Lifetime;
    protected override void Step()
    {
        Projectile.Center = Start + Aim * (Flight.Travel(Age) * 28);
        if (Live && Main.netMode != NetmodeID.Server && Age % 2 == 0)
            for (int i = 0; i < 3; i++)
                Scraps(Projectile.Center + new Vector2(-100, Main.rand.NextFloat(-225, 225)), 2, 5);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Projectile.Center - Aim * 105, Projectile.Center + Aim * 105, Width);

    protected override void Draw()
    {
        if (Live)
        {
            float length = Math.Min(620, Vector2.Distance(Start, Projectile.Center));
            for (int i = 0; i < 16; i++)
            {
                Vector2 p = Projectile.Center - Aim * (length * i / 16);
                Pencil.Line(p, p - Aim * (length / 16), Color.White * (FadeOut * (16 - i) / 16), Width);
            }
            DrawSketchSprite(.015f * MathF.Sin(Age * .5f), 2.5f);
            return;
        }
        Span<Vector2> wave = stackalloc Vector2[97];
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < wave.Length; i++)
                wave[i] = Start + new Vector2(Length * i / 96, side * Width / 2 + 4 * MathF.Sin(i * .75f + Age * .14f));
            Pencil.SketchPolyline(wave, Guide, 1, Color.White, 6, true, Heat);
        }
        for (int i = 0; i < 36; i++)
        {
            Vector2 p = Start + new Vector2(70 * i, Width / 2);
            Pencil.Line(p, p + new Vector2(96, -Width) * Pencil.Unit(Guide * 37 - i),
                Pencil.Red * (.42f + Heat * .23f), 4 + Pencil.Jitter(i));
        }
        DrawSketchSprite(scale: 2.5f, opacity: .5f);
    }
}
