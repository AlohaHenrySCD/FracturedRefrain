using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// Screen-space only, from FactoryHazard.PreDraw. Reconstruct steam and chips
// from time instead of allocating particles or keeping per-shot trail arrays.
internal readonly struct FoundryBrush
{
    private readonly Texture2D band, streak, bloom;
    private readonly Rectangle crop;
    private static readonly Color Iron = new(32, 28, 39);
    private static readonly Color Steel = new(169, 211, 218);
    private static readonly Color Brass = new(255, 171, 68);
    private static readonly Color Fire = new(255, 85, 19, 0);

    internal FoundryBrush(int type)
    {
        ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out streak);
        ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out bloom);
        bool ready = ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out var beam);
        band = ready ? beam : TextureAssets.Projectile[type].Value;
        crop = ready ? new Rectangle(20, 24, 216, 16) : new Rectangle(0, 8, 48, 4);
    }

    internal static bool Visible(Vector2 point, float pad) =>
        point.X > -pad && point.X < Main.screenWidth + pad &&
        point.Y > -pad && point.Y < Main.screenHeight + pad;

    internal void Band(Vector2 from, float angle, float length, float width, Color color) =>
        Main.EntitySpriteDraw(band, from, crop, color, angle, new Vector2(0, crop.Height * .5f),
            new Vector2(length / crop.Width, width / crop.Height), SpriteEffects.None);

    // Long hazards use the feathered full braid. Reserve the tight crop for
    // short metal edges so the track never reads as a solid slab.
    internal void Braid(Vector2 from, float angle, float length, float width, Color tint)
    {
        Rectangle source = new(crop.X, 0, crop.Width, band.Height);
        Main.EntitySpriteDraw(band, from, source, tint, angle, new Vector2(0, source.Height * .5f),
            new Vector2(length / source.Width, width * 2.4f / source.Height), SpriteEffects.None);
    }

    internal void Trail(Vector2 from, float angle, float length, float height, Color glow)
    {
        if (streak == null) return;
        Main.EntitySpriteDraw(streak, from, null, glow, angle, new Vector2(0, streak.Height * .5f),
            new Vector2(length / streak.Width, height / streak.Height), SpriteEffects.None);
    }

    private void Glow(Vector2 point, float size, Color glow)
    {
        if (bloom != null)
            Main.EntitySpriteDraw(bloom, point, null, glow, 0, bloom.Size() / 2, size / bloom.Width, SpriteEffects.None);
    }

    internal void Sight(Vector2 a, Vector2 b, float pulse)
    {
        Vector2 d = b - a;
        float angle = d.ToRotation(), length = d.Length();
        Band(a, angle, length, 5 + pulse * 2, Iron * .75f);
        Band(a, angle, length, 2 + pulse * 2, Color.Lerp(Steel, Brass, pulse));
    }

    internal void Wake(Vector2 from, Vector2 to, Round round, int age, int segment)
    {
        Vector2 d = to - from;
        float angle = d.ToRotation(), length = d.Length();
        float fade = 1 - segment * .17f;
        bool forge = round is Round.ForgeLeft or Round.ForgeRight;
        Color glow = round == Round.Prism ? new Color(154, 107, 240, 0) : Fire;
        Band(from, angle, length + 1, (forge ? 11 : 7) * fade, glow * (.85f * fade));
        // A sheared second plume peels away from the actual trajectory.
        Vector2 normal = new(-d.Y / length, d.X / length);
        float roll = MathF.Sin((age - segment * 2) * .43f + angle * 4);
        Vector2 offset = normal * (roll * segment * (forge ? 2.4f : 1.4f));
        Trail(from - d + offset, angle, length * 2, (forge ? 26 : 17) * fade,
            (segment <= 2 ? glow : new Color(155, 166, 173, 96)) * (fade * .55f));
        if (segment == 3)
            Trail(from + offset * 2, angle + roll * .32f, 12, 6, new Color(255, 176, 73, 0) * .8f);
    }

    internal void Head(Vector2 center, float angle, Round round, int age)
    {
        Vector2 axis = angle.ToRotationVector2();
        float flicker = MathF.Sin(age * .54f + angle * 3);
        bool prism = round == Round.Prism;
        // A broken arm can freeze the hull while locked shots continue.
        // Use this head's actual first live frames for the ignition flash.
        int ignition = age - FoundrySalvo.Warning - 1;
        if (ignition is >= 0 and < 5)
            Glow(center, 72 - ignition * 8, (prism ? new Color(209, 146, 255, 0) :
                new Color(255, 190, 63, 0)) * (.84f - .15f * ignition));
        Glow(center, 54 + flicker * 8, (prism ? new Color(155, 88, 252, 0) : Fire) * .72f);
        if (round is Round.Steel or Round.Prism)
        {
            // Cold shank, hammer head, hot seam.
            Band(center - axis * 9, angle, 18, 10, Iron);
            Band(center - axis * 6, angle, 14, 6, prism ? Color.Plum : Steel);
            Band(center - axis * 6, angle, 5, 14, Iron);
            Band(center - axis * 5, angle, 3, 11, prism ? Color.Lavender : Brass);
            Band(center + axis, angle, 6, 3, Color.LightYellow);
            return;
        }

        bool ember = round is Round.SlagCW or Round.SlagCCW;
        float spin = ember ? angle + age * .18f : angle;
        Vector2 blade = spin.ToRotationVector2();
        Band(center - blade * 8, spin, 16, 14, Iron);
        Band(center - blade * 6, spin, 12, 11, new Color(239, 74, 19));
        Band(center - blade * 5, spin, 10, 6, new Color(255, 212, 108));
        if (ember)
        {
            Vector2 chip = new(-blade.Y, blade.X);
            Band(center + chip * 5 - blade * 3, spin, 7, 3, Steel);
        }
        else
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float jet = angle + side * (.19f + .08f * flicker);
                Trail(center - jet.ToRotationVector2() * 45, jet, 45, 12, Fire * .8f);
            }
        }
    }

    internal void Conduit(Vector2 from, Vector2 to, float width, Color tint, int age, int warning)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length < 1) return;
        Vector2 axis = delta / length;
        float angle = axis.ToRotation();
        bool live = age > warning;
        // The core stays exactly on the collision axis. Only the soft plasma
        // travels, including on the long vertical boundary outside the view.
        Braid(from, angle, length, live ? width : 3, Iron * .86f);
        if (live)
        {
            Braid(from, angle, length, width * .82f, tint * .8f);
            Braid(from, angle, length, 3, Steel);
        }
        for (int i = 0; i * 80 < length; ++i)
        {
            Vector2 start = from + axis * (i * 80);
            if (!Visible(start, 140)) continue;
            float span = Math.Min(80, length - i * 80);
            float pulse = .5f + .5f * MathF.Sin(age * .25f - i * 1.6f);
            if (!live)
            {
                Sight(start, start + axis * (span * (.32f + .48f * age / warning)), pulse * age / warning);
                continue;
            }
            Trail(start, angle, span, width * (1.1f + pulse), new Color(82, 161, 206, 0) * .74f);
            float pos = ((age * 4 + i * 13) % 65) / 80f;
            Band(start + axis * (span * pos), angle, span * .18f, 4, Brass);
        }
    }

    internal void Stop(Vector2 point, Vector2 axis, int age)
    {
        float angle = axis.ToRotation(), spread = .8f + .14f * MathF.Sin(age * .22f);
        Glow(point, 50, new Color(44, 229, 140, 0) * .75f);
        for (int side = -1; side <= 1; side += 2)
        {
            float a = angle + side * spread;
            Band(point, a, 17, 9, Iron);
            Band(point, a, 15, 5, Color.SpringGreen);
        }
    }

    internal static void Impact(int type, Vector2 center, int side, int age)
    {
        if (!Visible(center, 100)) return;
        Texture2D wave = TextureAssets.Projectile[type].Value;
        SpriteEffects flip = side > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        for (int i = 2; i >= 0; i--)
        {
            Vector2 position = center - Vector2.UnitX * (side * i * 17);
            float height = 32 - i * (7 + MathF.Sin(age * .5f) * 2);
            Color color = i == 0 ? Color.White : Fire * (.55f / i);
            Main.EntitySpriteDraw(wave, position, null, color, 0, wave.Size() / 2,
                new Vector2(52, height) / wave.Size(), flip);
        }
    }
}
