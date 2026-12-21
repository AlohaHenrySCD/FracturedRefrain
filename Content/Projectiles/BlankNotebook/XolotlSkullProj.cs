using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class XolotlSkullProj : NotebookShot
{
    protected override int Lifetime => 155;
    protected override int Size => 42;

    protected override void Step()
    {
        if (Age < 114)
        {
            if (Age >= 32 && Parameter < Main.maxPlayers)
            {
                Player player = Main.player[(int)Parameter];
                if (!BlankNotebookBoss.Present(player) && Main.netMode != NetmodeID.MultiplayerClient)
                    Parameter = Book.NPC.target;
                Aim = Vector2.Lerp(Aim, (player.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 8.5f, .085f);
            }
            Projectile.Center += Aim;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient && (Age == 114 || Age < 114 && Age % 25 == 0))
            Projectile.netUpdate = true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Age >= 144 ? Vector2.Distance(Projectile.Center, targetHitbox.Center.ToVector2()) < 151 : projHitbox.Intersects(targetHitbox);

    protected override void Draw()
    {
        if (Age < 32)
            Pencil.Dash(Start, Start + Aim * 32);
        if (Age >= 114)
            Pencil.Ring(Projectile.Center, 148, Age < 144 ? Pencil.Draft : Pencil.Red, dotted: Age < 144);
        if (Age >= 144)
            for (int i = 0; i < 12; i++)
                Pencil.Stroke(Projectile.Center, Projectile.Center + (i * MathHelper.Pi / 6).ToRotationVector2() * 145, 6);
        Sprite(Aim.X * .035f, Age >= 144 ? 1.7f : 1);
    }
}
