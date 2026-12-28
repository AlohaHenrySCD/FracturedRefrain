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

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (NPC.life <= 0 && Fighting)
        {
            // Two broken springs unwind from the coat, away from the loot.
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 12; i++)
            {
                Vector2 thread = new(side * (18 + i * 2), -8 + 14 * MathF.Sin(i * 0.55f));
                Dust.NewDustPerfect(NPC.Center + thread, i % 3 == 0 ? DustID.Iron : DustID.Copper,
                    new Vector2(side * (1 + i * 0.35f), -5 + i * 0.42f), Scale: 1.5f);
            }
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            Vector2 spoke = (MathHelper.TwoPi * i / 3).ToRotationVector2();
            Dust.NewDustPerfect(NPC.Center + spoke * 24, i % 2 == 0 ? DustID.Copper : DustID.Iron,
                spoke * 2, Scale: 1.4f).noGravity = true;
        }
    }

    private bool seenBeat, playedOverload, opening;

    private void PlayCues()
    {
        // Arrive can last several client ticks while waiting for the anchored first route.
        if (State == Beat.Arrive)
            return;
        if (!seenBeat)
        {
            opening = State == Beat.WindUp && Step == 1 && Time <= 2 && !overloaded;
            playedOverload = overloaded;
            seenBeat = true;
        }
        if (State != Beat.WindUp || Step != 1 || Time >= 20)
            opening = false;
        if (overloaded && !playedOverload)
        {
            playedOverload = true;
            SoundEngine.PlaySound(SoundID.Item37, NPC.Center);
            CombatText.NewText(NPC.Hitbox, Ice, Mod.GetLocalization("ClockworkRabbit.Overload").Value);
        }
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
    private static readonly Vector2 Origin = new(112, 206);

    private void LoadCostume()
    {
        gentleman = ModContent.Request<Texture2D>(Texture + "_Gentleman");
        windingKey = ModContent.Request<Texture2D>(ModContent.GetInstance<RabbitSpring>().Texture);
    }

    public override void Unload() => gentleman = windingKey = null;

    private Pose CurrentPose => State switch
    {
        Beat.WindUp when Time >= WarnTime - 12 => Pose.Crouch,
        Beat.Move => Pose.Leap,
        Beat.ChaseKey when Time >= ChaseDelay =>
            HopTick < 4 || HopTick >= HopFlight - 4 ? Pose.Crouch : Pose.Leap,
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

    // Arrest the swing at the far end for six ticks. Run back through the
    // vertical before the first reverse preview. This never moves his feet.
    private static float Pendulum(int tick) =>
        MathHelper.SmoothStep(0, 1, Math.Clamp(tick / 8f, 0, 1))
        - 1.72f * MathHelper.SmoothStep(0, 1, Math.Clamp((tick - 14) / 10f, 0, 1));

    private float Lean => State switch
    {
        Beat.Move => StrideAngle(Math.Min(Time / (float)MoveTime, 1)),
        Beat.Volley when overloaded => Pendulum(Time) * 0.105f,
        Beat.WindUp when opening => -0.12f * (1 - MathHelper.SmoothStep(0, 1, Time / 20f)) + 0.045f * Time / WarnTime,
        Beat.WindUp when Step == -4 => -0.076f * Math.Max(0, 1 - Time / 8f) + 0.045f * Time / WarnTime,
        Beat.WindUp => 0.045f * Time / WarnTime,
        Beat.ChaseKey when Time >= ChaseDelay => 0.1f * (HopProgress - 0.5f),
        Beat.Stalled => -0.09f * MathHelper.SmoothStep(0, 1, Math.Min(Time / 5f, 1)) *
            Math.Min(1, Math.Max(0, (StallTime - Time) / 12f)),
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

        float progress = Math.Min(1f, Time / (float)WarnTime);
        if (!NPC.IsABestiaryIconDummy)
            DrawMechanism(batch, feet);
        if (Rewinding && (State == Beat.WindUp || State == Beat.Move && Time < MoveTime))
            DrawRewind(batch, screenPos);

        if (Chasing)
        {
            Vector2 previous = path[0] - screenPos;
            for (int i = 1; i <= 36; i++)
            {
                float t = i / 36f;
                Vector2 next = ChasePosition(t) - screenPos;
                if (i % 2 != 0)
                    Stroke(batch, previous, next, Brass, 2);
                previous = next;
            }
        }
        DrawRabbit(batch, feet, CurrentPose, Lean, tint);
        if (Chasing)
            DrawFlyingSpring(batch, screenPos);
        if (StallActive && Time < 24)
            DrawSpringRecoil(batch, screenPos);
        // Keep the arrows visible even when a short or vertical route overlaps the coat.
        if (State == Beat.WindUp)
            DrawWarning(batch, screenPos, progress);
        if (State == Beat.WindUp || State == Beat.Move && Time < MoveTime)
            DrawLanding(batch, PositionAt(1) - screenPos);
        if (StallActive)
            DrawClock(batch, feet - Vector2.UnitY * 240);
        if (State == Beat.Volley)
        {
            Texture2D button = TextureAssets.Projectile[ModContent.ProjectileType<Projectiles.RabbitButton>()].Value;
            for (int i = 0; i < 5 - Time * 5 / VolleyTime; i++)
                batch.Draw(button, feet + new Vector2((i - 2) * 16, -216), null,
                    Color.White, 0, button.Size() / 2, 0.72f, SpriteEffects.None, 0);
        }
        return false;
    }

    private void DrawMechanism(SpriteBatch batch, Vector2 feet)
    {
        // Keep the light behind the upper body, clear of the foot markers and the real key.
        if (State is Beat.ChaseKey or Beat.Leave or Beat.Arrive || State == Beat.Stalled && !StallActive)
            return;
        float sign = FacesRight ? 1 : -1;
        Vector2 shoulder = feet + new Vector2(-36 * sign, -114);
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D glow))
        {
            float charge = State == Beat.WindUp ? Math.Min(1, Time / (float)WarnTime) : 0;
            Color hue = overloaded ? new(86, 190, 255, 0) : new(255, 155, 54, 0);
            hue = Color.Lerp(hue, new Color(118, 220, 255, 0), charge);
            // A dim, slower backlight behind the coat, clipped to the encounter.
            Vector2 parallax = (new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f - shoulder) * 0.12f;
            batch.Draw(glow, shoulder + parallax, null, hue * (0.19f + charge * 0.19f), Lean, glow.Size() / 2,
                new Vector2(322, 228) / glow.Size(), SpriteEffects.None, 0);
        }

        RabbitWatchBrush brush = new(batch, TextureAssets.Npc[Type].Value);
        if (State == Beat.Volley && overloaded)
        {
            // A short bob of light by the winding key. The previous samples catch
            // up to it during the hold, then trail in the opposite direction.
            Vector2 Bob(int tick) => shoulder + new Vector2(-39 * sign, -67) +
                Vector2.UnitY.RotatedBy(sign * (0.25f + Pendulum(tick) * 0.66f)) * 93;
            float fade = Math.Clamp((VolleyTime - Time) / 5f, 0, 1);
            for (int i = 0; i < 3; i++)
                brush.Trail(Bob(Time - 2 * i - 2), Bob(Time - 2 * i), 22,
                    new Color(102, 224, 255, 0) * (fade * (0.92f - i * 0.27f)));
            brush.Flash(Bob(Time), 0, Time is >= 8 and <= 14 ? 58 : 38,
                (Time > 14 ? CopperGlow : new Color(130, 243, 255, 0)) * fade);
        }
        if (opening || (State == Beat.Move && Time < 8))
        {
            float fade = opening ? 1 - Time / 20f : 1 - Time / 8f;
            Vector2 kick = opening ? new(-sign * 45, -74) : PositionAt(0) - PositionAt(0.12f);
            Vector2 tip = shoulder - Vector2.UnitX * (24 * sign);
            Color spark = opening ? new Color(143, 234, 255, 0) : CopperGlow;
            brush.Trail(tip + kick * 1.6f, tip, 32, spark * fade);
            brush.Flash(tip, Lean, 66, spark * fade);
        }
    }

    private void DrawRewind(SpriteBatch batch, Vector2 screen)
    {
        // Sample the locked route so a skipped frame or a new spectator gets
        // the same silhouettes, even on a nearly vertical return leap.
        bool preview = State == Beat.WindUp;
        int duration = preview ? WarnTime : MoveTime;
        float progress = Math.Min(1f, Time / (float)duration);
        Vector2 lead = PositionAt(progress);
        for (int i = 2; i >= 1; i--)
        {
            float t = progress - 3f * i / duration;
            if (t < 0)
                continue;
            Vector2 echo = PositionAt(t);
            float separation = Math.Min(1, Vector2.Distance(echo, lead) / 42);
            Color tint = new Color(108, 177, 197) * ((i == 1 ? 0.19f : 0.09f) * separation);
            DrawRabbit(batch, echo + FootOffset - screen, Pose.Leap, StrideAngle(t), tint);
        }
        if (preview)
            DrawRabbit(batch, lead + FootOffset - screen, Pose.Leap, StrideAngle(progress),
                new Color(135, 222, 235) * 0.46f);
    }

    private float KeyAngle => FacesRight ? -1.06f : 1.06f;

    private static Vector2 KeyOffset(Pose pose, bool right)
    {
        // Key centre relative to the feet in each left-facing frame.
        Vector2 offset = pose switch
        {
            Pose.Crouch => new(38, -98),
            Pose.Leap => new(47, -112),
            _ => new(42, -117)
        };
        return right ? new(-offset.X, offset.Y) : offset;
    }

    private void DrawRabbit(SpriteBatch batch, Vector2 feet, Pose pose, float angle, Color tint)
    {
        bool right = FacesRight;
        if (!right)
            angle = -angle;
        float scale = NPC.IsABestiaryIconDummy ? 0.34f : 1f;
        if (NPC.IsABestiaryIconDummy)
            feet.Y -= Height * (1 - scale) / 2;
        if (State is not Beat.ChaseKey and not Beat.Stalled)
        {
            Vector2 offset = KeyOffset(pose, right);
            float winding = State == Beat.Volley && overloaded ? Pendulum(Time) * (right ? 0.46f : -0.46f) : 0;
            DrawKey(batch, feet + offset.RotatedBy(angle) * scale, KeyAngle + angle + winding, tint, scale * 1.18f);
        }

        SpriteEffects flip = right ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Texture2D sheet = gentleman.Value;
        Rectangle frame = sheet.Frame(1, 4, 0, (int)pose);
        batch.Draw(sheet, feet, frame, tint, angle, Origin, scale, flip, 0);
        if (State == Beat.WindUp && pose == Pose.Crouch && Time < WarnTime)
        {
            // Brighten the face of the watch already in his paw on the second tick.
            float flash = (WarnTime - Time) / 12f;
            Vector2 offset = new(-54, -61);
            Vector2 crop = Origin + offset - new Vector2(8);
            Rectangle dial = new((int)crop.X, frame.Y + (int)crop.Y, 16, 16);
            if (right)
                offset.X = -offset.X;
            Vector2 center = feet + offset.RotatedBy(angle) * scale;
            batch.Draw(sheet, center, dial, new Color(255, 225, 156, 0) * flash, angle, new Vector2(8), scale, flip, 0);
            Glint(batch, center, Rewinding ? Ice : Brass, (18 + 34 * flash) * scale, flash);
        }
    }

    private void DrawKey(SpriteBatch batch, Vector2 pos, float angle, Color tint, float scale)
    {
        Texture2D texture = windingKey.Value;
        batch.Draw(texture, pos, null, tint, angle, texture.Size() / 2, 1.5f * scale, SpriteEffects.None, 0);
    }

    private void DrawClock(SpriteBatch batch, Vector2 pos)
    {
        Texture2D dial = TextureAssets.Npc[Type].Value;
        batch.Draw(dial, pos, null, Color.White, 0, dial.Size() / 2, 1.4f, SpriteEffects.None, 0);
        pos.Y += 4; // The winding crown sits above the face.
        // Catch on the crown for six ticks, then recover the lost ticks by frame twelve.
        float ticks = Time < 12 ? Math.Max(0, (Time - 6) * 2) : Time;
        Vector2 hand = -Vector2.UnitY.RotatedBy(ticks / StallTime * MathHelper.TwoPi) * 15;
        Color needle = Time < StallTime - 60 ? Brass : Color.Crimson;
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

    private void Stroke(SpriteBatch batch, Vector2 from, Vector2 to, Color color, float width)
    {
        Vector2 v = to - from;
        RabbitWatchBrush brush = new(batch, TextureAssets.Npc[Type].Value);
        float angle = v.ToRotation();
        float length = v.Length();
        brush.Band(from, angle, length, width + 3, Ink);
        brush.Band(from, angle, length, width, color);
    }
}
