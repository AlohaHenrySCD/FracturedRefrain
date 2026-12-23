using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// One synchronized projectile per salvo. Its velocity fixes the aim, never
// the position. The parent cancels the entire salvo before changing phase.
public abstract class FurnaceHazard : FactoryHazard
{
    internal override int Side => 0;
    protected Vector2 Origin => Projectile.Center;

    protected static void Stroke(Vector2 start, float angle, float length, float width, Color color)
    {
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, start - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), color, angle, new Vector2(0, .5f),
            new Vector2(length, width), SpriteEffects.None, 0);
    }

    protected void Telegraph(Vector2 axis, float start, float end, Color color)
    {
        float strength = Age / (float)Warning;
        float angle = axis.ToRotation();
        Stroke(Origin + axis * start, angle, end - start, 2, color * (.15f + strength * .25f));
        for (float d = start; d < end; d += 48)
            Stroke(Origin + axis * d, angle, Math.Min(24, end - d), 3 + 2 * strength, color * (.5f + .5f * strength));
    }
}

public sealed class RivetFan : FurnaceHazard
{
    protected override int Warning => 30;
    protected override int Duration => Warning + 54;
    private const int Speed = 19;
    internal Vector2 Direction(int index) => Projectile.velocity.RotatedBy(index * MathHelper.Pi / 12);
    private Vector2 Head(Vector2 direction) => Origin + direction * (Speed * (Age - Warning));

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int spread = Boss?.Phase ?? 0;
        for (int i = -spread; i <= spread; i++)
        {
            Vector2 direction = Direction(i);
            Vector2 head = Head(direction);
            float at = 0;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                head - direction * 12, head + direction * 12, 14, ref at)) return true;
        }
        return false;
    }

    protected override void PlayCue()
    {
        if (Age == 1) SoundEngine.PlaySound(SoundID.Item37, Origin);
        if (Age == Warning + 1) SoundEngine.PlaySound(SoundID.Item40, Origin);
    }

    protected override void Draw()
    {
        int spread = Boss.Phase;
        var rivet = TextureAssets.Projectile[Type].Value;
        int flight = Age - Warning;
        if (flight is > 0 and <= 12)
        {
            float brightness = 1 - (flight - 1) / 12f;
            Vector2 muzzle = Origin - Main.screenPosition;
            EngineerFX.Glow(muzzle, 62, Color.OrangeRed * brightness);
            EngineerFX.Star(muzzle, 36 * brightness, Color.LightYellow * brightness, Projectile.velocity.ToRotation());
            float radius = 9 + flight * 3;
            for (int i = 0; i < 24; i++)
            {
                Vector2 point = (i * MathHelper.TwoPi / 24).ToRotationVector2();
                EngineerFX.Line(muzzle + point * radius, muzzle + point.RotatedBy(MathHelper.TwoPi / 24) * radius,
                    1 + 4 * brightness, Color.Gold * brightness);
            }
        }
        for (int i = -spread; i <= spread; i++)
        {
            Vector2 direction = Direction(i);
            if (Age <= Warning)
            {
                Telegraph(direction, 0, Speed * (Duration - Warning), new Color(255, 171, 64));
                continue;
            }
            Vector2 head = Head(direction) - Main.screenPosition;
            float angle = direction.ToRotation();
            for (int j = 0; j < Math.Min(flight, 4); j++)
            {
                Vector2 segment = head - direction * (j * Speed);
                EngineerFX.Line(segment, segment - direction * Speed, 10 - j * 2,
                    Color.Lerp(Color.Gold, Color.OrangeRed, j / 3f) * (.85f - .2f * j));
            }
            if ((flight + i + spread) % 3 == 0)
            {
                Vector2 fleck = head - direction * 17 + direction.RotatedBy(MathHelper.PiOver2) * (i % 2 == 0 ? 9 : -9);
                EngineerFX.Line(fleck, fleck - direction * 6, 2, Color.Gold);
            }
            EngineerFX.Glow(head, 21, Color.Orange * .65f);
            Main.spriteBatch.Draw(rivet, head, null, Color.White, angle,
                rivet.Size() / 2, 1f, SpriteEffects.None, 0);
            EngineerFX.Star(head + direction * 6, 8, Color.LightYellow * .8f, angle);
        }
    }
}

