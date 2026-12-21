using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GiantPencilStabProj : NotebookShot
{
    protected override int Windup => 42;
    protected override int Lifetime => 73;
    private Vector2 Tip => Start - Vector2.UnitY * Math.Max(0, 50 - Age) * 54;
    private float Radius => Math.Max(0, Age - 50) * 11;

    protected override void Step()
    {
        if (Age <= 28)
        {
            if (!BlankNotebookBoss.Present(Main.player[(int)Parameter]) && Main.netMode != NetmodeID.MultiplayerClient)
                Parameter = Book.NPC.target;
            if (Parameter < Main.maxPlayers)
                Start = Main.player[(int)Parameter].Center;
            if (Age == 28 && Main.netMode != NetmodeID.MultiplayerClient)
                Projectile.netUpdate = true;
        }
        Projectile.Center = Live ? Tip - Vector2.UnitY * 192 : Start;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Age < 56 && Pencil.Touches(targetHitbox, Tip - Vector2.UnitY * 384, Tip, 42) ||
        Radius > 0 && Math.Abs(Vector2.Distance(targetHitbox.Center.ToVector2(), Start) - Radius) < 24;

    protected override void Draw()
    {
        if (Live)
        {
            if (Age < 56)
                Sprite();
            if (Radius > 0)
            {
                Pencil.Ring(Start, Radius - 3, Pencil.Paper);
                Pencil.Ring(Start, Radius, Pencil.Lead);
            }
            return;
        }
        Pencil.Dash(Start - Vector2.UnitY * 816, Start);
        Pencil.Ring(Start, 242, Pencil.Draft, dotted: true);
        float d = 12 + (Windup - Age) * 1.25f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 v = new(d, d * side);
            Pencil.Stroke(Start - v, Start + v, Age < 28 ? 4 : 7, Pencil.Red);
        }
    }
}
