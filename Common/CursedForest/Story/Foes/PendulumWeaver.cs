using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class PendulumWeaver : ForestFoe
{
    private const int Pull = 48, Turn = 89, Return = 104, Slack = 150;
    private const float Arc = 1.04f;
    private float Radius => Canopy * 16 - Home.Y - 21;
    protected override int Frames => 6;
    protected override int Pose => Striking ? 5 : Taut ? 4 : Tick / 8 % 4;
    private bool Taut => Age is > 0 and < Pull or >= Turn and < Return;
    protected override bool Striking => Age is >= Pull and < Turn or >= Return and < Slack;
    protected override bool Exhausted => Age >= Slack;

    public override void SetDefaults() => Configure(48, 48, 18, 1450, 56);

    private Vector2 Bob(float angle, float length) => Home + new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * length;

    protected override void Act()
    {
        if (Age == 0 && Watch(465) is { } target && Math.Abs(target.Center.Y - Canopy * 16) < 130)
            Begin(target.Center.X > Home.X ? -1 : 1);

        // Hoist to one side, sweep once in each direction, then hang exhausted.
        // Both hits and the warning use this exact circle, with no mid-swing retarget.
        float length = Radius, angle = 0;
        if (Age == 0)
            length = 84 + MathF.Sin(++NPC.localAI[0] * .047f) * 7;
        else if (Age < Pull)
        {
            float progress = MathHelper.SmoothStep(0, 1, Age / (float)Pull);
            angle = Arc * Aim * progress;
            length = MathHelper.Lerp(84, Radius, progress);
        }
        else if (Age < Turn)
            angle = Arc * Aim * MathF.Cos(MathF.PI * (Age - Pull) / (Turn - Pull));
        else if (Age < Return)
            angle = -Arc * Aim;
        else if (Age < Slack)
            angle = -Arc * Aim * MathF.Cos(MathF.PI * (Age - Return) / (Slack - Return));
        else
        {
            angle = Arc * Aim * MathHelper.SmoothStep(1, 0, (Age - Slack) / 26f);
            length = MathHelper.SmoothStep(Radius, 84, (Age - Slack - 60) / 32f);
            if (Age >= Slack + 92)
                Rest();
        }

        NPC.Center = Bob(angle, length);
        NPC.rotation = -angle;
        if (Main.netMode == NetmodeID.Server)
            return;
        if (Taut)
            Lighting.AddLight(NPC.Center, .82f, .09f, .26f);
        if (Age is Pull or Return)
            SoundEngine.PlaySound(SoundID.Item1 with { Volume = .65f }, NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || NPC.IsABestiaryIconDummy)
            return true;
        Vector2 knot = Home - screenPos, tip = NPC.Center - screenPos;
        ForestInk.Line(spriteBatch, knot, tip, 5, new Color(43, 17, 39));
        ForestInk.Line(spriteBatch, knot, tip, 2, Taut ? Sap : new Color(240, 194, 167));

        if (Taut)
        {
            float side = Age < Pull ? Aim : -Aim;
            float sweep = Age < Pull ? Age / (float)Pull : (Age - Turn) / (float)(Return - Turn);
            for (int i = 0; i < 24; i++)
            {
                float from = side * Arc * (1 - i / 12f), to = side * Arc * (1 - (i + .75f) / 12f);
                Vector2 a = Bob(from, Radius) - screenPos, b = Bob(to, Radius) - screenPos;
                ForestInk.Line(spriteBatch, a, b, 6, new Color(43, 17, 39));
                ForestInk.Line(spriteBatch, a, b, 3, Math.Abs(i / 24f - sweep) < .09f ? Color.White : Sap);
            }
        }
        return true;
    }
}
