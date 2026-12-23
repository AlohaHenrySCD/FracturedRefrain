using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

public sealed partial class ClockworkRabbitBoss
{
    private static readonly Color Ink = new(39, 19, 45);
    private static readonly Color Brass = new(255, 204, 86);
    private static readonly Color Ice = new(111, 243, 255);

    private void PlayCues()
    {
        if (State == Beat.WindUp && (Time == 1 || Time == WarnTime - 12))
            SoundEngine.PlaySound(SoundID.MenuTick with
            {
                Pitch = (Rewinding ? -1 : 1) * (Time == 1 ? 0.15f : 0.55f), Volume = 0.7f
            }, NPC.Center);
        if (State == Beat.Move && Time == 1)
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = Rewinding ? -0.6f : 0.25f }, NPC.Center);
        if (StallActive && Time == 1)
            SoundEngine.PlaySound(SoundID.Item4, NPC.Center);
        Lighting.AddLight(NPC.Center, 0.58f, 0.4f, 0.15f);
    }

    private enum Pose { Watch, Crouch, Leap, Startled }

    private static Asset<Texture2D> gentleman, windingKey;
    private static readonly Vector2 Origin = new(96, 174);

    private void LoadCostume()
    {
        gentleman = ModContent.Request<Texture2D>(Texture + "_Gentleman");
        windingKey = ModContent.Request<Texture2D>(Texture + "_Key");
    }

    public override void Unload() => gentleman = windingKey = null;

    private Pose CurrentPose => State switch
    {
        Beat.WindUp when Time >= WarnTime - 12 => Pose.Crouch,
        Beat.Move => Pose.Leap,
        Beat.ChaseKey when Time >= ChaseDelay =>
            (Time - ChaseDelay) % HopTime is < 4 or >= HopTime - 4 ? Pose.Crouch : Pose.Leap,
        Beat.Stalled when StallActive => Pose.Startled,
        _ => Pose.Watch
    };

    // Rewind the same stride facing the original direction, including the preview.
    private bool FacesRight => State switch
    {
        Beat.WindUp or Beat.Move or Beat.Volley => path[Segment].X > path[Segment - 1].X,
        Beat.ChaseKey or Beat.Stalled => key.X > path[0].X,
        _ => NPC.direction > 0
    };

    private float StrideAngle(float progress) => Jumping
        ? MathHelper.Lerp(-0.08f, 0.08f, Rewinding ? 1 - progress : progress)
        : 0.05f * MathF.Sin(progress * MathHelper.Pi);

    private float Lean => State switch
    {
        Beat.Move => StrideAngle(Math.Min(Time / (float)MoveTime, 1)),
        Beat.WindUp => 0.045f * Time / WarnTime,
        Beat.ChaseKey when Time >= ChaseDelay => 0.1f * ((Time - ChaseDelay) % HopTime / (float)HopTime - 0.5f),
        Beat.Stalled => -0.08f * MathF.Exp(-Time / 16f) * MathF.Sin(Time * 0.45f),
        _ => 0.015f * MathF.Sin(Time * 0.13f)
    };

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        Vector2 feet = NPC.Bottom - screenPos;
        Color tint = Color.Lerp(drawColor, Color.White, 0.65f);
        if (State == Beat.Leave)
            tint *= MathHelper.Clamp(1 - Time / 90f, 0, 1);

        float progress = Time / (float)WarnTime;
        if (State == Beat.WindUp && Rewinding)
            DrawRabbit(batch, PositionAt(progress) + FootOffset - screenPos,
                Pose.Leap, StrideAngle(progress), Ice * 0.52f);

        if (State == Beat.ChaseKey)
        {
            float u = Math.Min(1f, Time / 48f);
            Vector2 start = path[0] + FootOffset + KeyOffset(Pose.Watch, FacesRight);
            Vector2 pos = Vector2.SmoothStep(start, key, u) - screenPos;
            pos.Y -= 640 * u * (1 - u);
            DrawKey(batch, pos, KeyAngle + u * MathHelper.TwoPi, Color.White, 1);
        }

        DrawRabbit(batch, feet, CurrentPose, Lean, tint);
        // Keep the arrows visible even when a short or vertical route overlaps the coat.
        if (State == Beat.WindUp)
            DrawWarning(batch, screenPos, progress);
        if (State == Beat.WindUp || State == Beat.Move && Time < MoveTime)
            DrawLanding(batch, PositionAt(1) - screenPos);
        if (StallActive)
            DrawClock(batch, feet - Vector2.UnitY * 210, Time / (float)StallTime);
        if (State == Beat.Volley)
        {
            Texture2D button = TextureAssets.Projectile[ModContent.ProjectileType<Projectiles.RabbitButton>()].Value;
            for (int i = 0; i < 5 - Time / 18; i++)
                batch.Draw(button, feet + new Vector2((i - 2) * 16, -186), null,
                    Color.White, 0, button.Size() / 2, 0.72f, SpriteEffects.None, 0);
        }
        return false;
    }

    private float KeyAngle => FacesRight ? -1.06f : 1.06f;

    private static Vector2 KeyOffset(Pose pose, bool right)
    {
        // Seat the shaft two pixels inside the coat, then offset to the centre of the key.
        Vector2 socket = pose switch
        {
            Pose.Crouch => new(16, -74),
            Pose.Leap => new(24, -86),
            _ => new(20, -90)
        };
        Vector2 offset = socket + new Vector2(16, -9);
        return right ? new(-offset.X, offset.Y) : offset;
    }

    private void DrawRabbit(SpriteBatch batch, Vector2 feet, Pose pose, float angle, Color tint)
    {
        bool right = FacesRight;
        if (!right)
            angle = -angle;
        float scale = NPC.IsABestiaryIconDummy ? 0.4f : 1f;
        if (NPC.IsABestiaryIconDummy)
            feet.Y -= Height * (1 - scale) / 2;
        if (State is not Beat.ChaseKey and not Beat.Stalled)
        {
            Vector2 offset = KeyOffset(pose, right);
            DrawKey(batch, feet + offset.RotatedBy(angle) * scale, KeyAngle + angle, tint, scale);
        }

        SpriteEffects flip = right ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Texture2D sheet = gentleman.Value;
        Rectangle frame = sheet.Frame(1, 4, 0, (int)pose);
        batch.Draw(sheet, feet, frame, tint, angle, Origin, scale, flip, 0);
        if (State == Beat.WindUp && pose == Pose.Crouch && Time < WarnTime)
        {
            // Brighten the face of the watch already in his paw on the second tick.
            float flash = (WarnTime - Time) / 12f;
            Vector2 offset = new(-46, -52);
            Vector2 crop = Origin + offset - new Vector2(7);
            Rectangle dial = new((int)crop.X, frame.Y + (int)crop.Y, 14, 14);
            if (right)
                offset.X = -offset.X;
            Vector2 center = feet + offset.RotatedBy(angle) * scale;
            batch.Draw(sheet, center, dial, new Color(255, 225, 156, 0) * flash, angle, new Vector2(7), scale, flip, 0);
            Glint(batch, center, Rewinding ? Ice : Brass, (18 + 34 * flash) * scale, flash);
        }
    }

    private void DrawKey(SpriteBatch batch, Vector2 pos, float angle, Color tint, float scale)
    {
        Texture2D texture = windingKey.Value;
        batch.Draw(texture, pos, null, tint, angle, texture.Size() / 2, 1.5f * scale, SpriteEffects.None, 0);
    }

    private void DrawClock(SpriteBatch batch, Vector2 pos, float elapsed)
    {
        Texture2D dial = TextureAssets.Npc[Type].Value;
        batch.Draw(dial, pos, null, Color.White, 0, dial.Size() / 2, 1.4f, SpriteEffects.None, 0);
        pos.Y += 4; // The winding crown sits above the face.
        Vector2 hand = -Vector2.UnitY.RotatedBy(elapsed * MathHelper.TwoPi) * 15;
        Color needle = elapsed < 2f / 3f ? Brass : Color.Crimson;
        Stroke(batch, pos, pos + hand, needle, 3);
        Glint(batch, pos + hand, needle, 24, 0.75f);
    }

    private static void Glint(SpriteBatch batch, Vector2 center, Color tint, float diameter, float strength)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
            batch.Draw(star, center, null, new Color(tint.R, tint.G, tint.B, (byte)0) * strength,
                0, star.Size() / 2, diameter / star.Width, SpriteEffects.None, 0);
    }

    private void DrawWarning(SpriteBatch batch, Vector2 screen, float fraction)
    {
        Color color = Rewinding ? Ice : Brass;
        // A travelling highlight sews the preview along the exact movement curve.
        bool haveBeam = ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam);
        int stitches = Jumping ? 16 : 10;
        for (int i = 0; i < stitches; i++)
        {
            Vector2 from = PositionAt(i / (float)stitches) - screen;
            Vector2 to = PositionAt((i + 0.78f) / stitches) - screen;
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length < 1f)
                continue;
            Color thread = color * (i < stitches * fraction ? 1f : 0.56f);
            if (!haveBeam)
            {
                Stroke(batch, from, to, thread, 3);
                continue;
            }
            float angle = delta.ToRotation();
            Vector2 origin = new(0, beam.Height * 0.5f);
            float scaleX = length / beam.Width;
            batch.Draw(beam, from, null, Ink, angle, origin, new Vector2(scaleX, 32f / beam.Height), SpriteEffects.None, 0);
            batch.Draw(beam, from, null, thread, angle, origin, new Vector2(scaleX, 14f / beam.Height), SpriteEffects.None, 0);
        }
        Glint(batch, PositionAt(fraction) - screen, color, 42, 0.85f);
        // On near-vertical arcs both legs overlap. Move one set of chevrons with
        // the highlight rather than stamping up and down arrows on top of each other.
        bool overlap = Jumping && Math.Abs(path[Segment].X - path[Segment - 1].X) < 64;
        int sets = overlap ? 1 : 3;
        for (int i = 1; i <= sets; i++)
        {
            float t = overlap ? MathHelper.Clamp(fraction, 0.08f, 0.92f) : i * 0.25f;
            Vector2 tip = PositionAt(t) - screen;
            Vector2 tangent = PositionAt(t + 0.04f) - PositionAt(t - 0.04f);
            if (tangent.LengthSquared() < 1f)
                continue; // A vertical leap has no direction at the turn.
            Vector2 dir = Vector2.Normalize(tangent);
            Vector2 normal = new(-dir.Y, dir.X);
            for (int n = 0; n < (Rewinding ? 2 : 1); n++, tip -= dir * 12)
            {
                Stroke(batch, tip, tip - dir * 9 + normal * 7, color, 3);
                Stroke(batch, tip, tip - dir * 9 - normal * 7, color, 3);
            }
        }
    }

    private void DrawLanding(SpriteBatch batch, Vector2 end)
    {
        Color color = Rewinding ? Ice : Brass;
        // The brackets brighten on the second tick and stay put throughout the stride.
        float lockIn = State == Beat.Move ? 1f : MathHelper.Clamp(1f - (WarnTime - Time) / 12f, 0, 1);
        color = Color.Lerp(color, Color.White, lockIn * 0.48f);
        float arm = 10f + 4f * lockIn;
        // Four brackets outline the incoming hitbox, even on vertical leaps and short dashes.
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        {
            Vector2 corner = end + new Vector2(x * ContactWidth, y * ContactHeight) * 0.5f;
            Stroke(batch, corner, corner - Vector2.UnitX * x * arm, color, 4);
            Stroke(batch, corner, corner - Vector2.UnitY * y * (arm - 2), color, 4);
        }
    }

    private static void Stroke(SpriteBatch batch, Vector2 from, Vector2 to, Color color, float width)
    {
        Vector2 v = to - from;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        batch.Draw(pixel, from, new Rectangle(0, 0, 1, 1), Ink, v.ToRotation(), new Vector2(0, 0.5f),
            new Vector2(v.Length(), width + 3), SpriteEffects.None, 0);
        batch.Draw(pixel, from, new Rectangle(0, 0, 1, 1), color, v.ToRotation(), new Vector2(0, 0.5f),
            new Vector2(v.Length(), width), SpriteEffects.None, 0);
    }
}
