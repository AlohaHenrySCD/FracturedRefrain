using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestThorn : ForestHazard
{
    private const float Reach = 1560, Width = 34;
    internal const int Lifetime = 34;
    protected override int Finish => Lifetime;
    private Vector2 Root => Projectile.Center - Projectile.velocity * (Reach / 2);
    private float Length => Age < 0 ? Math.Max(0, 18 + Age) * 4 :
        MathHelper.Lerp(72, Reach, Math.Min(1, Age / 13f)) * (1 - Ease((Age - 23) / 11f));

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 tip = Root + Projectile.velocity * Length;
        Vector2 neck = tip - Projectile.velocity * Math.Min(Length, 45);
        return Hits(targetHitbox, Root, neck, Width) || Hits(targetHitbox, neck, tip, 16);
    }

    protected override void Effects()
    {
        if (Age == -22)
            SoundEngine.PlaySound(SoundID.Grass with { Pitch = -.6f }, Projectile.Center);
        if (Age == 0)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .65f, Pitch = -.35f }, Projectile.Center);
        if (Age is > 0 and <= 13)
            Dust.NewDustPerfect(Root + Projectile.velocity * Length, DustID.WoodFurniture,
                -Projectile.velocity * 8).noGravity = true;
    }

    protected override void Draw(SpriteBatch batch, Texture2D texture, Vector2 center)
    {
        Vector2 root = Root - Main.screenPosition;
        Vector2 dir = Projectile.velocity, side = new(-dir.Y, dir.X);
        Color sap = new(255, 97, 126), edge = new(255, 225, 176);
        if (Age < 0)
        {
            float tight = Math.Clamp(1 + Age / 42f, 0, 1);
            Vector2 far = root + dir * Reach;
            ForestInk.Line(batch, root, far, Width, sap * (.09f + tight * .15f));
            ForestInk.Guide(batch, root, far, sap, tight);
            ForestInk.Line(batch, root + side * 28, root - side * 28, 5, edge);
        }
        ForestInk.Bough(batch, texture, root, dir, Length, Color.White);
    }
}

internal static class ForestInk
{
    // Both branch sheets have a seamless stem above a spearhead, pointing right.
    internal static void Bough(SpriteBatch batch, Texture2D texture, Vector2 root, Vector2 direction,
        float length, Color tint, int skip = 0)
    {
        if (length <= 0)
            return;
        int step = texture.Width, row = texture.Height / 2;
        float angle = direction.ToRotation();
        Vector2 origin = new(0, row / 2f);
        for (int offset = 0; offset < length - step;)
        {
            int width = Math.Min(step - skip, (int)MathF.Ceiling(length - step - offset));
            batch.Draw(texture, root + direction * offset, new Rectangle(skip, 0, width, row), tint,
                angle, origin, 1, SpriteEffects.None, 0);
            offset += width;
            skip = 0;
        }
        int tip = Math.Min(step, (int)MathF.Ceiling(length));
        batch.Draw(texture, root + direction * (length - tip), new Rectangle(step - tip, row, tip, row),
            tint, angle, origin, 1, SpriteEffects.None, 0);
    }

    internal static void Line(SpriteBatch batch, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 delta = b - a;
        if (width <= 0 || delta.LengthSquared() < .01f)
            return;
        batch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), color,
            delta.ToRotation(), new Vector2(0, .5f), new Vector2(delta.Length() + .5f, width), SpriteEffects.None, 0);
    }

    internal static void Guide(SpriteBatch batch, Vector2 a, Vector2 b, Color color, float charge)
    {
        float length = Vector2.Distance(a, b);
        if (length < 1)
            return;
        Vector2 axis = (b - a) / length;
        Vector2 side = new(-axis.Y, axis.X);
        Line(batch, a, b, 5, new Color(35, 13, 38) * .8f);
        Line(batch, a, b, 2, color);
        float first = Math.Min(length * .8f, 24 + 88 * charge);
        for (float d = first; length > 20 && d < length; d += 88)
        {
            Vector2 peak = a + axis * d;
            Vector2 basePoint = peak - 15 * axis;
            Color glow = Color.Lerp(color, Color.White, charge);
            Line(batch, basePoint + side * 7, peak, 3, glow);
            Line(batch, basePoint - side * 7, peak, 3, glow);
        }
    }
}
