using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.Puff;

public sealed partial class PuffCaptain
{
    private static readonly Color Honey = new(255, 185, 72, 0);

    private static void Shine(SpriteBatch batch, Vector2 point, Color tint, float size)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            batch.Draw(star, point, null, tint, 0, star.Size() / 2, size / star.Width, SpriteEffects.None, 0);
    }

    // Spray peels back from the two wings of the court. Keep the middle
    // half clear even at peak surge. On the last bow the entire sill drops.
    private void Tide(SpriteBatch batch, Vector2 mid, Color glow, bool rally)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom)) return;
        float time = Main.GameUpdateCount % 3600 * MathHelper.TwoPi / 120;
        float rise = Playing && Move == Act.Entrance ? MathHelper.SmoothStep(0, 1, Tick / 45f) : 1;
        float ebb = Playing ? 0 : MathHelper.SmoothStep(0, 1, 1 + Tick / (float)BowTime);
        float crest = Playing ? MathF.Sin(surge * MathHelper.Pi / PuffRules.SurgeTime) : 0;
        float opacity = (rally ? .38f : 1) * rise * (1 - ebb);
        Color water = new(glow.R, glow.G, glow.B, (byte)0);
        for (int flank = -1; flank <= 1; flank += 2)
        {
            Vector2 edge = mid + new Vector2(flank * HalfWidth, 90 * (1 - rise) + ebb * 286);
            for (int i = 0; i < 9; i++)
            {
                float f = i / 9f;
                float lift = 9 * MathF.Sin(time * 2 + i * .94f) + 16 * MathF.Sin(time + flank + i * .45f);
                lift += (1 - f) * (1 - f) * (32 + crest * 160);
                Vector2 p = edge - new Vector2(flank * 27 * i, lift);
                batch.Draw(bloom, p, null, water * ((.33f - .21f * f) * opacity), flank * .065f,
                    bloom.Size() * .5f, new Vector2(.59f, .16f), SpriteEffects.None, 0);
                Drop(batch, p, 3, 19 + 12 * MathF.Cos(time + i), Spray * (.62f * opacity), MathHelper.PiOver2);
                float arc = ((int)(Main.GameUpdateCount % 48) + i * 23) % 48 / 48f;
                Vector2 foam = p - new Vector2(flank * 30 * arc, arc * (1 - arc) * (118 + 224 * crest));
                Drop(batch, foam, 4, 11, water * (4 * arc * (1 - arc) * opacity), -.45f * flank);
            }
            if (crest > 0) Shine(batch, edge - Vector2.UnitY * (32 + crest * 160), Honey * (crest * opacity), 111);
            if (!Playing || phase < 2 || rally) continue;
            for (int i = 0; i < 12; i++)
            {
                float y = (i * 173 + Main.GameUpdateCount % 1080 * 13) % 1080;
                Vector2 drop = edge + new Vector2(-flank * (i * 17 + y * .067f), y - 540);
                Drop(batch, drop, 2, 27, water * .39f, flank * .067f);
            }
        }
    }

    private void WakeAndWindup(SpriteBatch batch, Vector2 center)
    {
        if (Charging)
        {
            // Stop the wake at the previous turn. Extrapolating a long leg
            // backwards would draw spray on routes the captain never took.
            int steps = Move == Act.Rings ? PuffRules.RingCue(Tick - Windup, Leg).Wake : Tick - 66;
            Vector2 axis = NPC.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 cross = new(-axis.Y, axis.X);
            float span = Math.Min(190, NPC.velocity.Length() * Math.Min(5, steps));
            if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var streak))
                for (int i = -1; i <= 1; i += 2)
                    batch.Draw(streak, center + cross * (i * 27), null, Spray * .78f,
                        axis.ToRotation() - i * .14f, streak.Size() * new Vector2(.83f, .5f),
                        new Vector2(span / streak.Width, .54f), SpriteEffects.None, 0);
            if (steps <= 6) Shine(batch, center + axis * 70, Honey * (1.15f - steps * .18f), 119);
            return;
        }
        float load = Move switch
        {
            Act.Rings when Tick <= Windup => Tick / (float)Windup,
            Act.Jets when Tick is >= 36 and <= 66 => (Tick - 36) / 30f,
            Act.Stunned when Tick > stunTime - 30 => Math.Min(1, (Tick - stunTime + 30) / 30f),
            _ => 0
        };
        if (load <= 0 && Move != Act.Entrance) return;
        float progress = Move == Act.Entrance ? Math.Min(1, Tick / 45f) : load;
        for (int flank = -1; flank <= 1; flank += 2)
        for (int i = 0; i < 7; i++)
        {
            float t = Math.Clamp(progress * 1.45f - i * .075f, 0, 1);
            Vector2 offset = Move == Act.Entrance
                ? new Vector2(flank * (25 + 148 * t), 92 + 40 * t - 688 * t * (1 - t))
                : new Vector2(flank * (145 - 102 * t), 60 - 115 * t * t);
            Drop(batch, center + offset, 7, 24, Spray * (3.5f * t * (1 - t)), flank * (1 - 2 * t));
        }
    }

    private void TossHat(SpriteBatch batch, Vector2 center, int facing, SpriteEffects flip)
    {
        float t = 1 + Tick / (float)BowTime;
        float height = 4 * t * (1 - t);
        Vector2 point = center + new Vector2(facing * (46 + 48 * t), -100 - 96 * height);
        batch.Draw(hat.Value, point, null, Color.White, -facing * .46f * height, hat.Value.Size() / 2, 1f, flip, 0);
        float flash = Math.Max(0, 1 - Math.Abs(t - .5f) * 7);
        if (flash > 0) Shine(batch, point + new Vector2(facing * 24, -10), Honey * flash, 98);
    }
}
