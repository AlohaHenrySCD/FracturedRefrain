using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

public sealed partial class ClockworkRabbitBoss
{
    private static readonly Color CopperGlow = new(255, 133, 47, 0);

    private void DrawFlyingSpring(SpriteBatch batch, Vector2 screen)
    {
        // Never predict a target from the path alone. Wait for this encounter's real key.
        foreach (NPC spring in Main.ActiveNPCs)
        {
            if (spring.ModNPC is not RabbitSpring || spring.ai[0] != NPC.whoAmI || spring.ai[1] != NPC.ai[3])
                continue;

            RabbitWatchBrush brush = new(batch, TextureAssets.Npc[Type].Value);
            bool exposed = SpringExposed;
            Vector2 center = spring.Center - screen;
            Vector2 previous = center;
            for (int i = 0; i < Math.Min(9, spring.oldPos.Length); i++)
            {
                Vector2 point = spring.oldPos[i] + spring.Size * 0.5f - screen;
                Vector2 delta = previous - point;
                if (spring.oldPos[i] == Vector2.Zero || delta.LengthSquared() > 48 * 48)
                    break; // Fresh spawn or a position correction.

                float fade = 1 - i / 10f;
                if (i % 4 == 3 && Vector2.DistanceSquared(point, center) > 24 * 24)
                    DrawKey(batch, point, spring.oldRot[i], new Color(101, 199, 214) * (0.29f * fade), 0.84f);
                if (exposed && delta.LengthSquared() > 4)
                {
                    brush.Trail(point, previous, 15, CopperGlow * (0.48f * fade));
                    if (i % 2 == 0)
                    {
                        float angle = delta.ToRotation();
                        Vector2 chip = point + delta * ((Time % 4) * 0.25f);
                        brush.Band(chip, angle, 6, 4, Ink * fade);
                        brush.Band(chip, angle, 5, 2, Brass * fade);
                    }
                }
                previous = point;
            }

            float rotation = spring.rotation;
            DrawKey(batch, center, rotation, exposed ? Color.White : Color.Gray, 1);
            if (!exposed)
                return;

            // Follow the two shoulders of the toothed shaft on the 36 x 26 key.
            float pulse = 0.8f - 0.2f * MathF.Cos(Time * MathHelper.TwoPi / 20);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 tooth = center + new Vector2(side * 5, 8).RotatedBy(rotation) * 1.5f;
                float angle = rotation + (side < 0 ? MathHelper.Pi : 0);
                brush.Band(tooth, angle, 8, 7, Ink);
                brush.Band(tooth, angle, 6, 4, new Color(255, 216, 117));
                brush.Flash(tooth, rotation, 32 * pulse, CopperGlow * pulse);
            }
            return;
        }
    }

    private void DrawSpringRecoil(SpriteBatch batch, Vector2 screen)
    {
        // Only StallActive reaches here. Deflect has replaced the landing point with
        // the accepted strike position. The spring NPC may already have despawned.
        Vector2 hit = key - screen;
        Vector2 back = (path[0] - Vector2.UnitY * 68 - key).SafeNormalize(-Vector2.UnitY);
        Vector2 At(float tick)
        {
            float t = tick / 24;
            return hit + back * (96 * t * (2 - t)) - Vector2.UnitY * (144 * t * (1 - t));
        }

        RabbitWatchBrush brush = new(batch, TextureAssets.Npc[Type].Value);
        float fade = 1 - Time / 24f;
        if (Time < 8)
            brush.Flash(hit, back.ToRotation(), 68, new Color(255, 217, 139, 0) * (1 - Time / 8f));
        for (int i = 0; i < 4 && Time > i * 3; i++)
        {
            int tick = Time - i * 3;
            brush.Trail(At(Math.Max(0, tick - 3)), At(tick), 26, CopperGlow * ((1 - i * 0.22f) * fade));
        }
        DrawKey(batch, At(Time), -Time * 0.45f, new Color(151, 223, 230) * fade, 0.55f + 0.35f * fade);
    }
}
