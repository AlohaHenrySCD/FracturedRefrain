using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class XolotlSkullProj : NotebookShot
{
    private const int Stop = 114, Burst = 144;
    private const float Radius = 151;
    protected override int Lifetime => 162;
    protected override int Size => 42;

    protected override void Step()
    {
        if (Age < Stop)
        {
            if (Live && (uint)Parameter < Main.maxPlayers)
            {
                if (Book?.Present(Main.player[(int)Parameter]) != true && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    Parameter = Book.NPC.target;
                    Projectile.netUpdate = true;
                }
                Vector2 delta = Main.player[(int)Parameter].Center - Projectile.Center;
                Aim = Vector2.Lerp(Aim, delta.SafeNormalize(Vector2.UnitY) * 8.5f, .085f);
            }
            Projectile.Center += Aim * BossPace.Speed;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient && (Age == Stop || Age < Stop && Age % 25 == 0))
            Projectile.netUpdate = true;
        if (Age == Burst)
            Scraps(Projectile.Center, 16, 8);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Age >= Burst ? Vector2.Distance(Projectile.Center, targetHitbox.Center.ToVector2()) < Radius : projHitbox.Intersects(targetHitbox);

    protected override void Draw()
    {
        Vector2 center = Projectile.Center;
        if (!Live)
        {
            Pencil.SketchDash(Start, Start + Aim * (Windup * BossPace.Speed), Pencil.EaseOutCubic(Age / 14f), 1, Pencil.Draft, 3, Heat);
            for (int i = 0; i < 3; i++)
                Pencil.SketchArc(center, 65 - Age + i * 6, Age * .15f + i * 2, 2.8f,
                    Emergence, 1 - Age / (float)Windup, Pencil.Lead, 5);
        }
        if (Age >= Burst)
        {
            float t = Pencil.EaseOutBack((Age - Burst + 1) / 7f);
            Pencil.SketchRing(center, Radius, 1, FadeOut, Pencil.Red);
            Pencil.SketchBurst(center, Radius * t, 1, FadeOut, Pencil.Lead);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 1.26f + .18f * Pencil.Jitter(i);
                Pencil.SketchArc(center + angle.ToRotationVector2() * (94 * t), 33 * t,
                    angle + Age * .12f, 5.2f, 1, FadeOut, Pencil.Paper, 5);
            }
            return;
        }
        float charge = Pencil.Unit((Age - Stop) / 30f);
        DrawSketchSprite(Aim.X * .035f, 1 + charge * .45f, trail: Age < Stop);
        if (Age < Stop)
            return;
        float heat = Pencil.SmoothStep((Age - Burst + 10) / 10f);
        Pencil.SketchRing(center, Radius, Pencil.EaseInOutSine(charge * 1.2f), 1, Pencil.Draft, 3, heat);
        Span<Vector2> crack = stackalloc Vector2[6];
        for (int i = 0; i < 5; i++)
        {
            Vector2 axis = (i * 1.25f).ToRotationVector2();
            for (int j = 0; j < crack.Length; j++)
                crack[j] = center + axis.RotatedBy(.23f * Pencil.Jitter(i * 6 + j)) * (10 + j * 24);
            Pencil.SketchPolyline(crack, charge, .84f, Pencil.Lead, 2, heat: heat);
        }
    }
}
