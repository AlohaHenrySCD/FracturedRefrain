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
    internal bool ShowBar => Move != Act.Lift || Age >= 56;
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
            ForestPuppet.DrawStanding(batch, center + Vector2.UnitY * 26, 1);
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
        float scale = Move == Act.Lift ? .45f + .55f * ropes : 1;
        if (Move == Act.Lift)
            center.Y += 58 * (1 - scale);
        Vector2 knot = center - Vector2.UnitY * (18 * scale);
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
        if (Move == Act.Pull && (t > Warning && t <= Turn || t > Return && t < Rest) ||
            Move == Act.Inversion && t > ForestPassageRoots.Rush && t <= ForestPassageRoots.Arrive)
        {
            for (int k = 3; k > 0; k--)
            {
                Vector2 echo = PositionAt(t - k * 2) - screenPos;
                Color dim = new Color(255, 97, 58, 0) * (.35f - k * .08f);
                ForestPuppet.Piece(batch, 0, echo, 0, Vector2.One, dim, facing);
                ForestPuppet.Piece(batch, Phase == 3 ? 14 : 1, echo - Vector2.UnitY * 18, 0, Vector2.One, dim, facing);
            }
        }
        (Vector2 lead, Vector2 other) = Gesture(t);
        if (Move == Act.Pull && t < Warning)
            flash = .8f * Ease(t / (float)Warning);
        ForestPuppet.Draw(batch, center, facing, scale, lag,
            (1 - reach) * (1 - grasp) * ropes, grasp, reach, dissolve, flash, ropes, Phase, lead, other);
        if (Move == Act.Farewell && t >= Impact)
            DrawLeaves(batch, center, t - Impact);
        return false;
    }

    // Shoulder and elbow angles measured outwards from the resting pose.
    // The same local clock drives the hands and the corresponding hazards.
    private (Vector2, Vector2) Gesture(int t)
    {
        float lift = Ease(t / 16f) * (1 - Ease((t - Duration + 16) / 16f));
        Vector2 open = new Vector2(1.18f, 1.72f) * lift;
        Vector2 folded = new Vector2(-.47f, -2.64f) * lift;
        switch (Move)
        {
            case Act.Pull:
                return (open * (1 - Ease((t - Warning) / 10f)), -open * .32f);
            case Act.Pierce:
                float thrust = 1 - Ease(t % WaveGap / 22f);
                return (t / WaveGap % 2 == 0 ? open * thrust : default, t / WaveGap % 2 == 1 ? open * thrust : default);
            case Act.Gather:
                Vector2 embrace = Vector2.Lerp(open, folded, Ease((t - 45) / 24f));
                return (embrace, embrace);
            case Act.Gaze:
                return (new Vector2(-1.04f, -3.12f) * lift, open * .65f);
            case Act.Weave:
                Vector2 snare = Vector2.Lerp(folded, open, Ease((t - 30) / 16f) * (1 - Ease((t - 60) / 72f)));
                return (snare, snare);
            case Act.Tide:
                return (open * (1 + .65f * MathF.Sin(t * .15f)), open * (1 - .65f * MathF.Sin(t * .15f)));
            case Act.Inversion:
                return (open, open);
            default:
                return default;
        }
    }

    private void DrawStrands(SpriteBatch batch, Vector2 knot, float tension)
    {
        float clock = Main.GlobalTimeWrappedHourly;
        // Group the tethers into uneven boughs, leaving gaps for the target
        // markers. Only a taut, gold strand (DrawPull) forecasts contact.
        int bundles = Phase == 1 ? 7 : 9;
        for (int group = 0; group < bundles; group++)
        {
            float angle = -3.52f + 3.9f * group / (bundles - 1) + .105f * MathF.Sin(9 * group);
            Vector2 direction = angle.ToRotationVector2();
            Vector2 side = new(-direction.Y, direction.X);
            float wave = MathF.Sin(clock * 1.3f + group * 17);
            float slack = (200 + 123 * wave) * (1.6f - tension * .6f);
            Vector2 fork = knot + direction * (156 + group % 3 * 65) + side * wave * 37;
            for (int twig = -2; twig <= 2; twig++)
            {
                Vector2 start = knot + side * twig * 3;
                Vector2 tip = knot + (direction + .069f * twig * side) * 2130;
                Vector2 control = fork + Vector2.UnitY * (slack + twig * 49) + side * (twig * 29);
                Vector2 prev = start;
                Color tint = (twig == 0 ? new Color(233, 159, 141) :
                    twig == 1 ? new Color(136, 69, 80) : new Color(60, 35, 62)) * (.52f * tension);
                for (int j = 1; j <= 10; j++)
                {
                    float f = j / 10f;
                    Vector2 next = Vector2.Lerp(Vector2.Lerp(start, control, f),
                        Vector2.Lerp(control, tip, f), f) + side * (10 * MathF.Sin(group + 4 * j + twig));
                    if (twig == 0)
                        ForestPuppet.Cable(batch, prev, next, .37f + .55f * (1 - f), tint);
                    else
                        Line(batch, prev, next, 2 + (twig + 2) * .6f, tint);
                    if (j == 4 && twig == 0)
                        ForestPuppet.Piece(batch, 7, next, angle + wave * .3f, new Vector2(.82f), tint);
                    prev = next;
                }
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
            Vector2 prev = root;
            for (int j = 1; j <= 8; j++)
            {
                float f = j / 8f;
                Vector2 next = Vector2.Lerp(root, palm, f);
                next.X += 12 * MathF.Sin(i + 9 * f) * MathF.Sin(f * MathF.PI);
                ForestPuppet.Cable(batch, prev, next, 1.22f, Color.White * fade);
                Line(batch, prev, next, 2, Amber * (.55f * fade));
                prev = next;
            }
            ForestPuppet.Cable(batch, palm, knuckle, 1.9f, Color.White * fade);
            Vector2 hook = tip - knuckle;
            ForestPuppet.Piece(batch, 11, knuckle, hook.ToRotation() + MathHelper.PiOver2,
                new Vector2(1.45f, hook.Length() / 51f), Color.White * fade, i > 0 ? -1 : 1);
        }
    }

    private static void DrawLeaves(SpriteBatch batch, Vector2 center, int age)
    {
        for (int i = 0; i < 44; i++)
        {
            float angle = i * 2.4f + age * .13f;
            Vector2 p = center + new Vector2(MathF.Sin(i * 3.7f) * age * 4,
                Math.Min(36, 14 - (4 + i * .13f) * age + age * age * .22f));
            ForestPuppet.Piece(batch, 10, p, angle, new Vector2(.4f + i % 4 * .16f),
                Color.Lerp(Amber, Ivory, i % 4 * .18f) * (1 - Ease((age - 24) / 12f)));
        }
    }
}
