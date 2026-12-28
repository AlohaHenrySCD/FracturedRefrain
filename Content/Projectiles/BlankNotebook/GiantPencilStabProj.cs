using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GiantPencilStabProj : NotebookShot
{
    private const int Impact = 50;
    private const int Reach = 242;
    protected override int Windup => 42;
    protected override int Lifetime => 83;
    // The tip reaches the cross early. The graphite burst keeps its own clock.
    private Vector2 Tip => Start - Vector2.UnitY * Math.Max(0, Impact - Windup - (Age - Windup) * BossPace.Speed) * 54;
    private float Radius => Math.Max(0, Age - Impact) * 11;

    protected override void Step()
    {
        if (Age <= 28)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if ((uint)Parameter >= Main.maxPlayers || Book?.Present(Main.player[(int)Parameter]) != true)
                {
                    Parameter = Book.NPC.target;
                    Projectile.netUpdate = true;
                }
                if ((uint)Parameter < Main.maxPlayers)
                    Start = Main.player[(int)Parameter].Center;
                if (Age == 28)
                    Projectile.netUpdate = true;
            }
            else if (Age < 28 && (uint)Parameter < Main.maxPlayers)
                Start = Main.player[(int)Parameter].Center;
        }
        Projectile.Center = Live ? Tip - Vector2.UnitY * 192 : Start;
        if (Age == Impact)
            Scraps(Start, 25, 9, true);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Age < 56 && Pencil.Touches(targetHitbox, Tip - Vector2.UnitY * 384, Tip, 42) ||
        Radius > 0 && Math.Abs(Vector2.Distance(targetHitbox.Center.ToVector2(), Start) - Radius) < 24;

    protected override void Draw()
    {
        if (Live)
        {
            DrawSketchSprite(opacity: 1 - Pencil.SmoothStep((Age - 56) / 9f));
            if (Radius > 0)
            {
                float alpha = FadeOut * (1 - .28f * Pencil.Unit(Radius / Reach));
                Pencil.SketchRing(Start, Radius, 1, alpha, Pencil.Lead, 6);
                Pencil.SketchRing(Start, Radius - 15, 1, alpha * .7f, Pencil.Draft);
            }
            return;
        }
        Vector2 mark = Age < 28 && (uint)Parameter < Main.maxPlayers ? Main.player[(int)Parameter].Center : Start;
        Pencil.SketchDash(mark - Vector2.UnitY * 816, mark, Guide, 1, Pencil.Draft, 3, Heat);
        Pencil.SketchRing(mark, Reach, Guide, .8f, Pencil.Draft, 3, Heat);
        Vector2 tip = mark;
        for (int i = 0; i < 2; i++)
        {
            float t = Pencil.EaseInOutSine((Age - i * 13) / 12f);
            Vector2 v = new(49, i == 0 ? 49 : -49);
            Pencil.SketchLine(mark - v, mark + v, t, 1, Pencil.Red, Age < 28 ? 4 : 7, Heat);
            if (i == 0 || Age >= 13)
                tip = mark + v * (2 * t - 1);
        }
        float lift = Pencil.EaseInOutSine((Age - 26) / 16f);
        float tilt = .43f * (1 - lift);
        tip = Vector2.Lerp(tip, mark - Vector2.UnitY * ((Impact - Windup) * 54), lift);
        DrawSketchSprite(tilt, opacity: .52f + lift * .48f, position: tip - Vector2.UnitY.RotatedBy(tilt) * 192);
    }
}
