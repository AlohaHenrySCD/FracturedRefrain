using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// Drawn only by the core and its live shots. Nothing here launches a projectile.
internal static class FactorySalvo
{
    internal const int FlashTicks = 10;
    private static readonly Color Copper = new(255, 149, 54);
    private static readonly Color Spark = new(255, 211, 126);
    private static readonly Color Current = new(45, 219, 229);
    private static readonly Color Ink = new(20, 36, 57);

    internal static void Guns(Projectile core, int face, int remaining)
    {
        // The 38x34 sprite ends at x=36, with barrel centres at y=8 and 27.
        // Mirror these highlights with the hull, never move the real +/-14 spawns.
        int age = FlashTicks - remaining;
        ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D haze);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 muzzle = core.Center + new Vector2(face * 17, side < 0 ? -9 : 10) * core.scale;
            Vector2 forward = new(face, side * .12f);
            float fade = remaining / (float)FlashTicks;
            Vector2 smoke = muzzle + new Vector2(face * (10 - age * 1.4f), side * 2 - age * .9f) * core.scale;
            if (haze != null)
                Main.EntitySpriteDraw(haze, smoke - Main.screenPosition, null, Ink * (.29f * fade),
                    0, haze.Size() * .5f, (16 + age * 2) * core.scale / haze.Width, SpriteEffects.None);
            if (age >= 5) continue;
            float heat = 1 - age / 5f;
            Vector2 tip = muzzle + forward * ((8 + 18 * heat) * core.scale);
            Stroke(muzzle, tip, 6 * core.scale, Ink * (.56f * heat));
            Beam(muzzle, tip, 13 * core.scale, Copper, .85f * heat);
            Star(muzzle, (13 + 12 * heat) * core.scale, Spark, .78f * heat, side * .23f);
        }
    }

    internal static void Exhaust(Projectile shell)
    {
        float heat = (shell.timeLeft - 55) / 10f;
        Vector2 aim = shell.velocity.SafeNormalize(Vector2.UnitX);
        Star(shell.Center - aim * 10, 12 + heat * 12, Copper, heat * .69f, aim.ToRotation());
    }

    internal static void DroneArc(Vector2 left, Vector2 right, float tick, bool sweeping)
    {
        // One 18 px contact strip. Two fine travelling arcs meet on that same axis.
        Vector2 middle = (left + right) * .5f;
        Vector2 axis = (right - left).SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-axis.Y, axis.X);
        float power = sweeping ? .68f : 1;
        Stroke(left, right, 3.5f, Ink * (.54f * power));
        Beam(left, right, 6, Current, .33f * power);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 start = side < 0 ? left : right;
            Vector2 prior = start;
            for (int i = 1; i <= 6; i++)
            {
                float u = i / 6f;
                float bend = i == 6 ? 0 : 4 * MathF.Sin(i * 2.3f - tick * .32f + side);
                Vector2 point = Vector2.Lerp(start, middle, u) + normal * bend;
                Beam(prior, point, 5, Current, .5f * power);
                prior = point;
            }
            float pulse = (tick + (side < 0 ? 0 : 7)) % MachineRules.DroneInterval / MachineRules.DroneInterval;
            Vector2 spark = Vector2.Lerp(start, middle, pulse);
            Star(spark, 13, Current, .46f * power * MathF.Sin(pulse * MathHelper.Pi));
        }
    }

    internal static void Sweep(Vector2 from, Vector2 end, int left)
    {
        // Only the ray knows its actual aim, target fallback and lifetime.
        if (end == Vector2.Zero || left <= 0) return;
        Vector2 delta = end - from;
        Vector2 axis = delta.SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-axis.Y, axis.X);
        float age = 30 - left;
        float open = Math.Clamp(Math.Min(age + 1, left) / 5f, 0, 1);
        Stroke(from, end, 7, Ink * .52f);
        // Clip away the beam's fading ends for the continuous, full-length centre.
        Stroke(from, end, 3, new Color(255, 211, 126, 0) * .58f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = normal * (side * 6);
            Beam(from + edge, end + edge, 12, Copper, .37f);
            Vector2 vent = from + normal * (side * (3 + 9 * open));
            Beam(vent - axis * 7, vent + axis * 14, 11, Copper, .6f);
            Star(vent, 20, Spark, .5f, axis.ToRotation());
        }
        for (int i = 0; i < 3; i++)
        {
            float travel = (age + i * 4) % 12 / 12;
            Vector2 tail = from + delta * (travel * .86f);
            Beam(tail, tail + delta * .14f, 9, Spark, .33f * MathF.Sin(travel * MathHelper.Pi));
        }
    }

    // A narrow, translucent underpaint keeps additive flashes legible on bright skies.
    private static void Stroke(Vector2 from, Vector2 to, float width, Color color)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam)) return;
        Rectangle band = new(20, 24, 216, 16);
        Vector2 delta = to - from;
        Main.EntitySpriteDraw(beam, (from + to) * .5f - Main.screenPosition, band, color, delta.ToRotation(),
            band.Size() * .5f, new Vector2(delta.Length() / band.Width, width / band.Height), SpriteEffects.None);
    }
}
