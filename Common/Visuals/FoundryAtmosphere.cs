using System;
using FracturedRefrain.Common.Hardmode.Engineer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Visuals;

internal static class FoundryAtmosphere
{
    internal static void Draw(SpriteBatch batch, BattleSkyFrame frame)
    {
        if (Main.dedServ || Main.netMode == NetmodeID.Server || frame.Opacity <= 0f ||
            !ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom))
            return;

        // Bind light and exhaust to the painted windows, even when the sky pans or crops.
        Rectangle plate = frame.Plate;
        Vector2 scale = new(plate.Width / 1672f, plate.Height / 940f);
        Vector2 origin = new(plate.X, plate.Y);
        Vector2 center = new(bloom.Width * .5f, bloom.Height * .5f);
        Vector2 pixelScale = scale / new Vector2(bloom.Width, bloom.Height);
        float time = frame.Time;
        float heat = frame.Intensity;
        float kick = SalvoResponse(frame, out int beat);
        float left = kick * (beat == 2 ? .35f : 1f);
        float right = kick * (beat == 1 ? .35f : 1f);

        Boiler(217, 632, 398, 265, left);
        Boiler(155, 480, 272, 310, left);
        Boiler(72, 305, 239, 82, left);
        Boiler(1490, 610, 445, 305, right);
        Boiler(1549, 222, 171, 308, right);
        Boiler(1565, 102, 314, 111, right);

        Exhaust(127, 180, left);
        Exhaust(182, 250, left);
        Exhaust(1340, 250, right);
        Exhaust(1375, 292, right);

        // Roll cold, dense banks under the furnaces. Keep the air over the fight clear.
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < 5; i++)
            {
                float t = time * .32f + side * 2f + i * 1.8f;
                float x = 55f + i * 78f + 56f * MathF.Sin(t);
                float y = 664f + i * 39f + 27f * MathF.Cos(t);
                Cloud(side == 0 ? x : 1672f - x, y, 452f, 185f,
                    i % 2 == 0 ? new Color(76, 117, 135) : new Color(8, 17, 31), .21f);
            }
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var ember))
            DrawEmbers(batch, frame, ember, kick);

        void Cloud(float x, float y, float width, float height, Color tint, float strength)
        {
            batch.Draw(bloom, origin + new Vector2(x, y) * scale, null,
                tint * (strength * frame.Opacity), 0f, center,
                new Vector2(width, height) * pixelScale, SpriteEffects.None, 0f);
        }

        void Boiler(float x, float y, float width, float height, float surge)
        {
            float glow = .15f + heat * .12f + .04f * MathF.Sin(time * 3f + x) + surge * .34f;
            Cloud(x, y, width, height, new Color(180, 56, 7, 0), glow);
        }

        void Exhaust(float x, float y, float surge)
        {
            for (int i = 0; i < 5; i++)
            {
                float age = Fraction(time * .29f + x * .13f + i * .2f);
                float drift = age * (105f * age + 14f * MathF.Sin(time * 1.8f + i));
                float size = 52f + age * 180f;
                Cloud(x + drift, y - 156f * age, size * 1.25f, size,
                    new Color(108, 161, 179), (.12f + .07f * heat + .09f * surge) * MathF.Sin(age * MathF.PI));
            }
        }
    }

    // Echo actual releases, never the warning. The last double discharge wakes both banks.
    private static float SalvoResponse(BattleSkyFrame frame, out int beat)
    {
        for (int age = 0; age < 22; age++)
        {
            beat = FoundrySalvo.Beat(frame.Phase, frame.Tick - FoundrySalvo.Warning - age);
            if (beat != 0)
                return MathHelper.SmoothStep(0f, 1f, age / 4f) * MathHelper.SmoothStep(1f, 0f, (age - 4f) / 18f);
        }

        beat = 0;
        return 0f;
    }

    private static void DrawEmbers(SpriteBatch batch, BattleSkyFrame frame, Texture2D ember, float kick)
    {
        // The front layer stays at the screen edges, including on narrow displays.
        float scale = Math.Clamp(frame.Height / 940f, .75f, 1.65f);
        Vector2 head = new(ember.Width * .86f, ember.Height * .5f);
        int count = 24 + (int)(32 * frame.Intensity);
        for (int i = 0; i < count; i++)
        {
            float seed = Fraction(i * .618034f);
            float age = Fraction(frame.Time * (.11f + seed * .13f) + i * .427f);
            float sway = age * 10f + i;
            float edge = .025f + .18f * Fraction(i * .27183f) + .015f * MathF.Sin(sway);
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 pos = new(frame.Width * (side > 0 ? edge : 1f - edge), frame.Height * (.8f - age * .76f));
            float fade = MathF.Sin(MathF.PI * age) * frame.Opacity;
            float glow = fade * (.42f + .31f * seed + .16f * kick);
            Vector2 size = new((9f + 11f * seed) / ember.Width, (8f + 6f * seed) / ember.Height);
            batch.Draw(ember, pos, null, new Color(243, 118, 31, 0) * glow,
                -MathHelper.PiOver2 + side * .35f * MathF.Cos(sway), head, size * scale, SpriteEffects.None, 0f);
        }
    }

    private static float Fraction(float value) => value - MathF.Floor(value);
}
