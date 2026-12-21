using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.Projectiles.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;

public sealed class SketchGunKatNPC : ChargingSketch
{
    protected override int Contact => 80;
    protected override int Interval => 73;
    protected override int Warning => 35;
    protected override int Count => 2;
    protected override bool Dashing => Book?.Current == Move.Ram;

    protected override void MoveSketch(BlankNotebookBoss book, Player player)
    {
        if (book.Current is Move.Bombs or Move.Arcs && Time <= 32)
        {
            NPC.spriteDirection = (int)NPC.ai[2];
            return;
        }
        base.MoveSketch(book, player);
    }

    protected override void Attack(BlankNotebookBoss book, Player player)
    {
        NPC.ai[2] = player.Center.X < NPC.Center.X ? -1 : 1;
        Vector2 muzzle = NPC.Center + new Vector2(82 * NPC.ai[2], 26);
        Vector2 delta = player.Center - muzzle;
        int count = book.Bold ? 3 : 2;
        switch (book.Current)
        {
            case Move.Bombs:
                for (int i = -count; i <= count; i++)
                    book.Fire<GunKatBombProj>(muzzle, delta + new Vector2(172 * i, 115 * (i % 2)), 45, (i + count) * 4);
                break;
            case Move.Arcs:
                int gap = book.Bold ? 5 : 8;
                for (int i = -count; i <= count; i++)
                    book.Fire<GunKatArcProj>(muzzle, delta.SafeNormalize(Vector2.UnitX).RotatedBy(i * .12), 36, (i + count) * gap);
                break;
            case Move.Ram:
                Lock(player, 0);
                break;
        }
    }
}
