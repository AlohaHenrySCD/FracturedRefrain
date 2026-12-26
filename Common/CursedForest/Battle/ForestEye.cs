using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestEye : ForestHazard
{
    internal const float Tracking = 2, Leading = 3;
    internal const int Beam = 15;
    private const int Lock = -25;
    private const float Reach = 2140, Width = 34;
    protected override int Margin => (int)Reach;
    protected override int Finish => Beam + 11;
    protected override bool Dangerous => Age is >= 0 and < Beam;
    private bool Following => Projectile.velocity.Y is Tracking or Leading;
    private Vector2 Axis
    {
        get
        {
            if (!Following)
                return Projectile.velocity;
            Player player = Main.player[(int)Projectile.velocity.X];
            Vector2 aim = Projectile.velocity.Y == Leading ? HangingMan.Lead(player, -Lock + 4, 1100) : player.Center;
            return (aim - Projectile.Center).SafeNormalize(Vector2.UnitY);
        }
    }

    protected override void UpdateAttack()
    {
        if (!Following || Age < Lock)
            return;
        // Never fire using a locally estimated target. Wait for the authority's lock.
        if (Main.netMode == NetmodeID.MultiplayerClient)
            Projectile.ai[2] = Lock - 1;
        else if (ForestWorld.Online(Main.player[(int)Projectile.velocity.X]))
        {
            Projectile.velocity = Axis;
            Projectile.netUpdate = true;
        }
        else
            Projectile.Kill();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Hits(targetHitbox, Projectile.Center, Projectile.Center + Axis * Reach, Width);

    protected override void Effects()
    {
        Lighting.AddLight(Projectile.Center, .52f, .14f, .66f);
        if (Age == Lock + 1)
            SoundEngine.PlaySound(SoundID.Item29 with { Volume = .72f, Pitch = .22f }, Projectile.Center);
        if (Age == 0)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = .82f, Pitch = -.37f }, Projectile.Center);
            for (int i = 0; i < 24; ++i)
                Dust.NewDustPerfect(Projectile.Center + Axis * (i * 68), DustID.PurpleTorch,
                    Main.rand.NextVector2Circular(4, 4), Scale: 1.6f).noGravity = true;
        }
    }

    protected override void Draw(SpriteBatch batch, Texture2D texture, Vector2 center)
    {
        Vector2 axis = Axis, tip = center + axis * Reach;
        Color lilac = new(207, 106, 255), white = new(255, 244, 202);
        float fade = 1 - Ease((Age - Beam) / 10f);
        if (Following)
        {
            Color glance = Projectile.velocity.Y == Leading ? new Color(255, 144, 98) : lilac;
            ForestInk.Line(batch, center, tip, 6, glance * .22f);
            ForestInk.Line(batch, center, tip, 2, glance);
            if (Projectile.velocity.Y == Leading)
                ForestPuppet.Piece(batch, 13, center, axis.ToRotation(), new Vector2(1.6f, .4f), glance);
        }
        else if (Age < 0)
        {
            float charge = Ease(1 - Age / (float)Lock);
            ForestInk.Line(batch, center, tip, Width, lilac * (.15f + .19f * charge));
            ForestInk.Guide(batch, center, tip, white, charge);
        }
        else
        {
            ForestInk.Line(batch, center, tip, Width + 24, new Color(176, 58, 239, 0) * (.33f * fade));
            ForestInk.Line(batch, center, tip, Width * fade, lilac * fade);
            ForestInk.Line(batch, center, tip, (19 + 3 * MathF.Sin(Age)) * fade, white * fade);
        }
        int frame = Age >= -3 ? 2 : Age is < -44 or > -8 ? 1 : 0;
        batch.Draw(texture, center, new Rectangle(0, frame * 88, 104, 88), Color.White * fade, 0,
            new Vector2(52, 44), 1, SpriteEffects.None, 0);
        if (frame == 0)
            batch.Draw(texture, center + axis * 8, new Rectangle(0, 264, 24, 26),
                Projectile.velocity.Y == Leading ? new Color(255, 134, 83) : Color.White, 0,
                new Vector2(12, 13), 1, SpriteEffects.None, 0);
    }
}
