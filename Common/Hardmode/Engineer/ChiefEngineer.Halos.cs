using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public sealed partial class ChiefEngineer
{
    // The first visible part collects the three independent instruments. An
    // arm can have a lower NPC index than its parent after reassembly.
    internal struct HaloSources
    {
        internal LiveRail Rail;
        internal DropHammer Hammer;
        internal FurnaceHazard Core;

        internal void Observe(ChiefEngineer owner, Projectile shot)
        {
            if (!shot.active || shot.ModProjectile is not FactoryHazard attack ||
                shot.ai[0] != owner.NPC.whoAmI || shot.ai[1] != owner.Encounter ||
                !owner.Working(attack.Side) || !attack.Halo.Visible) return;
            switch (attack)
            {
                case LiveRail rail: Rail = rail; break;
                case DropHammer hammer: Hammer = hammer; break;
                case FurnaceHazard core: Core = core; break;
            }
        }
    }

    private HaloSources halos;
    private ulong haloFrame = ulong.MaxValue;

    private void ReadHalos()
    {
        if (haloFrame == Main.GameUpdateCount) return;
        haloFrame = Main.GameUpdateCount;
        halos = default;
        foreach (Projectile shot in Main.ActiveProjectiles)
            halos.Observe(this, shot);
    }

    private void DrawHalo(SpriteBatch spriteBatch, Vector2 screenPos, bool foreground)
    {
        if (Main.netMode == NetmodeID.Server || Encounter == 0 || Absent > 0) return;
        Vector2 center = CoreCenter - screenPos;
        if (Clock < 0)
        {
            float vent = HaloTiming.Vent(Cycle);
            if (!foreground && vent < 1)
                DrawRim(center, 160 + 60 * vent, -vent, Color.LightCyan * (.65f * (1 - vent)), 2);
            return;
        }
        ReadHalos();
        if (halos.Core is not FurnaceHazard attack) return;
        HaloTiming time = attack.Halo;
        float power = attack is RivetFan ? 1 - time.FanBurst : 1;
        if (power <= 0) return;
        if (!foreground)
        {
            float spin = time.Age * .009f * (attack is FurnaceCross sweep ? -sweep.Sign : 1);
            Color brass = new Color(255, 171, 71) * power;
            var wheel = PartTexture("Flywheel");
            spriteBatch.Draw(wheel, center, null, brass * .32f, spin, wheel.Size() / 2, 368f / wheel.Width, 0, 0);
            DrawRim(center, 154, spin, brass * .52f, 2);
            DrawRim(center, 184, -spin, brass * .75f, 2);
            for (int i = 0; i < 48; i++)
            {
                Vector2 ray = (i * MathHelper.TwoPi / 48 - MathHelper.PiOver2).ToRotationVector2();
                bool lit = i < time.Charge * 48;
                EngineerFX.Line(center + ray * 181, center + ray * (i % 4 == 0 ? 165 : 175),
                    i % 4 == 0 ? 4 : 2, lit ? Color.LightGoldenrodYellow * power : brass * .32f);
            }
            return;
        }

        // Use the exact axes used by Colliding, even after a network age correction.
        if (attack is RivetFan fan)
        {
            for (int i = -Phase; i <= Phase; i++)
            {
                Vector2 axis = fan.Direction(i);
                Vector2 point = center + axis * (170 + 74 * time.FanBurst);
                Vector2 tangent = new(-axis.Y, axis.X);
                Color gold = Color.Lerp(Color.OrangeRed, Color.Gold, time.Charge) * power;
                EngineerFX.Glow(point, 29, gold * .8f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 edge = point + tangent * (side * 7);
                    EngineerFX.Line(point - axis * 14, edge, 3, gold);
                    EngineerFX.Line(edge, point + axis * 14, 3, Color.LightYellow * power);
                }
                EngineerFX.Star(point, 9 + 14 * time.Charge, Color.White * power, axis.ToRotation());
            }
        }
        else if (attack is FurnaceCross cross)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 axis = cross.Axis(i);
                Vector2 tangent = new(-axis.Y, axis.X);
                Vector2 tip = center + axis * (182 + (1 - time.Charge) * 25);
                EngineerFX.Glow(tip, 34, Color.OrangeRed * (.5f + time.Charge * .5f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 wing = tip - axis * 16 + tangent * (side * 14);
                    EngineerFX.Line(wing - axis * 9, tip - axis * 9, 5, Color.OrangeRed);
                    EngineerFX.Line(wing, tip, 4, Color.Gold);
                }
                EngineerFX.Star(tip, 12 + time.Charge * 10, Color.LightYellow, axis.ToRotation());
            }
        }
    }

    private static void DrawRim(Vector2 center, float radius, float spin, Color color, float width)
    {
        Vector2 ray = spin.ToRotationVector2();
        Vector2 step = (MathHelper.TwoPi / 96).ToRotationVector2();
        for (int i = 0; i < 96; i++)
        {
            Vector2 next = new(ray.X * step.X - ray.Y * step.Y, ray.Y * step.X + ray.X * step.Y);
            if (i % 12 != 0)
                EngineerFX.Line(center + ray * radius, center + next * radius, width, color);
            ray = next;
        }
    }

    internal void DrawArmHalo(SpriteBatch spriteBatch, Vector2 center, int side, bool foreground)
    {
        if (Main.netMode == NetmodeID.Server || Encounter == 0 || !Working(side)) return;
        ReadHalos();
        if (side == Rail && halos.Rail is LiveRail rail)
        {
            HaloTiming time = rail.Halo;
            float tilt = (rail.Vertical ? MathHelper.PiOver2 : 0) - .35f * (1 - time.Charge);
            float width = 108 - 12 * time.Charge;
            float power = time.Flight == 0 ? .5f + .38f * time.Charge : 1;
            Orbit(center + new Vector2(0, 10), foreground, tilt, width, 42, time.Age, Color.Cyan, power, true);
        }
        else if (side == Hammer && halos.Hammer is DropHammer hammer)
        {
            HaloTiming time = hammer.Halo;
            float shock = time.Shock(hammer.Impact);
            if (shock >= 1) return;
            float y = 22 - 55 + 37 * time.Charge + 52 * time.HammerFall(hammer.Impact);
            float power = (.5f + .5f * time.Charge) * (1 - shock);
            Orbit(center + new Vector2(0, y), foreground, .22f * (1 - time.Charge),
                95 + 50 * shock, 35 + 10 * shock, -time.Age, Color.OrangeRed, power, false);
        }
    }

    // Project each half of the orbit separately. The near rim passes over
    // the weapon while the dimmer back rim disappears behind its silhouette.
    private static void Orbit(Vector2 center, bool front, float tilt, float width, float height,
        int age, Color hue, float power, bool twin)
    {
        Vector2 axis = tilt.ToRotationVector2();
        Vector2 normal = new(-axis.Y, axis.X);
        Vector2 along = axis * width, across = normal * height;
        float intensity = power * (front ? 1 : .42f);
        float phase = age * .105f;
        Vector2 runner = phase.ToRotationVector2();
        Vector2 ray = front ? Vector2.UnitX : -Vector2.UnitX;
        Vector2 step = (MathHelper.Pi / 32).ToRotationVector2();
        Vector2 point = center + along * ray.X;
        for (int i = 0; i < 32; i++)
        {
            Vector2 next = new(ray.X * step.X - ray.Y * step.Y, ray.Y * step.X + ray.X * step.Y);
            Vector2 to = center + along * next.X + across * next.Y;
            float pulse = Math.Max(0, 1 - 5 * (1 - Vector2.Dot(ray, runner)));
            float depth = Math.Abs(ray.Y);
            float thickness = front ? 2 + 1.6f * depth : 1.5f;
            Color tint = Color.Lerp(hue, Color.White, pulse * .86f) * (intensity * (.65f + .35f * depth));
            EngineerFX.Line(point, to, thickness, tint);
            if (twin)
                EngineerFX.Line(point + normal * 7, to + normal * 7, thickness * .6f, tint * .8f);
            if (i % 4 == 0)
            {
                Vector2 spoke = axis * ray.X + normal * ray.Y;
                EngineerFX.Line(point + spoke * 4, point + spoke * (i % 8 == 0 ? 14 : 9),
                    front ? 3 : 2, Color.Goldenrod * intensity);
            }
            if (pulse > 0) EngineerFX.Line(point, to, 9, hue * (pulse * intensity * .35f));
            point = to;
            ray = next;
        }
        if ((runner.Y >= 0) == front)
        {
            Vector2 glint = center + along * runner.X + across * runner.Y;
            EngineerFX.Glow(glint, 24, hue * intensity);
            EngineerFX.Star(glint, 17, Color.White * intensity, tilt);
        }
    }
}