public sealed class FurnaceCross : FurnaceHazard
{
    protected override int Warning => 60;
    protected override int Duration => Warning + 54;
    private const int Hub = 96, Reach = 1120, Width = 24;
    internal int Sign => Projectile.velocity.X < 0 ? -1 : 1;
    private float Angle => Sign * MathHelper.ToRadians(70) * Math.Max(0, Age - Warning - 1) / (Duration - Warning - 1);
    internal Vector2 Axis(int index) => (Angle + index * MathHelper.PiOver2).ToRotationVector2();

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 axis = Axis(i);
            float at = 0;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Origin + axis * Hub, Origin + axis * Reach, Width, ref at)) return true;
        }
        return false;
    }

    protected override void PlayCue()
    {
        if (Age == 1 || Age == 31) SoundEngine.PlaySound(SoundID.Item93, Origin);
        if (Age == Warning + 1) SoundEngine.PlaySound(SoundID.Item14, Origin);
    }

    protected override void Draw()
    {
        var beam = TextureAssets.Projectile[Type].Value;
        if (Age <= Warning) DrawDial();
        for (int i = 0; i < 4; i++)
        {
            Vector2 axis = Axis(i);
            float angle = axis.ToRotation();
            if (Age <= Warning)
            {
                Telegraph(axis, Hub, Reach, new Color(255, 108, 37));
                // Repeated chevrons show which way the live arms will turn.
                for (int d = Hub + 40; d < Reach; d += 200)
                {
                    Vector2 tip = Origin + axis * d + axis.RotatedBy(Sign * MathHelper.PiOver2) * (18 + Age % 15);
                    Stroke(tip, angle - Sign * MathHelper.PiOver4, 14, 4, Color.Gold);
                    Stroke(tip, angle - Sign * 3 * MathHelper.PiOver4, 14, 4, Color.Gold);
                }
                continue;
            }
            int fired = Age - Warning - 1;
            Vector2 center = Origin - Main.screenPosition;
            for (int lag = 1; lag <= 2 && lag <= fired; lag++)
            {
                Vector2 echo = axis.RotatedBy(-lag * Sign * MathHelper.ToRadians(70) / (Duration - Warning - 1));
                EngineerFX.Line(center + echo * Hub, center + echo * Reach, Width - lag * 4,
                    Color.OrangeRed * (.24f / lag));
            }
            Stroke(Origin + axis * Hub, angle, Reach - Hub, 36, Color.OrangeRed * .19f);
            for (int d = Hub; d < Reach; d += beam.Width)
                Main.spriteBatch.Draw(beam, Origin + axis * d - Main.screenPosition, null, Color.White,
                    angle, new Vector2(0, Width / 2), 1f, SpriteEffects.None, 0);
            EngineerFX.Line(center + axis * Hub, center + axis * Reach, 4, Color.White * .85f);
            Vector2 normal = new(-axis.Y, axis.X);
            for (int d = Hub + fired * 13 % 84; d < Reach; d += 84)
            {
                Vector2 offset = normal * (8 * MathF.Sin(.045f * d - fired));
                EngineerFX.Line(center + axis * d + offset, center + axis * Math.Min(Reach, d + 33) + offset * .5f,
                    3, Color.Gold * .85f);
            }
            if (fired < 10)
            {
                float strength = 1 - fired / 10f;
                Vector2 spark = center + axis * (Hub + 32);
                EngineerFX.Star(spark, 30 * strength, Color.LightYellow * strength, angle);
                EngineerFX.Glow(spark, 30, Color.OrangeRed * strength);
            }
        }

        for (int i = 0; i < 32; i++)
        {
            float a = i * MathHelper.TwoPi / 32 + Sign * Age * .015f;
            Stroke(Origin + a.ToRotationVector2() * Hub, a + MathHelper.PiOver2, 14, 4, Color.SpringGreen);
        }
    }

    private void DrawDial()
    {
        Vector2 center = Origin - Main.screenPosition;
        float remaining = 1 - Age / (float)Warning;
        Color brass = new(230, 138, 52);
        for (int i = 0; i < 48; i++)
        {
            float angle = i * MathHelper.TwoPi / 48 - Sign * Age * .025f;
            Vector2 radial = angle.ToRotationVector2();
            bool major = i % 4 == 0;
            Vector2 rim = center + radial * (Hub + 20);
            Stroke(Origin + radial * (Hub + 20), angle, major ? 15 : 7, major ? 5 : 3, brass * .9f);
            EngineerFX.Line(rim, center + radial.RotatedBy(.105f) * (Hub + 20), 2, Color.Orange * .55f);
            if (!major) continue;
            Vector2 mark = rim + radial * (15 + remaining * 70);
            EngineerFX.Line(mark, mark + radial * 8, 4, Color.Gold * (1 - remaining * .65f));
        }
    }
}
