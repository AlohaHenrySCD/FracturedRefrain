using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.Projectiles.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;

public sealed class SketchGlaurungNPC : NotebookSketch
{
    private readonly Vector2[] spine = new Vector2[17];
    protected override int Contact => 85;
    protected override bool Charging => Book?.Current == Move.Coil && Time is >= 42 and <= 190;
    protected override float Rotation => spine[1] == Vector2.Zero ? 0 :
        ((NPC.Center - spine[1]) * NPC.spriteDirection).ToRotation();

    protected override void Attack(BlankNotebookBoss book, Player player)
    {
        Vector2 center = BlankNotebookBoss.Gallery;
        Vector2 aim = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        switch (book.Current)
        {
            case Move.Coil:
                To = center;
                NPC.ai[1] = player.Center.X > center.X ? 1 : -1;
                break;
            case Move.Rocks:
                for (int i = -6; i <= 6; i++)
                {
                    float x = i == 0 ? player.Center.X : center.X + i * 192;
                    book.Fire<GlaurungRockProj>(new Vector2(x, center.Y - 720), Vector2.UnitY, 45, Math.Abs(i) * 6);
                }
                break;
            case Move.Claws:
                To = player.Center;
                for (int i = 0; i < 3; i++)
                    book.Fire<GlaurungClawSlashProj>(To, aim.RotatedBy((i - 1) * .87), 38, 24 + i * 40);
                break;
            case Move.Breath:
                book.Fire<GlaurungEraserBreathProj>(NPC.Center, aim, 46);
                break;
        }
    }

    // One closed path for both the dashed guide and the only contact hitbox.
    private Vector2 Path(float t)
    {
        float angle = t * MathHelper.TwoPi;
        return To + new Vector2(MathF.Sin(angle) * 1210 * NPC.ai[1],
            MathF.Sin(angle * 2) * 550 + MathF.Sin(angle * 4) * 74);
    }

    protected override void MoveSketch(BlankNotebookBoss book, Player player)
    {
        Vector2 before = NPC.Center;
        switch (book.Current)
        {
            case Move.Coil:
                NPC.Center = Time < 42 ? Vector2.Lerp(From, To, Time / 42f) :
                    Path(Math.Min(1, (Time - 42) / 148f));
                break;
            case Move.Claws:
                NPC.Center = Vector2.Lerp(From, To + new Vector2(0, -135), Math.Min(1, Time / 24f));
                break;
            case Move.Breath:
                NPC.Center = From;
                break;
            default:
                NPC.Center = Vector2.Lerp(NPC.Center, book.NPC.Center +
                    new Vector2(415 * MathF.Cos(Time * .028f), 275 * MathF.Sin(Time * .028f)), .05f);
                break;
        }
        if (Math.Abs(NPC.Center.X - before.X) > .1f)
            NPC.spriteDirection = NPC.Center.X > before.X ? 1 : -1;
        if (Main.netMode == NetmodeID.Server)
            return;
        spine[0] = NPC.Center;
        for (int i = 1; i < spine.Length; i++)
        {
            Vector2 unit = spine[i] == Vector2.Zero ? Vector2.UnitY :
                (spine[i] - spine[i - 1]).SafeNormalize(Vector2.UnitY);
            spine[i] = spine[i - 1] + unit * (i == 1 ? 55 : 39);
        }
    }

    protected override void Details(BlankNotebookBoss book)
    {
        if (book.Current == Move.Coil)
        {
            for (int i = 0; i < 148; i++)
            {
                Vector2 a = Path(i / 148f), b = Path((i + 1) / 148f);
                if (Time < 42)
                    Pencil.Dash(a, b);
                else if (Charging && Math.Abs(i - (Time - 42)) < 8)
                    Pencil.Stroke(a, b, 6);
            }
        }
        Texture2D plates = ModContent.Request<Texture2D>(Texture + "_Plate").Value;
        Rectangle frame = plates.Frame(1, 3, 0, (int)(Main.GameUpdateCount / 5 % 3));
        for (int i = spine.Length - 1; i >= 1 && spine[i] != Vector2.Zero; i--)
        {
            Vector2 dir = spine[i - 1] - spine[i];
            Main.EntitySpriteDraw(plates, spine[i] - Main.screenPosition, frame, Color.White, dir.ToRotation(),
                frame.Size() / 2, Math.Min(1, (20 - i) * .14f), SpriteEffects.None);
        }
    }
}
