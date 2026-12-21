using System;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.Projectiles.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;

public sealed class SketchGlaurungNPC : NotebookSketch
{
    private const int Reach = 12, TearInterval = 30, SlamInterval = 62;
    private static Asset<Texture2D> wingAsset;
    private static Asset<Texture2D> clawAsset;
    private int recoil;
    private Vector2 Root => Book.NPC.Center - Vector2.UnitY * 68;

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        if (!Main.dedServ)
        {
            wingAsset = ModContent.Request<Texture2D>(Texture + "_Wing");
            clawAsset = ModContent.Request<Texture2D>(Texture + "_Claw");
        }
    }

    public override void Unload() => wingAsset = clawAsset = null;
    private float Inhale => Book.Current == Move.Breath ?
        Pencil.SmoothStep(Time / (float)GlaurungEraserBreathProj.Inhale) * (1 - Pencil.SmoothStep((Time - 130) / 15f)) : 0;
    protected override float Rotation => .035f * MathF.Sin(Time * .061f) + recoil * .009f +
        (Book.Current == Move.Breath ? GlaurungEraserBreathProj.SweepOffset(Time, NPC.ai[1]) * .32f * Inhale : 0);
    protected override Vector2 Pose => new(1 - Inhale * .06f + recoil * .009f, 1 + Inhale * .14f - recoil * .01f);

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode != NetmodeID.Server)
            recoil = 7;
    }

    private static int Side(int index) => index % 2 == 0 ? -1 : 1;
    private static Vector2 Prediction(Player player)
    {
        Vector2 center = BlankNotebookBoss.Gallery;
        return center + Vector2.Clamp(player.Center + player.velocity * 14 - center, new(-1120, -605), new(1120, 605));
    }

    // On the tear beat To is the locked page focus. On the slam beat From/To
    // are the most recent left/right targets, so a joining client needs no trail history.
    private (Vector2 Start, Vector2 Span) Seam(int i)
    {
        int side = Side(i);
        Vector2 center = Vector2.Lerp(BlankNotebookBoss.Gallery, To, .62f);
        center.Y += (i - 1) * 241;
        Vector2 half = new(side * 1000, -330);
        return (center + half, -2 * half);
    }

    protected override void Attack(BlankNotebookBoss book, Player player)
    {
        switch (book.Current)
        {
            case Move.PageTear:
                To = Prediction(player);
                for (int i = 0; i < 3; i++)
                {
                    var seam = Seam(i);
                    book.Fire<GlaurungPageTearProj>(seam.Start, seam.Span, 45, Reach + i * TearInterval);
                }
                break;
            case Move.WingFan:
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 wing = Root + new Vector2(side * 155, -52);
                    Vector2 axis = (player.Center - wing).SafeNormalize(Vector2.UnitY);
                    for (int i = -1; i <= 1; i++)
                        book.Fire<GlaurungOrigamiBladeProj>(wing, axis.RotatedBy(i * .31f), 37, parameter: side);
                }
                break;
            case Move.Claws:
                Slam(book, player, 0);
                break;
            case Move.Breath:
                Vector2 mouth = Root + Vector2.UnitY * 15;
                Vector2 aim = (player.Center - mouth).SafeNormalize(Vector2.UnitY);
                NPC.ai[1] = aim.X < 0 ? -1 : 1;
                book.Fire<GlaurungEraserBreathProj>(mouth, aim, 46, parameter: NPC.ai[1]);
                break;
        }
    }

    private void Slam(BlankNotebookBoss book, Player player, int index)
    {
        Vector2 target = Prediction(player);
        if (Side(index) < 0)
            From = target;
        else
            To = target;
        NPC.ai[1] = index;
        NPC.netUpdate = true;
        Vector2 direction = (BlankNotebookBoss.Gallery - target).SafeNormalize(Vector2.UnitY);
        book.Fire<GlaurungClawSlashProj>(target, direction, 38);
    }

    protected override void MoveSketch(BlankNotebookBoss book, Player player)
    {
        NPC.spriteDirection = 1;
        NPC.Center = Root + Vector2.UnitY * (book.Current == Move.Breath ? 0 : 6 * MathF.Sin(Time * .061f));
        if (book.Current == Move.Claws && Main.netMode != NetmodeID.MultiplayerClient &&
            Time / SlamInterval is 1 or 2 && Time / SlamInterval > NPC.ai[1])
            Slam(book, player, Time / SlamInterval);
        if (Main.netMode != NetmodeID.Server && recoil > 0)
            recoil--;
    }

    private Vector2 Claw(int side, Vector2 rest)
    {
        if (Book.Current == Move.PageTear)
        {
            for (int i = 0; i < 3; i++)
            {
                int t = Time - Reach - i * TearInterval;
                if (side != Side(i) || t < -Reach || t >= GlaurungPageTearProj.Trace + 8)
                    continue;
                var seam = Seam(i);
                Vector2 tip = GlaurungPageTearProj.Point(seam.Start, seam.Span,
                    Pencil.EaseInOutSine(t / (float)GlaurungPageTearProj.Trace));
                float grab = t < 0 ? Pencil.SmoothStep(1 + t / (float)Reach) :
                    1 - Pencil.SmoothStep((t - GlaurungPageTearProj.Trace) / 8f);
                return Vector2.Lerp(rest, tip - Vector2.UnitY * 54, grab);
            }
        }
        if (Book.Current == Move.Claws)
        {
            int i = (int)NPC.ai[1];
            int t = Time - i * SlamInterval;
            if (Side(i) == side && t >= 0)
            {
                Vector2 target = side < 0 ? From : To;
                float drop = Pencil.EaseInOutSine((t - GlaurungClawSlashProj.Drop + 8) / 8f);
                Vector2 raised = target - Vector2.UnitY * (36 + 255 * (1 - drop));
                return Vector2.Lerp(rest, raised, Pencil.SmoothStep(t / 17f) * (1 - Pencil.SmoothStep((t - 41) / 19f)));
            }
        }
        return rest;
    }

    protected override void Details(BlankNotebookBoss book)
    {
        if (wingAsset is not { IsLoaded: true } || clawAsset is not { IsLoaded: true })
            return;
        int frame = (int)(Main.GameUpdateCount / 5 % 3);
        Texture2D wing = wingAsset.Value;
        Texture2D claw = clawAsset.Value;
        Rectangle w = wing.Frame(1, 3, 0, frame), c = claw.Frame(1, 3, 0, frame);
        float fold = book.Current == Move.WingFan ? Pencil.SmoothStep(Time / (float)GlaurungOrigamiBladeProj.FoldTime) *
            (1 - Pencil.EaseOutBack((Time - GlaurungOrigamiBladeProj.FoldTime) / 12f)) : 0;
        float beat = MathF.Sin(Time * .065f);
        for (int side = -1; side <= 1; side += 2)
        {
            SpriteEffects flip = side < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Vector2 root = NPC.Center + new Vector2(side * 36, 62);
            Vector2 hinge = new(side < 0 ? w.Width - 12 : 12, w.Height - 10);
            float tilt = side * (.12f * beat - .62f * fold + .11f * Inhale);
            Vector2 spread = new(1.17f - .66f * fold, 1 + beat * .08f);
            Main.spriteBatch.Draw(wing, root - Main.screenPosition, w, Color.White * DrawIn, tilt, hinge,
                spread * Pop, flip, 0);
            float aside = book.Current is Move.EchoCat or Move.EchoMask or Move.EchoShaman ?
                Pencil.SmoothStep(Time / 14f) * (1 - Pencil.SmoothStep((Time - 45) / 18f)) : 0;
            Vector2 rest = NPC.Center + new Vector2(side * (166 + 165 * aside), 97 + 11 * beat);
            Vector2 palm = Claw(side, rest);
            float scale = 1 + .22f * Pencil.Unit(Vector2.Distance(rest, palm) / 240);
            Main.EntitySpriteDraw(claw, palm - Main.screenPosition, c, Color.White * DrawIn,
                side * (.13f + beat * .08f), c.Size() / 2, Pop * scale, flip);
        }
    }
}
