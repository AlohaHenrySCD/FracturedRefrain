using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

// The anchor is the centre of the opening at the predicted crossing. Velocity
// points towards the approaching player, so a reversal can also beat the sweep.
public sealed class ForestGate : ForestHazard
{
    internal const int Crossing = 18, Pass = 39;
    internal const float Opening = 106, Reach = 860, Speed = 21;
    private const float Width = 36;
    private static readonly Color Mint = new(132, 255, 203), Rose = new(255, 101, 111);
    public override string Texture => HangingMan.Art + nameof(ForestThorn);
    protected override int Finish => Pass + 12;
    protected override bool Dangerous => Age is >= 0 and < Pass;
    protected override int Margin => 2400;
    private Vector2 Travel => Projectile.velocity;
    private Vector2 Axis => new(-Travel.Y, Travel.X);
    private Vector2 Gap => Projectile.Center + Travel * ((Math.Max(Age, 0) - Crossing) * Speed);
    internal static Vector2 SweepExtent(Vector2 heading)
    {
        float along = (Pass - Crossing) * Speed + Width;
        float x = Math.Abs(heading.X), y = Math.Abs(heading.Y);
        return new Vector2(along * x + Reach * y, along * y + Reach * x);
    }

    // Test the other player's escape lane over the entire damaging pass.
    // A gate reaches much farther sideways than it can travel along its path.
    private const int AfterCrossing = Pass - 1 - Crossing;

    internal static float LaneClearance(Vector2 axis, Vector2 velocity) =>
        Reach + Opening + AfterCrossing * Math.Abs(Vector2.Dot(velocity, axis));

    internal static bool CrossesLane(Vector2 heading, Vector2 offset, Vector2 velocity)
    {
        Vector2 axis = new(-heading.Y, heading.X);
        float along = AfterCrossing * Math.Abs(Speed + Vector2.Dot(velocity, heading)) + Width / 2 + 24;
        return Math.Abs(Vector2.Dot(offset, heading)) < along &&
            Math.Abs(Vector2.Dot(offset, axis)) < LaneClearance(axis, velocity);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 gap = Gap;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 dir = Axis * side;
            Vector2 point = gap + dir * Opening, shoulder = point + dir * 45;
            if (Hits(targetHitbox, shoulder, gap + dir * Reach, Width) ||
                Hits(targetHitbox, point, shoulder, 15))
                return true;
        }
        return false;
    }

    protected override void Effects()
    {
        if (Age == -27)
            SoundEngine.PlaySound(SoundID.Item5 with { Volume = .7f, Pitch = -.38f }, Projectile.Center);
        if (Age == 0)
            SoundEngine.PlaySound(SoundID.DD2_WyvernDiveDown with { Volume = .68f, Pitch = .36f }, Projectile.Center);
        if (!Dangerous)
            return;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 tip = Gap + Axis * (side * Opening);
            Lighting.AddLight(tip, .12f, .63f, .49f);
            if (Age % 2 == 0)
                Dust.NewDustPerfect(tip, DustID.GreenTorch, -Travel * 3).noGravity = true;
        }
    }

    protected override void Draw(SpriteBatch batch, Texture2D texture, Vector2 center)
    {
        float charge = Ease(1 + Age / 32f), fade = 1 - Ease((Age - Pass) / 12f);
        Vector2 gap = Gap - Main.screenPosition;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outwards = Axis * side;
            Vector2 root = gap + outwards * Reach, tip = gap + outwards * Opening;
            // Show both edges of the travelling lane from the first frame.
            // Even at dash speed its tips can start beyond the viewport.
            if (Age < Pass)
            {
                float trail = 2200 - 1630 * Ease(Age / (float)Pass);
                Vector2 far = tip + Travel * trail;
                ForestInk.Line(batch, tip, far, 5, new Color(22, 17, 38) * .58f);
                ForestInk.Line(batch, tip, far, 2, Mint * .61f);
                for (float f = 60 + 144 * charge; f < trail; f += 144)
                {
                    Vector2 at = tip + Travel * f + outwards * 5;
                    ForestPuppet.Branch(batch, ForestPuppet.Sprite.Leaf, at, outwards.ToRotation() - MathHelper.PiOver2,
                        new Vector2(.44f), Color.White * .94f);
                }
            }
            if (Age < 0)
                ForestInk.Guide(batch, root, tip, Rose, charge);
            else if (Dangerous)
                ForestInk.Line(batch, root - Travel * 10, tip - Travel * 10, 42, new Color(201, 54, 96, 0) * .21f);
            ForestInk.Bough(batch, texture, root, -outwards, (Reach - Opening) * charge * fade,
                Color.White * (Age < 0 ? .62f : fade));
            ForestPuppet.Piece(batch, 12, tip, 0, new Vector2(1.05f), new Color(62, 255, 185, 0) * (.78f * fade));
            ForestPuppet.Branch(batch, ForestPuppet.Sprite.Gate, tip + outwards * 13,
                outwards.ToRotation() - MathHelper.PiOver2, new Vector2(.46f + .15f * charge), Color.White * fade);
        }
    }
}
