using System;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    // The boss can turn around on the first frame after contact. Remember the
    // last pass in world space so the loose ends don't swing round with it.
    private sealed class DashWake
    {
        public Vector2 Heading, LastCenter;
        public int LastTick;
    }

    private static readonly ConditionalWeakTable<CrimsonSeamTailor, DashWake> DashWakes = new();

    private static void DrawDashMotion(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 center, Vector2 aim, int frame)
    {
        const int stop = TailorRules.Dash + TailorRules.DashTicks;
        const int release = 10;
        if (Main.netMode == NetmodeID.Server || !boss.Fighting ||
            frame < TailorRules.Dash || frame >= stop + release)
            return;

        int age = frame - stop;
        float fade = 1;
        if (boss.DashTime > 0)
        {
            DashWake wake = DashWakes.GetOrCreateValue(boss);
            aim = wake.Heading = boss.NPC.velocity.SafeNormalize(aim);
            wake.LastCenter = boss.NPC.Center;
            wake.LastTick = boss.Tick;
        }
        else
        {
            // A counter or phase change cancels the dash. Never invent a wake
            // for a pass this client missed, or bridge a teleport with a trail.
            if (age < 0 || boss.EchoTime > 0 || !DashWakes.TryGetValue(boss, out DashWake wake))
                return;
            int skipped = boss.Tick - wake.LastTick - age - 1;
            if (skipped is < 0 or > 3) return;
            aim = wake.Heading;
            center += wake.LastCenter - boss.NPC.Center + aim * (TailorRules.DashSpeed * skipped);
            fade = 1 - MathHelper.SmoothStep(0, 1, (age + 1f) / release);
        }

        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak)) return;
        Vector2 normal = new(-aim.Y, aim.X);
        float angle = aim.ToRotation();
        float spread = Math.Max(age, 0) * 4;
        float length = Math.Min(330, (frame - TailorRules.Dash + 1) * TailorRules.DashSpeed) * fade;
        for (int side = -1; side <= 1; side += 2)
        {
            Color silk = side < 0 ? new Color(255, 139, 61, 0) : new Color(63, 205, 255, 0);
            Vector2 outward = normal * side;
            // A bow of displaced air splits at the leading shoulder, widens
            // past the coat and peels off into two fine, uneven filaments.
            float lift = 6 * MathF.Sin(frame * .54f + side);
            Vector2 last = center + aim * 91 + outward * (12 + spread);
            for (int i = 1; i <= 10; i++)
            {
                float u = i * .1f;
                float gap = 12 + (61 + lift) * u * (2 - u) + spread;
                Vector2 point = center + aim * (91 - 158 * u * u) + outward * gap;
                float weight = MathF.Sin(MathHelper.Pi * (u - .05f));
                // Match the feathered ends of the beam without doubling its
                // bright core at every joint in the bow.
                Vector2 overlap = (point - last) * .073f;
                Yarn(batch, last - overlap, point + overlap, 1 + weight * 3, silk * (weight * .84f * fade));
                last = point;
            }

            for (int j = 0; j < 3; j++)
            {
                float pulse = MathF.Sin(frame * .53f + side + 2.2f * j);
                float reach = length * (1 - .22f * j + .08f * pulse);
                Vector2 tip = center + aim * (25 - j * 27) + outward * (39 + 22 * j + 4 * pulse + spread);
                batch.Draw(streak, tip, null, silk * ((.77f - j * .14f) * fade),
                    angle - side * (.04f + .033f * j), new Vector2(streak.Width, streak.Height * .5f),
                    new Vector2(reach, j == 0 ? 30 : 14) / streak.Size(), SpriteEffects.None, 0);
            }
            if (age >= 0 || frame < TailorRules.Dash + 2) continue;
            for (int i = 0; i < 3; i++)
            {
                float t = ((frame - TailorRules.Dash + i * 3 + side) % 9) / 9f;
                Vector2 glint = center - aim * (68 + length * t) + outward * (54 + 34 * t + 8 * i);
                Fleck(batch, glint, 4, 22, silk * (1 - t), angle + MathHelper.PiOver2);
            }
        }
    }

    private static void DrawNeedleGuide(SpriteBatch batch, Vector2 center, Vector2 axis, int frame)
    {
        // The white tip marks the final center of the locked pass.
        Vector2 start = center + axis * 47;
        Vector2 end = center + axis * TailorRules.DashRange;
        bool locked = frame >= TailorRules.Lock;
        Color tint = locked ? Color.White : Dawn;
        float angle = axis.ToRotation() + MathHelper.PiOver2;
        Yarn(batch, start, end, locked ? 14 : 9, Velvet);
        Yarn(batch, start, end, locked ? 8 : 4, tint);
        float draw = (Math.Min(frame, TailorRules.Lock) - TailorRules.Telegraph) /
            (float)(TailorRules.Lock - TailorRules.Telegraph);
        Vector2 normal = new(-axis.Y, axis.X);
        for (int i = 0; i < 3; ++i)
        {
            Vector2 knot = Vector2.Lerp(start, end, .04f + .22f * draw + i * .28f);
            if (!locked)
            {
                Vector2 gap = normal * (16 * (1 - draw * draw));
                Yarn(batch, knot - axis * 78 + gap, knot, 2.4f, Dawn * .76f);
                Yarn(batch, knot - axis * 78 - gap, knot, 2.4f, Ice * .76f);
            }
            Fleck(batch, knot, locked ? 12 : 8, 23, tint, angle);
        }
        Fleck(batch, end, 14, 33, tint, angle);
        if (locked && ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
        {
            float pull = (frame - TailorRules.Lock) / (float)(TailorRules.Dash - TailorRules.Lock);
            Vector2 slide = Vector2.Lerp(end, start, pull * pull);
            batch.Draw(star, slide, null, Ice * .94f, angle, star.Size() * .5f,
                new Vector2(59, 97) / star.Size(), SpriteEffects.None, 0);
        }
    }
}
