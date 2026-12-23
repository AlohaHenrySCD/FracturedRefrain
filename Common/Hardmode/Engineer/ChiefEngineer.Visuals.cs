using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public sealed partial class ChiefEngineer
{
    private const int GearBurst = 22;
    private int lastVisualPhase, lastVisualBroken, burstLeft;

    // Seed the local edge detectors from the first snapshot, including late joins.
    private void UpdateEffects(EngineerCycle cycle)
    {
        if (burstLeft > 0) burstLeft--;
        if (lastVisualPhase != 0)
        {
            if (cycle.Phase > lastVisualPhase)
            {
                burstLeft = GearBurst;
                VentSteam(cycle.Phase);
            }
            int lost = Broken & ~lastVisualBroken;
            if ((lost & Rail) != 0) BreakSparks(-1);
            if ((lost & Hammer) != 0) BreakSparks(1);
        }
        lastVisualPhase = cycle.Phase;
        lastVisualBroken = Broken;
        if (cycle.Tick < 0 || burstLeft > 0)
            Lighting.AddLight(CoreCenter, .9f, .46f, .16f);
    }

    private void BreakSparks(int side)
    {
        Vector2 joint = Shoulder(side);
        for (int i = 0; i < 16; i++)
        {
            Vector2 kick = new Vector2(side * (4 + i % 8), 0).RotatedBy(i * .16f - 1.4f);
            Dust.NewDustPerfect(joint, DustID.Torch, kick, 20, default, 1.8f);
        }
    }

    internal float ArmCharge(int side)
    {
        if (!Working(side)) return 0;
        (int age, int duration) = ArmTiming(Cycle, side);
        return age < 0 || age >= duration ? 0 : (age + 1f) / duration;
    }

    internal static Texture2D PartTexture(string name) =>
        ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Engineer/" + name,
            AssetRequestMode.ImmediateLoad).Value;

    internal float WheelAngle => Main.GlobalTimeWrappedHourly * (Running ? Phase * .72f : .18f);

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 center = NPC.Center - screenPos;
        bool open = Clock < 0;
        DrawHalo(spriteBatch, screenPos, false);
        if (Phase >= 2 || open)
        {
            var steam = PartTexture("Exhaust");
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vent(steam, center + StackOffset(sign, false), sign, 0f);
                if (Phase == 3 || open)
                    Vent(steam, center + StackOffset(sign, true), sign, .5f);
            }
        }

        var wheel = PartTexture("Flywheel");
        float flare = burstLeft / (float)GearBurst;
        if (burstLeft > 0)
        {
            float spread = 1 - flare * flare;
            Color brass = new Color(255, 213, 123) * (flare * .85f);
            spriteBatch.Draw(wheel, center, null, brass, spread * 1.4f,
                wheel.Size() / 2, 1 + 1.35f * spread, 0, 0);
            spriteBatch.Draw(wheel, center, null, brass, -spread * 1.7f,
                wheel.Size() / 2, .8f + .95f * spread, 0, 0);
        }
        // Only the outer shell moves in perspective. The furnace and its muzzle stay fixed.
        Vector2 tilt = Vector2.Clamp(NPC.velocity / 16f, -Vector2.One, Vector2.One);
        spriteBatch.Draw(wheel, center - new Vector2(0, 34) - tilt * 4, null, new Color(124, 130, 152), WheelAngle,
            wheel.Size() / 2, 1f, 0, 0);
        var texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = texture.Frame(1, Main.npcFrameCount[Type], 0, open ? 1 : 0);
        spriteBatch.Draw(texture, center, frame, Color.White, 0, frame.Size() / 2, 1f, 0, 0);
        Vector2 breastplate = center + tilt * new Vector2(2, 1);
        DrawShell(PartTexture("Breastplate"), frame, breastplate);
        if (!open && Phase >= 2)
        {
            float pulse = .12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4 * Phase);
            float heat = (Phase == 3 ? .86f : .54f) + pulse;
            spriteBatch.Draw(PartTexture("FurnaceSeams"), breastplate, null, Color.White * heat, 0,
                frame.Size() / 2, 1f, 0, 0);
        }
        DrawShell(PartTexture("Visor"), new Rectangle(0, 0, frame.Width, frame.Height), center + tilt * new Vector2(3, 2));
        Vector2 core = CoreCenter - screenPos;
        if (open)
        {
            EngineerFX.Glow(core, 120, Color.Orange * .65f);
            EngineerFX.Star(core, 80, Color.LightYellow, Main.GlobalTimeWrappedHourly * .6f);
            if (Clock >= -45)
            {
                for (int i = 0; i < 15; i++)
                {
                    Vector2 ray = (MathHelper.TwoPi * i / 15 - MathHelper.PiOver2).ToRotationVector2();
                    Color light = i * 3 <= Clock + 45 ? Color.LightGoldenrodYellow : Color.LightCyan * .28f;
                    EngineerFX.Line(core + ray * 48, core + ray * 62, 4, light);
                }
            }
        }
        if (burstLeft > 0)
        {
            EngineerFX.Glow(core, 160, Color.Orange * flare);
            EngineerFX.Star(core, 162 * MathF.Sqrt(flare), Color.LightGoldenrodYellow * flare);
        }
        DrawHalo(spriteBatch, screenPos, true);
        return false;

        void DrawShell(Texture2D plate, Rectangle source, Vector2 position)
        {
            Vector2 origin = source.Size() / 2;
            spriteBatch.Draw(plate, position + new Vector2(4, 6), source, new Color(4, 5, 22) * .72f, 0, origin, 1f, 0, 0);
            spriteBatch.Draw(plate, position, source, Color.White, 0, origin, 1f, 0, 0);
        }

        void Vent(Texture2D puff, Vector2 stack, int side, float offset)
        {
            Color heat = open ? Color.LightCyan : Phase == 3 ? Color.OrangeRed : Color.Orange;
            EngineerFX.Glow(stack, 52, heat * .72f);
            for (int i = 0; i < 5; i++)
            {
                float age = (Main.GlobalTimeWrappedHourly * 1.5f + (i + offset) * .2f) % 1f;
                Vector2 drift = open
                    ? new(side * age * 160, -age * (142 - offset * 118) + age * age * 64)
                    : new(side * (age * age * 44 + MathF.Sin(age * 9) * 5), -age * 100);
                Color color = Color.Lerp(heat, open ? Color.White : Color.Gray, age);
                spriteBatch.Draw(puff, stack + drift, null, color * (.93f * (1 - age)), side * age,
                    puff.Size() / 2, .52f + age * (open ? 2.45f : 1.55f), 0, 0);
            }
            if (open || Phase != 3) return;
            for (int i = 0; i < 2; i++)
            {
                float t = (Main.GlobalTimeWrappedHourly * 1.25f + (i + offset) * .5f) % 1f;
                Vector2 tangent = new(side * 96, 456 * t - 180);
                Vector2 ember = stack + new Vector2(side * 96 * t, (228 * t - 180) * t);
                EngineerFX.Line(ember - tangent * .065f, ember, 3, Color.Gold * (1 - t));
                EngineerFX.Glow(ember, 20, Color.OrangeRed * (1 - t));
            }
        }
    }
}
