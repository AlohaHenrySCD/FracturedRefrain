using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongLightningStrike : ModProjectile
{
    private const int Warning = 64, End = Warning + 15, Lifetime = End + 12;
    private int Age => (int)Projectile.ai[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 38;
        Projectile.height = 2400;
        Projectile.hostile = true;
        Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime;
    }

    public override bool CanHitPlayer(Player target) => Age > Warning && Age <= End;

    public override void AI()
    {
        Projectile.ai[0]++;
        Projectile.timeLeft = Lifetime - Age + 1;
        if (Main.netMode == NetmodeID.Server)
            return;

        if (Age <= Warning)
        {
            Vector2 ray = (Age * 2.4f).ToRotationVector2();
            Dust.NewDustPerfect(Projectile.Center + ray * 55, DustID.Electric, -ray * 5).noGravity = true;
            return;
        }
        if (Age != Warning + 1)
            return;

        SoundEngine.PlaySound(SoundID.Thunder, Projectile.Center);
        for (int i = -12; i <= 12; i++)
        {
            Vector2 p = Projectile.Center + new Vector2(0, i * 32);
            Dust.NewDustPerfect(Projectile.Center, DustID.Electric,
                (i * 2.4f).ToRotationVector2() * (6 + i % 5)).noGravity = true;
            Lighting.AddLight(p, 0.9f, 1f, 1f);
            Dust.NewDustPerfect(p, DustID.Electric, new Vector2(i % 5, -2)).noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        Vector2 center = Projectile.Center - Main.screenPosition;
        Rectangle pixelRect = new(0, 0, 1, 1);
        void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 d = b - a;
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, center + a, pixelRect, color, d.ToRotation(),
                new Vector2(0, 0.5f), new Vector2(d.Length() + 1, width), SpriteEffects.None);
        }

        Texture2D glow = TextureAssets.Projectile[Type].Value;
        void Halo(Vector2 p, float width, float height, Color color) =>
            Main.EntitySpriteDraw(glow, center + p, null, color, 0, glow.Size() / 2,
                new Vector2(width, height) / glow.Size(), SpriteEffects.None);

        Color cyan = new(95, 222, 255, 0);
        Color gold = new(255, 224, 130, 0);
        Color whiteAdd = new(230, 248, 255, 0);
        if (Age <= Warning)
        {
            float charge = Age / (float)Warning;
            float fade = MathF.Min(1f, Age / 12f);
            float pulse = 0.78f + 0.22f * MathF.Sin(Age * 0.45f);
            // Crisp additive vertical telegraph beam instead of stacked oval blobs.
            Line(new(0, -1200), new(0, 1200), (34 - charge * 20), cyan * (0.16f * fade * pulse));
            Line(new(0, -1200), new(0, 1200), (10 - charge * 5), cyan * (0.34f * fade * pulse));
            Line(new(0, -1200), new(0, 1200), 1.5f + charge * 2.5f, gold * (0.45f + charge * 0.5f) * fade);
            // Subtle additive glow at the upper storm cloud origin.
            Halo(new(0, -520), 150, 90, cyan * (0.32f * fade * (0.5f + 0.5f * charge)));
            Halo(new(0, -520), 64, 48, whiteAdd * (0.45f * charge));
        }
        else
        {
            float alpha = Math.Min(1, (Lifetime - Age) / 12f);
            float phase = Age / 3 + Projectile.identity * 0.73f;
            Vector2 last = new(0, -1200);
            for (int y = -1170; y <= 1200; y += 30)
            {
                Vector2 next = new(12 * MathF.Sin(y * 0.7f + phase) + 4 * MathF.Sin(y + phase), y);
                Line(last, next, 32, cyan * (0.24f * alpha));
                Line(last, next, 13, cyan * (0.52f * alpha));
                Line(last, next, 6, gold * (0.85f * alpha));
                Line(last, next, 3.2f, whiteAdd * alpha);
                if (y is -300 or -150 or 30)
                {
                    Vector2 branch = next;
                    int side = y == -150 ? -1 : 1;
                    for (int j = 1; j <= 7; j++)
                    {
                        Vector2 fork = next + new Vector2(side * (j * 10 + 9 * MathF.Sin(phase + j * 2)), j * 14);
                        Line(branch, fork, 4 - j * 0.45f, whiteAdd * (alpha * (1 - j * 0.09f)));
                        branch = fork;
                    }
                }
                last = next;
            }
            Halo(new(0, -520), 180, 100, cyan * (0.45f * alpha));
        }
        return false;
    }
}
