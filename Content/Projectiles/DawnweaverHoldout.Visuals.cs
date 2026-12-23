using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverHoldout
{
    private const int RecoveryFrames = CutDuration - CutFrame;
    private static Asset<Texture2D> openShears, threadedNeedle;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        openShears = ModContent.Request<Texture2D>(Texture + "_Open");
        threadedNeedle = ModContent.Request<Texture2D>("FracturedRefrain/Content/Projectiles/DawnweaverNeedle");
    }

    public override void Unload() => openShears = threadedNeedle = null;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        float opacity = Projectile.owner == Main.myPlayer ? 1f : .42f;
        if (ReturnAge >= 0 && returnCount > 1)
        {
            DrawSunrise(opacity);
            DrawReturn(opacity);
        }
        DrawStitches(opacity);
        DrawShears(opacity);
        return false;
    }

    private void DrawShears(float opacity)
    {
        int frame = ActionFrame;
        float extension = Cutting
            ? MathHelper.SmoothStep(0, 1, frame / (float)CutFrame) *
              MathHelper.SmoothStep(1, 0, (float)(frame - CutFrame) / (RecoveryFrames - 1))
            : 0f;
        bool open = Cutting && frame >= 1 && frame < CutFrame && openShears.IsLoaded;
        Texture2D blades = open ? openShears.Value : TextureAssets.Projectile[Type].Value;
        // Align the gold hinges of the two differently cropped frames. On impact the tip
        // reaches the end of the melee sweep, then the closed pair settles back in hand.
        Vector2 pivot = open ? new(40, 76) : new(38, 70);
        Vector2 hinge = Mouth + Aim * (extension * 20f);
        float length = MathHelper.Lerp(62f, Reach - Vector2.Distance(Owner.MountedCenter, hinge), extension);
        float facing = Owner.direction * Owner.gravDir;
        if (facing < 0)
            pivot.Y = blades.Height - pivot.Y;
        Vector2 tip = hinge + Aim * length;
        if (open)
        {
            float spread = HalfAngle * MathHelper.SmoothStep(1f, 0f, (float)frame / CutFrame);
            for (int side = -1; side <= 1; side += 2)
                Silk(hinge, Owner.MountedCenter + Aim.RotatedBy(side * spread) * Reach,
                    new Color(255, 140, 86, 0) * ((.28f + extension * .72f) * opacity), 10f);
        }
        Main.EntitySpriteDraw(blades, hinge - Main.screenPosition, null, Color.White * opacity,
            Aim.ToRotation() + facing * (open ? .69f : .67f), pivot, length / 112f,
            facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);

        if (Precision)
            Glint(tip, new Color(255, 211, 65, 0) * opacity, .31f);
        if (Cutting && frame >= CutFrame)
            Glint(tip, new Color(255, 212, 157, 0) * opacity, .25f * extension);

        if (!Cutting && !Sewing && threadedNeedle.IsLoaded)
        {
            Vector2 side = new Vector2(-Aim.Y, Aim.X) * facing;
            DawnweaverNeedle.DrawNeedle(threadedNeedle.Value, Mouth + Aim * 44f + side * 17f,
                Aim.ToRotation(), .48f, opacity);
        }
    }

    private void DrawStitches(float opacity)
    {
        Vector2 last = Mouth;
        for (int i = 0; i < stitchCount;)
        {
            int root = StitchRoot(i);
            Vector2 anchor = StitchPoint(i);
            bool gold = IsPrecision(i);
            // Only consecutive hits share a knot. A -> B -> A has three distinct corners.
            int end = i + 1;
            while (end < stitchCount && StitchRoot(end) == root)
            {
                gold |= IsPrecision(end);
                end++;
            }
            Silk(last, anchor, (gold ? new Color(255, 183, 41, 0) : new Color(255, 79, 89, 0)) *
                (.85f * opacity), 6f);
            last = anchor;
            for (int column = 0; column < end - i; column++)
            {
                float offset = (column - (end - i - 1) * .5f) * 7f;
                Vector2 point = anchor + new Vector2(offset, -8f);
                Vector2 diagonal = new(3f, -5f);
                Silk(point - diagonal, point + diagonal, new Color(61, 21, 61) * opacity, 13f);
                Silk(point - diagonal, point + diagonal,
                    (gold ? new Color(255, 204, 55) : Color.FloralWhite) * opacity, 7f);
                if (gold)
                    Glint(point, new Color(255, 181, 51, 0) * opacity, .14f);
            }
            i = end;
        }
    }

    private void DrawReturn(float opacity)
    {
        // A white flash races outward, then the needle travels back along the frozen polyline.
        float length = 0f;
        for (int i = 1; i < returnCount; i++)
            length += Vector2.Distance(returnPath[i - 1], returnPath[i]);
        const int flash = Capacity;
        float remaining = length * MathHelper.Clamp((float)(RecoveryFrames - 1 - ReturnAge) /
            (RecoveryFrames - 1 - flash), 0f, 1f);
        for (int i = 1; i < returnCount; i++)
        {
            Vector2 start = returnPath[i - 1];
            Vector2 delta = returnPath[i] - start;
            float segment = delta.Length();
            if (segment < .01f)
                continue;
            Vector2 point = start + delta * Math.Min(remaining / segment, 1f);
            Color hue = ReturnAge < i - 1 ? new Color(255, 102, 96, 0) :
                ReturnAge < flash ? new Color(255, 244, 217, 0) : new Color(255, 183, 78, 0);
            Silk(start, point, hue * opacity, 9f);
            if (remaining <= segment)
            {
                if (ReturnAge >= flash && threadedNeedle.IsLoaded)
                    DawnweaverNeedle.DrawNeedle(threadedNeedle.Value, point, (-delta).ToRotation(), .51f, opacity);
                Glint(point, hue * opacity, .26f);
                break;
            }
            remaining -= segment;
        }
    }

    private void DrawSunrise(float opacity)
    {
        float reveal = MathHelper.SmoothStep(0f, 1f, (ReturnAge + 1) / 5f);
        opacity *= MathHelper.SmoothStep(0f, 1f, (RecoveryFrames - ReturnAge) / 6f);
        Vector2 horizon = Owner.Center + new Vector2(0, 54 - 8 * reveal);
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D glow))
        {
            Main.EntitySpriteDraw(glow, horizon - Main.screenPosition, null,
                new Color(33, 23, 92) * (.82f * opacity), 0, glow.Size() / 2,
                new Vector2(1.4f, .48f), SpriteEffects.None);
            Main.EntitySpriteDraw(glow, horizon - Main.screenPosition, null,
                new Color(245, 102, 55, 0) * (reveal * opacity), 0, glow.Size() / 2,
                new Vector2(.72f, .43f), SpriteEffects.None);
        }
        if (ModVfxAssets.TryGet(TextureAssets.Sun, out Texture2D sun))
        {
            int height = Math.Max(1, (int)(sun.Height * reveal / 2));
            Main.EntitySpriteDraw(sun, horizon - Main.screenPosition, new Rectangle(0, 0, sun.Width, height),
                new Color(255, 207, 115) * opacity, 0, new Vector2(sun.Width / 2f, height),
                74f / sun.Width, SpriteEffects.None);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = horizon + new Vector2(side * (68 + 70 * reveal), 0);
            for (int fold = -1; fold <= 1; fold += 2)
            {
                Vector2 split = horizon + new Vector2(side * 24 * reveal, fold * 24 * reveal);
                Silk(split, edge, new Color(66, 54, 156) * (.72f * opacity), 38f);
            }
            Silk(horizon, edge, new Color(255, 177, 85, 0) * opacity, 8f);
        }
    }

    private static void Silk(Vector2 a, Vector2 b, Color color, float width)
    {
        Vector2 delta = b - a;
        if (delta.LengthSquared() < .01f || !ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam))
            return;
        Main.EntitySpriteDraw(beam, a - Main.screenPosition, null, color, delta.ToRotation(),
            new Vector2(0, beam.Height / 2f), new Vector2(delta.Length() / beam.Width, width / beam.Height),
            SpriteEffects.None);
    }

    private static void Glint(Vector2 at, Color color, float scale)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            Main.EntitySpriteDraw(flare, at - Main.screenPosition, null, color, .25f, flare.Size() / 2,
                scale, SpriteEffects.None);
    }
}
