using System;
using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class CursedLash : ArmAttack
{
    internal const int RawDamage = 26, Duration = 22;
    private const int Segments = 14;
    private readonly Vector2[] points = new Vector2[Segments + 1];

    public override void SetDefaults()
    {
        Configure(10, Duration, false);
        Projectile.penetrate = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    // Drawing, collision and ward checks all use the same curved chain.
    protected override bool Advance()
    {
        var arm = Summoner;
        if (arm == null || !arm.Whipping)
            return false;
        Projectile.Center = points[0] = arm.Pose.LashStart;
        if (!OutsideWard(points[0], 10))
            return false;
        float t = 1 - Projectile.timeLeft / (float)Duration;
        float extension = MathF.Sin(MathHelper.Pi * t);
        Vector2 aim = Projectile.velocity;
        Vector2 normal = new(-aim.Y, aim.X);
        if (aim.X < 0)
            normal = -normal;
        for (int i = 1; i <= Segments; i++)
        {
            float u = i / (float)Segments;
            float curve = MathF.Sin((u - t * 2) * MathHelper.Pi) * (1 - extension);
            points[i] = points[0] + aim * ((42 + 180 * extension) * u) +
                normal * (curve * 84 * u + (t - .5f) * 68 * u);
            if (!OutsideWard(points[i], 10))
                return false;
        }
        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        for (int i = 1; i <= Segments; i++)
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                points[i - 1], points[i], 10, ref distance))
                return true;
        return false;
    }

    protected override void Trail()
    {
        Dust.NewDustPerfect(points[^1], DustID.PurpleTorch, -Projectile.velocity).noGravity = true;
        if (Projectile.timeLeft != Duration / 2)
            return;
        SoundEngine.PlaySound(SoundID.Item153, points[^1]);
        for (int i = 0; i < 10; i++)
            Dust.NewDustPerfect(points[^1], DustID.Shadowflame, (i * .628f).ToRotationVector2() * 3).noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || points[0] == Vector2.Zero)
            return false;
        Texture2D chain = TextureAssets.Projectile[Type].Value;
        for (int i = 1; i <= Segments; i++)
        {
            Vector2 segment = points[i] - points[i - 1];
            int frame = i == Segments ? 2 : i % 3 == 0 ? 1 : 0;
            Main.spriteBatch.Draw(chain, points[i - 1] - Main.screenPosition, new Rectangle(0, frame * 10, 20, 10),
                lightColor, segment.ToRotation(), new Vector2(0, 5), new Vector2((segment.Length() + 2) / 20, 1),
                SpriteEffects.None, 0);
        }
        return false;
    }
}
