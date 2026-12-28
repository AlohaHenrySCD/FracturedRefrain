using System;
using FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class RabbitHazard
{
    private static readonly Color Shadow = new(30, 15, 38, 218);
    private static readonly Color Amber = new(255, 177, 50);
    private static readonly Color Heat = new(251, 54, 35);

    private void DrawWatch()
    {
        Texture2D watch = TextureAssets.Projectile[Type].Value;
        RabbitWatchBrush brush = new(Main.spriteBatch, watch);
        float charge = Math.Min(1f, Age / (float)Warning);
        if (Shape == Mechanism.Dial)
        {
            DrawDial(brush, charge);
            return;
        }

        // A short wind-back and release of the crown, well inside the hollow hub.
        float kick = Armed ? Math.Max(0, 1 - (Age - Warning) / 8f) : charge;
        Main.EntitySpriteDraw(watch, Projectile.Center - Main.screenPosition, null, Color.White,
            -0.28f * kick, watch.Size() / 2, 1.08f + 0.12f * kick, SpriteEffects.None);
        for (int i = 0; i < Segments; i++)
            DrawHand(brush, i, charge);
    }

    private void DrawDial(RabbitWatchBrush brush, float charge)
    {
        // Wind backwards in four uneven beats. The glint reaches twelve at ignition.
        float rewind = charge - 0.031f * MathF.Sin(charge * 4 * MathHelper.TwoPi);
        int count = Segments;
        float head = count * (1.75f - rewind);
        bool hot = Armed;
        float width = hot ? Width : 3 + 3 * charge;
        float burst = hot ? 1 - (Age - Warning) / (float)(Lifetime - Warning) : 0;

        // Paint all shadows first so a joint cannot cut a dark notch into the next chord.
        Span<(Vector2 Start, float Angle, float Length)> rim = stackalloc (Vector2, float, float)[count];
        for (int i = 0; i < count; i++)
        {
            var (start, end) = Line(i);
            Vector2 delta = end - start;
            rim[i] = (start - Main.screenPosition, delta.ToRotation(), delta.Length());
            brush.Band(rim[i].Start, rim[i].Angle, rim[i].Length, width + 3, Shadow);
        }
        for (int i = 0; i < count; i++)
        {
            var (start, angle, length) = rim[i];
            if (hot)
            {
                brush.Band(start, angle, length, width, Heat);
                brush.Band(start, angle, length, 2.5f + burst * 1.5f, Color.White);
                continue;
            }
            float behind = (i + 0.5f + 2 * count - head) % count;
            float wake = Math.Max(0, 1 - behind / 11);
            Color gold = Color.Lerp(Amber, new Color(255, 241, 152), wake * wake);
            brush.Band(start, angle, length, width, gold);
            if (wake > 0)
                brush.Band(start, angle, length, 2, Color.White * wake);
        }

        if (!hot)
        {
            int chord = (int)head % count;
            Vector2 tip = Vector2.Lerp(rim[chord].Start, rim[(chord + 1) % count].Start, head % 1);
            // Short tangential scratches catch the light in the wake of the glint.
            for (int i = 1; i <= 3; i++)
            {
                int j = (chord + 3 * i) % count;
                Vector2 mark = Vector2.Lerp(rim[j].Start, rim[(j + 1) % count].Start, head % 1);
                Vector2 tangent = rim[j].Angle.ToRotationVector2();
                brush.Trail(mark + tangent * (32 - 4 * i), mark, 16, new Color(255, 189, 82, 0) * (0.85f - i * 0.18f));
            }
            brush.Flash(tip, rim[chord].Angle, 44 + charge * 28, new Color(255, 214, 104, 0));
        }
        else
        {
            // Only the gleams fade. Both sides of the rim remain clear for all ten ticks.
            for (int i = 0; i < 3; i++)
            {
                int j = (count * 3 / 4 + i * count / 3) % count;
                brush.Flash(rim[j].Start, rim[j].Angle - burst, 76 * burst, new Color(255, 169, 104, 0) * burst);
            }
        }
    }

    private void DrawHand(RabbitWatchBrush brush, int index, float charge)
    {
        var (start, end) = Line(index);
        start -= Main.screenPosition;
        end -= Main.screenPosition;
        Vector2 delta = end - start;
        float angle = delta.ToRotation();
        float length = delta.Length();
        bool hot = Armed;
        int elapsed = Age - Warning;
        float width = hot ? Width : 3 + 3 * charge;
        if (hot)
        {
            // Reconstruct only the already swept tip, including after a late join.
            Vector2 center = Projectile.Center - Main.screenPosition;
            float lag = Math.Min(elapsed, 5) * MathHelper.Pi / (Lifetime - Warning);
            Vector2 oldTip = center + (end - center).RotatedBy(-lag);
            brush.Trail(oldTip, end, 18, new Color(77, 152, 175, 0) * 0.65f);
        }

        brush.Band(start, angle, length, width + 3, Shadow);
        brush.Band(start, angle, length, width, hot ? Heat : Amber);
        if (hot)
        {
            brush.Band(start, angle, length, 3, Color.White);
            // A glint runs out to the tip once per quarter-turn. Clip it to the shaft.
            float travel = elapsed * 2f / (Lifetime - Warning) % 1;
            float front = travel * 1.32f;
            brush.Trail(Vector2.Lerp(start, end, Math.Max(0, front - 0.32f)),
                Vector2.Lerp(start, end, Math.Min(1, front)), Width,
                new Color(255, 210, 154, 0) * Math.Min(1, (1 - travel) * 5));
            float flash = Math.Max(0, 1 - elapsed / 7f);
            brush.Flash(end, angle, 32 + 58 * flash, new Color(255, 156, 97, 0) * (0.42f + 0.58f * flash));
            return;
        }

        // The shafts stay at their true starting angles. Only the gold chevrons
        // advance along the future clockwise arc (+Y on the right, -Y on the left).
        float fill = charge * charge;
        brush.Band(start, angle, length * fill, 2, new Color(255, 243, 183));
        brush.Trail(Vector2.Lerp(start, end, Math.Max(0, fill - 0.34f)),
            Vector2.Lerp(start, end, fill), 16, new Color(255, 194, 77, 0) * 0.8f);
        brush.Flash(end, angle - charge, 28 + 30 * fill, new Color(255, 203, 93, 0) * (0.4f + 0.6f * fill));
        Vector2 pivot = Projectile.Center - Main.screenPosition;
        Vector2 radius = end - pivot;
        float advance = 22 + 24 * charge - 1.6f * MathF.Sin(charge * MathHelper.TwoPi * 2);
        for (int i = 0; i < 2; i++)
        {
            float turn = (advance + i * 15) / radius.Length();
            Vector2 tip = pivot + radius.RotatedBy(turn);
            for (int side = -1; side <= 1; side += 2)
            {
                float back = angle + turn - MathHelper.PiOver2 + side * 0.64f;
                brush.Band(tip, back, 14, 6, Shadow);
                brush.Band(tip, back, 13, 3.5f, i == 0 ? Amber : new Color(255, 226, 134));
            }
        }
    }
}
