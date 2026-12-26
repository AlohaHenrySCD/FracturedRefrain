using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestLeaf : ForestHazard
{
    internal const int Travel = 41;
    protected override int Finish => Travel + 1;
    private const int Flip = -21;
    private static ulong lastCue;
    private Vector2 Point
    {
        get
        {
            float fall = Math.Max(0, Flip - Age);
            return Projectile.Center + new Vector2(21 * MathF.Sin(fall * .13f), -fall * 2.8f) +
                Projectile.velocity * Math.Max(0, Age);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Hits(targetHitbox, Point - Projectile.velocity * (Age == 0 ? .01f : 1), Point, 16);

    protected override void Effects()
    {
        if (Age is Flip or 0 && lastCue != Main.GameUpdateCount && Main.LocalPlayer.WithinRange(Point, 1000))
        {
            lastCue = Main.GameUpdateCount;
            SoundEngine.PlaySound(Age == Flip ? SoundID.Grass with { Pitch = .4f, Volume = .62f } :
                SoundID.Item7 with { Pitch = .66f, Volume = .68f }, Point);
        }
        if (Age >= 0 && Age % 3 == 0)
            Dust.NewDustPerfect(Point, DustID.OrangeTorch, -.1f * Projectile.velocity).noGravity = true;
    }

    protected override void Draw(SpriteBatch batch, Texture2D texture, Vector2 center)
    {
        Vector2 pos = Point - Main.screenPosition;
        bool sharp = Age >= Flip;
        float angle = sharp ? Projectile.velocity.ToRotation() : 1.2f * MathF.Sin(Age * .13f) + 1.57f;
        if (sharp && Age < 0)
        {
            Color glint = new(255, 179, 86);
            Vector2 tip = center + Projectile.velocity * Travel;
            ForestInk.Line(batch, center, tip, 2, glint * .42f);
            ForestInk.Line(batch, center, Vector2.Lerp(center, tip, Ease(1 - Age / (float)Flip)), 2, glint);
        }
        if (Age >= 0)
            ForestInk.Line(batch, pos - Projectile.velocity * 2.7f, pos, 6, new Color(255, 103, 61, 0) * .7f);
        batch.Draw(texture, pos, new Rectangle(0, sharp ? 26 : 0, 44, 26), Color.White,
            angle, new Vector2(22, 13), 1, SpriteEffects.None, 0);
    }
}
