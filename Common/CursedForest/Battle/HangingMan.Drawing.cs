using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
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
        bool landing = Move is Act.Fall or Act.Farewell;
        Vector2 sound = landing && !Main.LocalPlayer.WithinRange(NPC.Center, 900) ? Main.LocalPlayer.Center : NPC.Center;
        if (Move == Act.Pull && Age == Warning - 22)
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -.7f }, NPC.Center);
        if (Move == Act.Pull && Age == Rest || Phase == 3 && Exposed && Move is not (Act.Pull or Act.Approach) && Age == OpenAt)
            SoundEngine.PlaySound(SoundID.Item4 with { Volume = .52f, Pitch = .25f }, NPC.Center);
        if (Move == Act.Lift && Age == 52 || Move == Act.Fall && Age == Reclaim ||
            Move == Act.Pull && (Age == Warning || Age == Return))
            SoundEngine.PlaySound(SoundID.DD2_WyvernDiveDown with { Volume = .75f }, sound);
        if (Move == Act.Struggle && Age is 12 or 72 || landing && Age == Impact || Move == Act.Fall && Age == Reclaim - 33)
        {
            SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -.65f, Volume = .7f }, sound);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(NPC.Center, Vector2.UnitY, 4, 7, 12, 1360,
                "FracturedRefrain:Branchbound"));
            for (int i = 0; i < 30; i++)
                Dust.NewDustPerfect(NPC.Center, DustID.WoodFurniture, Main.rand.NextVector2Circular(10, 8));
        }
        if (Move == Act.Fall && Age == Impact + 11)
            SoundEngine.PlaySound(SoundID.Bird16 with { Volume = .58f }, sound);
        if (Move == Act.Fall && Age == Shatter)
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = -.38f, Volume = .7f }, sound);
        if (Move == Act.Farewell && Age == Impact + 16)
            SoundEngine.PlaySound(SoundID.Grass with { Volume = .64f, Pitch = -.38f }, sound);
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
        if (Move is Act.Fall or Act.Farewell)
        {
            DrawLanding(batch, center, end - screenPos);
            return false;
        }
        float ropes = Move switch
        {
            Act.Lift => Ease(t / 48f),
            Act.Struggle => 1 - .8f * Ease(t / 16f) + .8f * Ease((t - 60) / 20f),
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

        float grasp = Move == Act.Struggle ? Ease(t / 24f) * (1 - Ease((t - 68) / 24f)) : 0;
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
        if (Move == Act.Pull && t >= Rest)
        {
            float pulse = 1 - Ease((t - Rest) / (float)(Duration - Rest));
            ForestPuppet.Piece(batch, 8, center, -.3f * pulse, new Vector2(1.26f + .6f * pulse),
                new Color(255, 196, 83, 0) * (.58f + .42f * pulse));
        }
        ForestPuppet.Draw(batch, center, facing, scale, lag,
            (1 - grasp) * ropes, grasp, 0, 0, flash, ropes, Phase, lead, other);
        if (Phase == 3 && Exposed)
            ForestPuppet.Breastplate(batch, center, Move == Act.Approach ? 0 : Ease((t - OpenAt + 5) / 8f));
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
            case Act.Sweep:
                float spread = 1 - Ease((t % GateGap - GateDelay + 9) / 18f);
                return (Vector2.Lerp(folded, open, spread), Vector2.Lerp(open, folded, spread));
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
        float ink = tension * (Move switch
        {
            Act.Inversion or Act.Sweep or Act.Gather => .25f,
            Act.Pierce or Act.Gaze or Act.Weave or Act.Tide => .33f,
            _ => .52f
        });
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
                    twig == 1 ? new Color(136, 69, 80) : new Color(60, 35, 62)) * ink;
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
}
