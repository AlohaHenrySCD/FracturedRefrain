using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using static FracturedRefrain.Common.CursedForest.ForestInk;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class HangingMan
{
    private static readonly Color Amber = new(255, 155, 53), Ivory = new(255, 242, 196);

    private void Effects()
    {
        Lighting.AddLight(NPC.Center, .84f, .34f, .12f);
        if (Move == Act.Pull && Age == Warning - 22)
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -.7f }, NPC.Center);
        if (Move == Act.Lift && Age == 52 || Move == Act.Fall && Age == Reclaim ||
            Move == Act.Pull && (Age == Warning || Age == Return))
            SoundEngine.PlaySound(SoundID.DD2_WyvernDiveDown with { Volume = .75f }, NPC.Center);
        if (Move == Act.Struggle && Age is 12 or 72 || Move is Act.Fall or Act.Farewell && Age == Impact)
        {
            SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = -.7f }, NPC.Center);
            for (int i = 0; i < 30; i++)
                Dust.NewDustPerfect(NPC.Center, DustID.WoodFurniture, Main.rand.NextVector2Circular(10, 8));
        }
        if (Move == Act.Pull && Age > Warning && Age < Rest)
        {
            Dust d = Dust.NewDustPerfect(NPC.Center + Main.rand.NextVector2Circular(21, 29),
                DustID.OrangeTorch, (PositionAt(Age - 1) - NPC.Center) * .22f, Scale: 1.6f);
            d.noGravity = true;
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 center = NPC.Center - screenPos;
        if (NPC.IsABestiaryIconDummy)
        {
            ForestPuppet.DrawStanding(batch, center + Vector2.UnitY * 27, 1);
            return false;
        }

        int t = Age;
        float ropes = Move switch
        {
            Act.Lift => Ease(t / 48f),
            Act.Struggle => 1 - .8f * Ease(t / 16f) + .8f * Ease((t - 60) / 20f),
            Act.Fall => 1 - Ease(t / 15f) + Ease((t - Reclaim) / 25f),
            Act.Farewell => 1 - Ease(t / 27f),
            _ => 1
        };
        float scale = Move == Act.Lift ? .6f + .4f * ropes : 1;
        if (Move == Act.Lift)
            center.Y += 45 * (1 - scale);
        Vector2 knot = center - Vector2.UnitY * (11 * scale);
        if (ropes > 0)
            DrawStrands(batch, knot, ropes);
        if (Move == Act.Pull && t < Rest)
            DrawPull(batch, screenPos, knot);
        if (Move == Act.Fall && t > Reclaim - 32)
            DrawHand(batch, center, end - screenPos, t - Reclaim);

        float grasp = Move == Act.Struggle ? Ease(t / 24f) * (1 - Ease((t - 68) / 24f)) : 0;
        float reach = Move == Act.Fall ? Ease((t - Impact - 10) / 35f) * (1 - Ease((t - Reclaim) / 17f)) : 0;
        float dissolve = Move == Act.Farewell ? Ease((t - Impact) / 22f) : 0;
        float lag = Math.Clamp((PositionAt(t - 3) - PositionAt(t)).X * .22f, -17, 17);
        if (Move == Act.Pull && t < Warning)
            lag = Math.Sign(start.X - end.X) * 9 * Ease(t / (float)Warning);
        float flash = Move == Act.Pull && t >= Rest ? .34f + .14f * MathF.Sin(t * .24f) : 0;
        int facing = Move == Act.Pull ? (end.X >= start.X ? 1 : -1) : NPC.spriteDirection;
        ForestPuppet.Draw(batch, center, facing, scale, lag,
            (1 - reach) * (1 - grasp) * ropes, grasp, reach, dissolve, flash);
        if (Move == Act.Farewell && t >= Impact)
            DrawLeaves(batch, center, t - Impact);
        return false;
    }

    private void DrawStrands(SpriteBatch batch, Vector2 knot, float tension)
    {
        float clock = Main.GlobalTimeWrappedHourly;
        int count = Phase == 1 ? 38 : 56;
        for (int i = 0; i < count; i++)
        {
            float angle = -3.63f + 4.12f * i / (count - 1);
            Vector2 tether = angle.ToRotationVector2() * (1700 + i % 4 * 193);
            Vector2 joint = knot + new Vector2(i % 12 - 6, i % 7);
            float slack = (136 + 96 * MathF.Sin(clock * 1.5f + i)) * (2 - tension);
            Color tint = (i % 6 == 0 ? new Color(165, 78, 67) : new Color(79, 43, 69)) * (.86f * tension);
            Vector2 prev = joint;
            for (int j = 1; j <= 8; j++)
            {
                float f = j * j / 64f;
                Vector2 next = joint + tether * f + new Vector2(13 * MathF.Sin(i + j), 4 * f * (1 - f) * slack);
                Line(batch, prev, next, 1.5f + (i % 4) * .7f, tint);
                if (j == 3 || j == 5)
                    Line(batch, next, next + (angle + (i % 2 == 0 ? .42f : -.45f)).ToRotationVector2() * 42,
                        2, tint);
                prev = next;
            }
        }
    }

    private void DrawPull(SpriteBatch batch, Vector2 screenPos, Vector2 knot)
    {
        Vector2 a = start - screenPos, b = end - screenPos;
        if (Age <= Warning)
        {
            float charge = Ease(Age / (float)Warning);
            Vector2 side = (b - a).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 prev = knot;
                for (int j = 1; j <= 12; j++)
                {
                    float f = j / 12f;
                    Vector2 next = Vector2.Lerp(knot, b, f) + side * (6 * i) +
                        Vector2.UnitY * (4 * f * (1 - f) * (1 - charge) * (70 + i * 36));
                    Line(batch, prev, next, 4, Amber * (.5f + .5f * charge));
                    prev = next;
                }
            }
            Guide(batch, a, b, Ivory, charge);
            Line(batch, b - side * 26, b + side * 26, 6, Amber);
            Line(batch, b - side * 18, b + side * 18, 3, Ivory);
            return;
        }

        // The arrows trace the same gravity-bent return curve used for contact.
        if (Age <= Turn)
            Line(batch, knot, b, 6, Amber);
        float tension = Ease((Age - Warning) / (float)(Return - Warning));
        float tail = Ease((Age - Return) / (float)(Rest - Return));
        Vector2 previous = Swing(tail) - screenPos;
        int segments = Math.Clamp((int)(Vector2.Distance(a, b) / 48), 2, 14);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = Swing(MathHelper.Lerp(tail, 1, i / (float)segments)) - screenPos;
            if (i % 2 == 1)
                Guide(batch, previous, next, Amber, tension * .2f);
            else
                Line(batch, previous, next, 2, Amber);
            previous = next;
        }
    }

    private static void DrawHand(SpriteBatch batch, Vector2 center, Vector2 floor, int age)
    {
        float fade = 1 - Ease((age - 28) / 24f);
        Vector2 palm = center + Vector2.UnitY * (122 - Ease((age + 32) / 32f) * 96);
        for (int i = -2; i <= 2; i++)
        {
            Vector2 knuckle = palm + new Vector2(i * 29, -48 + Math.Abs(i) * 8);
            Vector2 tip = knuckle + new Vector2(-i * 17 * Ease((age + 12) / 16f), -66 + Math.Abs(i) * 11);
            Vector2 root = floor + new Vector2(i * 10, 61);
            Color bark = new Color(91 + i * 10, 38, 61) * fade;
            Vector2 prev = root;
            for (int j = 1; j <= 8; j++)
            {
                float f = j / 8f;
                Vector2 next = Vector2.Lerp(root, palm, f);
                next.X += 12 * MathF.Sin(i + 9 * f) * MathF.Sin(f * MathF.PI);
                Line(batch, prev, next, 19, bark);
                Line(batch, prev, next, 2, Amber * (.55f * fade));
                prev = next;
            }
            Line(batch, palm, knuckle, 23, bark);
            Line(batch, knuckle, tip, 16, bark);
            Line(batch, knuckle, tip, 3, Amber * fade);
        }
    }

    private static void DrawLeaves(SpriteBatch batch, Vector2 center, int age)
    {
        for (int i = 0; i < 44; i++)
        {
            float angle = i * 2.4f + age * .13f;
            Vector2 p = center + new Vector2(MathF.Sin(i * 3.7f) * age * 4,
                Math.Min(36, 14 - (4 + i * .13f) * age + age * age * .22f));
            Line(batch, p, p + angle.ToRotationVector2() * 10, 5,
                Color.Lerp(Amber, Ivory, i % 4 * .18f) * (1 - Ease((age - 24) / 12f)));
        }
    }
}
