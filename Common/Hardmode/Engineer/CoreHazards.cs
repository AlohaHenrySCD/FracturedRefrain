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
    private Vector2 Direction(int index) => Projectile.velocity.RotatedBy(index * MathHelper.Pi / 12);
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
        for (int i = -spread; i <= spread; i++)
        {
            Vector2 direction = Direction(i);
            if (Age <= Warning)
            {
                Telegraph(direction, 0, Speed * (Duration - Warning), new Color(255, 171, 64));
                continue;
            }
            Vector2 head = Head(direction);
            float angle = direction.ToRotation();
            Stroke(head - direction * 48, angle, 40, 6, new Color(247, 70, 17) * .6f);
            Stroke(head - direction * 32, angle, 26, 3, Color.Gold);
            Main.spriteBatch.Draw(rivet, head - Main.screenPosition, null, Color.White, angle,
                rivet.Size() / 2, 1f, SpriteEffects.None, 0);
        }
    }
}

public sealed class FurnaceCross : FurnaceHazard
{
    protected override int Warning => 60;
    protected override int Duration => Warning + 54;
    private const int Hub = 96, Reach = 1120, Width = 24;
    private int Sign => Projectile.velocity.X < 0 ? -1 : 1;
    private float Angle => Sign * MathHelper.ToRadians(70) * Math.Max(0, Age - Warning - 1) / (Duration - Warning - 1);
    private Vector2 Axis(int index) => (Angle + index * MathHelper.PiOver2).ToRotationVector2();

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
            Stroke(Origin + axis * Hub, angle, Reach - Hub, 36, Color.OrangeRed * .24f);
            for (int d = Hub; d < Reach; d += beam.Width)
                Main.spriteBatch.Draw(beam, Origin + axis * d - Main.screenPosition, null, Color.White,
                    angle, new Vector2(0, Width / 2), 1f, SpriteEffects.None, 0);
        }

        for (int i = 0; i < 32; i++)
        {
            float a = i * MathHelper.TwoPi / 32 + Sign * Age * .015f;
            Stroke(Origin + a.ToRotationVector2() * Hub, a + MathHelper.PiOver2, 14, 4, Color.SpringGreen);
        }
    }
}
