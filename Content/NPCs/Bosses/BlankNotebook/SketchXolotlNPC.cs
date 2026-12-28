using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.Projectiles.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;

public sealed class SketchXolotlNPC : NotebookSketch
{
    private float Threshold => System.Math.Max(1f, NPC.ai[3]);
    protected override bool Left => true;
    internal bool Interrupted => NPC.ai[1] >= Threshold;
    internal int RecoveryTick => (int)NPC.ai[2];
    private bool Drawing => Book?.Current == Move.Outline && Time < 150 && !Interrupted;
    protected override float Rotation => Interrupted ? 1.1f : 0;

    protected override void Attack(BlankNotebookBoss book, Player player)
    {
        if (book.Current == Move.Outline)
        {
            int count = 0;
            foreach (Player participant in Main.ActivePlayers)
                if (book.Present(participant))
                    count++;
            NPC.ai[3] = Common.LibraryBalance.Outline(count, Main.expertMode, Main.masterMode);
        }
        if (book.Current == Move.Skulls)
            for (int i = -1; i <= 1; i++)
                book.Fire<XolotlSkullProj>(NPC.Center, new Vector2(i * 7, -5), 36, parameter: player.whoAmI);
        if (book.Current == Move.Ink)
            for (int i = -1; i <= 1; i++)
                book.Fire<XolotlInkBlotProj>(NPC.Center, player.Center - NPC.Center + new Vector2(i * 225, 105 * i), 34);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Drawing || hit.Damage <= 0)
            return;
        NPC.ai[1] += hit.Damage;
        if (Interrupted)
            NPC.ai[2] = Time + 45;
        NPC.netUpdate = true;
    }

    protected override void MoveSketch(BlankNotebookBoss book, Player player)
    {
        if (book.Current != Move.Outline)
            base.MoveSketch(book, player);
    }

    protected override void Details(BlankNotebookBoss book)
    {
        if (!Drawing)
            return;
        Pencil.SketchRing(NPC.Center, 93, Pencil.EaseOutCubic(Time / 16f), 1, Pencil.Paper);
        Pencil.SketchRing(NPC.Center, 93, Time / 150f, 1, Pencil.Lead, 5);
        Vector2 top = NPC.Center - new Vector2(88, 112);
        Pencil.SketchLine(top, top + new Vector2(176, 0), 1, 1, Pencil.Lead, 12);
        Pencil.Line(top, top + new Vector2(176 * (1 - NPC.ai[1] / Threshold), 0), Pencil.Red, 8);
    }
}
