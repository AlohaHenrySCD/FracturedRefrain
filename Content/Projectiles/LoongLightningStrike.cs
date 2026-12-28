using System;
using FracturedRefrain.Common.Visuals;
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

        if (Age != Warning + 1)
            return;

        SoundEngine.PlaySound(SoundID.Thunder, Projectile.Center);
        for (int i = -12; i <= 12; i++)
            Lighting.AddLight(Projectile.Center + new Vector2(0, i * 32), 0.9f, 1f, 1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        // Use the same integer rectangle as player collision, including fractional spawn positions.
        Rectangle bounds = Projectile.Hitbox;
        Vector2 top = new Vector2(bounds.Center.X, bounds.Top) - Main.screenPosition;
        float radius = bounds.Width * 0.5f;
        float seed = (Projectile.identity & 255) * 2.4f;
        Texture2D mist = TextureAssets.Projectile[Type].Value;
        if (Age > End)
        {
            DrawMist(mist, top, radius, bounds.Height, seed, Age - End);
            return false;
        }

        // Omit the tapered ends so neither the long edges nor the joints wink out.
        // The projectile's own soft texture keeps the warning visible during asset loading.
        if (!ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam))
            beam = mist;
        Rectangle strip = new(beam.Width / 8, beam.Height / 4, beam.Width * 3 / 4, beam.Height / 2);
        Vector2 origin = new(0, strip.Height * 0.5f);
        void Stroke(Vector2 start, float angle, float length, float width, Color color) =>
            Main.EntitySpriteDraw(beam, start, strip, color, angle, origin,
                new Vector2(length / strip.Width, width / strip.Height), SpriteEffects.None);

        Color ink = new(8, 25, 46, 222);
        Color ice = new(125, 225, 255, 0);
        bool warning = Age <= Warning;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 edge = top + new Vector2(side * (radius - 2), 0);
            Stroke(edge, MathHelper.PiOver2, bounds.Height, 4, ink);
            Stroke(edge, MathHelper.PiOver2, bounds.Height, 2, ice * (warning ? 0.72f : 0.96f));
        }

        if (warning)
        {
            float charge = Age / (float)Warning;
            float pinch = MathHelper.SmoothStep(0, 1, (Age - (Warning - 12)) / 12f);
            float width = 4.5f - 2.5f * pinch;
            Stroke(top, MathHelper.PiOver2, bounds.Height, width + 4, ink);
            Stroke(top, MathHelper.PiOver2, bounds.Height, width, new Color(255, 198, 82, 0) * (0.62f + 0.38f * charge));
            if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D rain))
                DrawRain(rain, top, radius, bounds.Height, seed, charge);
            return false;
        }

        // The entire column is live on the first tick. Only the extra glint travels downward.
        int flash = Age - Warning - 1;
        float phase = seed + flash / 3 * 1.73f;
        Vector2 last = top;
        const int segments = 60;
        for (int i = 1; i <= segments; i++)
        {
            float offset = i == 1 || i >= segments - 1 ? 0 :
                5 * MathF.Sin(i * 2.31f + phase) + 3 * MathF.Sin(i * 1.17f - phase);
            Vector2 next = top + new Vector2(offset, i * bounds.Height / (float)segments);
            Vector2 delta = next - last;
            float angle = delta.ToRotation();
            float length = delta.Length() + (i == segments ? 0 : 1);
            float glint = MathF.Max(0, 1 - MathF.Abs(i - (flash + 1) * 5) / 9);
            Stroke(last, angle, length, 20, new Color(10, 65, 102, 174));
            Stroke(last, angle, length, 11 + 4 * glint, new Color(35, 171, 208, 0) * (0.65f + 0.35f * glint));
            Stroke(last, angle, length, 4 + 3 * glint, new Color(200, 243, 255, 0) * (0.82f + 0.18f * glint));
            last = next;
        }
        return false;
    }

    private void DrawRain(Texture2D rain, Vector2 top, float radius, int height, float seed, float charge)
    {
        // The bright end is on the right of the texture. Turn it upward, inside the fixed edges.
        for (int i = 0; i < 32; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            float drift = MathF.Sin(seed + i * 4.6f);
            float length = 84 + 32 * drift;
            float rise = Age * (5 + 1.5f * drift + 6 * charge);
            float y = (i * height / 32f + seed + height - rise) % height;
            float fade = Math.Clamp(MathF.Min(y, height - y) / length * 2 - 1, 0, 1);
            if (fade <= 0)
                continue;
            float x = MathHelper.Lerp(radius - 7 + 1.6f * drift, 3, charge * charge);
            Vector2 center = top + new Vector2(side * x, y);
            Main.EntitySpriteDraw(rain, center, null, new Color(110, 218, 255, 0) * (0.76f * fade),
                -MathHelper.PiOver2, rain.Size() / 2, new Vector2(length, 8 - 4 * charge) / rain.Size(), SpriteEffects.None);
        }
    }

    private static void DrawMist(Texture2D mist, Vector2 top, float radius, int height, float seed, int elapsed)
    {
        float fade = 1 - (elapsed - 1f) / (Lifetime - End);
        for (int i = 0; i < 18; i++)
        {
            float wave = MathF.Sin(i * 4.1f + seed);
            float x = 4 * MathF.Sin(i * 1.7f + seed + elapsed * 0.13f);
            float y = (i + 0.5f) * height / 18 + 14 * wave - elapsed;
            Vector2 size = new(2 * (radius - 5) - elapsed, 58 + 20 * wave);
            Main.EntitySpriteDraw(mist, top + new Vector2(x, y), null,
                new Color(78, 154, 183, 130) * (fade * 0.48f), 0, mist.Size() / 2, size / mist.Size(), SpriteEffects.None);
        }
    }
}
