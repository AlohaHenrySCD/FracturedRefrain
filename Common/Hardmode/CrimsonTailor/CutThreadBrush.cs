using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

// All points are screen-relative. The full-length strand is the danger cue.
// Off-axis filaments have soft ends and never carry a moving white flash.
internal readonly struct CutThreadBrush
{
    private readonly Texture2D band, ribbon, streak;
    private readonly Rectangle core;
    private static readonly Color Shadow = new(40, 6, 32);
    private static readonly Color Scarlet = new(255, 42, 80);
    private static readonly Color Gold = new(255, 179, 51);

    internal CutThreadBrush(int type)
    {
        // Use an opaque patch of the braid, including at the two endpoints.
        // Until the client has loaded it, use the needle's silver shaft.
        bool ready = ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out ribbon);
        band = ready ? ribbon : TextureAssets.Projectile[type].Value;
        core = ready ? new Rectangle(108, 29, 40, 6) : new Rectangle(12, 4, 6, 2);
        ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out streak);
    }

    internal void Draw(Vector2 center, Vector2 axis, float reach, int beat, bool last)
    {
        Color edge = last ? Gold : Scarlet;
        float angle = axis.ToRotation();
        Vector2 normal = new(-axis.Y, axis.X);
        if (beat >= 5)
        {
            // No intact strand remains after the fifth damaging frame.
            float loose = (beat - 4) / 6f;
            if (loose >= 1) return;
            for (int i = -3; i <= 3; i++)
            {
                float sign = i % 2 == 0 ? 1 : -1;
                Vector2 tear = center + axis * (i * 358 + sign * loose * 53)
                    + normal * (sign * loose * 21);
                Silk(tear, angle + sign * loose * .35f, 113 * (1 - loose), 9,
                    edge * (.46f * (1 - loose)));
            }
            return;
        }

        if (beat < 0)
        {
            float tension = MathHelper.SmoothStep(0, 1, (beat + 8f) / 7);
            float width = 2.2f + .9f * (1 + beat / (float)TailorRules.Warning) + 2 * tension;
            Strand(center, angle, reach * 2, width + 3, Shadow * .81f);
            Sheen(center, angle, reach * 2, 24 + tension * 9, edge * .37f);
            Strand(center, angle, reach * 2, width, Scarlet);
            Strand(center, angle, reach * 2, last ? width * .72f : 1.4f,
                last ? Gold : new Color(255, 145, 155));
            // The two loose threads close in perpendicular to the cut. Their
            // last seven ticks coincide with the existing graze window.
            for (int i = -6; i <= 6 && tension < 1; i++)
            {
                float wave = MathF.Sin(i * 1.64f + beat * .19f);
                Vector2 loop = center + axis * (i * reach / 7);
                float height = (5.2f + 1.6f * wave) * (1 - tension);
                float tilt = wave * .012f * (1 - tension);
                Color tint = edge * (.67f * (1 - tension));
                Silk(loop + normal * height, angle + tilt, 211, 5, tint);
                Silk(loop - normal * height, angle - tilt, 211, 5, tint);
            }
            return;
        }

        // The entire 20-pixel ribbon bites at once. Narrow the white reflection
        // as the cut settles, leaving the actual damage band at full width.
        Strand(center, angle, reach * 2, 23, Shadow * .68f);
        Strand(center, angle, reach * 2, 20, edge * .41f);
        Sheen(center, angle, reach * 2, 58 - beat * 4, edge * .84f);
        Sheen(center, angle, reach * 2, 32 - beat * 3, new Color(141, 167, 211, 0));
        for (int side = -1; side <= 1; side += 2)
            Strand(center + normal * (side * 9), angle, reach * 2, 2, edge * .9f);
        Strand(center, angle, reach * 2, 6 - beat * .75f, Color.White);
        for (int i = -5; i <= 5; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;
            Vector2 point = center + axis * (i * reach / 6) + normal * (side * (4 + beat));
            Silk(point, angle + side * .03f, 235 - beat * 31, 8, new Color(183, 204, 242, 0));
        }
    }

    internal void Flight(Vector2 center, Vector2 axis, int age, bool shuttle, Vector2 hand)
    {
        if (shuttle)
        {
            Vector2 tether = hand - center;
            float width = age <= TailorRules.ThrowTicks ? 1.6f : 2.3f;
            Strand(center + tether * .5f, tether.ToRotation(), tether.Length(), width, Scarlet * .86f);
            if (age > TailorRules.ThrowTicks && age < TailorRules.RecallTick) return;
        }
        if (streak == null) return;
        bool recall = shuttle && age >= TailorRules.RecallTick;
        int moving = recall ? age - TailorRules.RecallTick + 1 : age;
        float speed = recall ? TailorRules.RecallSpeed : shuttle ? TailorRules.ThrowSpeed : TailorRules.NeedleSpeed;
        float length = Math.Min(shuttle ? 103 : 69, moving * speed);
        Main.EntitySpriteDraw(streak, center, null, new Color(255, 44, 96, 0), axis.ToRotation(),
            new Vector2(streak.Width, streak.Height * .5f),
            new Vector2(length, shuttle ? 26 : 17) / streak.Size(), SpriteEffects.None);
    }

    internal void Sever(Vector2 player, int age)
    {
        // The failed weave already draws its cut across the local player in
        // DrawLoom. Lift the torn edges only. No white star or suggested exit.
        Vector2 axis = Vector2.Normalize(new Vector2(220, -87));
        Vector2 normal = new(-axis.Y, axis.X);
        float spread = Math.Clamp(age / 5f, 0, 1);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 point = player + side * (axis * 112 + normal * (4 + 18 * spread));
            Silk(point, axis.ToRotation() + spread * .16f, 195, 16, Scarlet * (.9f - .6f * spread));
            Silk(point - normal * side * 8, axis.ToRotation() - spread * .08f, 146, 7,
                new Color(255, 59, 36, 0) * (1 - spread));
        }
    }

    private void Strand(Vector2 point, float angle, float length, float width, Color color) =>
        Main.EntitySpriteDraw(band, point, core, color, angle, new Vector2(core.Width, core.Height) * .5f,
            new Vector2(length / core.Width, width / core.Height), SpriteEffects.None);

    private void Sheen(Vector2 point, float angle, float length, float height, Color color)
    {
        if (ribbon != null)
            Main.EntitySpriteDraw(ribbon, point, new Rectangle(28, 0, 200, 64), color, angle,
                new Vector2(100, 32), new Vector2(length / 200, height / 64), SpriteEffects.None);
    }

    private void Silk(Vector2 point, float angle, float length, float height, Color color)
    {
        if (ribbon != null)
            Main.EntitySpriteDraw(ribbon, point, null, color, angle, ribbon.Size() * .5f,
                new Vector2(length, height) / ribbon.Size(), SpriteEffects.None);
    }
}
