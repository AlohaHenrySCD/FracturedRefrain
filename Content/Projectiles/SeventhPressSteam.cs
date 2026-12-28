using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Content.Projectiles;

public sealed class SeventhPressSteam : ModProjectile
{
    public override string LocalizationCategory => "SeventhPress.Projectiles";

    private const int Life = 22, Rise = 9, Height = 448;
    private const int Inward = 7, Outward = 4;
    private const float Width = 42f;
    private int Age => (int)Projectile.ai[1];
    private Vector2 Up => Vector2.UnitY * (Projectile.ai[0] < 0 ? -1 : 1);
    private readonly float[] lengths = new float[Inward + Outward + 1];
    private Vector2 Foot(int lane) => Projectile.Center + Vector2.UnitX * (lane * Width * (Projectile.ai[2] < 0 ? -1 : 1));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = Height + 60;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.friendly = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = Life;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanCutTiles() => false;
    public override bool? CanDamage() => Age is > 0 and <= 16 ? null : false;

    public override void AI()
    {
        Projectile.ai[1]++;
        if (Age > Life || (uint)Projectile.owner >= Main.maxPlayers ||
            !Main.player[Projectile.owner].active || Main.player[Projectile.owner].dead)
        {
            Projectile.Kill();
            return;
        }
        // The outer lanes ignite a little later. Keep a single projectile so a large
        // enemy spanning the whole width only takes one steam hit.
        for (int lane = -Inward; lane <= Outward; lane++)
            lengths[lane + Inward] = ClearHeight(lane);

        if (Main.netMode == NetmodeID.Server || Age > 16)
            return;
        int index = Main.rand.Next(lengths.Length);
        if (lengths[index] <= 4)
            return;
        Vector2 smoke = Foot(index - Inward) + Up * (lengths[index] * Main.rand.NextFloat(.64f, 1f));
        Dust puff = Dust.NewDustPerfect(smoke, DustID.Smoke,
            Up * Main.rand.NextFloat(1, 3) + Vector2.UnitX * Main.rand.NextFloat(-1.6f, 1.6f),
            125, new Color(160, 194, 201), Main.rand.NextFloat(.9f, 1.65f));
        puff.noGravity = true;
    }

    private float ClearHeight(int lane)
    {
        Vector2 p = Foot(lane);
        int elapsed = Age - (Math.Abs(lane) + 1) / 2;
        if (elapsed <= 0 || !SeventhPressSwing.ClearPath(Projectile.Center, p))
            return 0;
        float high = Height * Math.Min(1, elapsed / (float)Rise);
        if (SeventhPressSwing.ClearPath(p, p + Up * high))
            return high;
        float low = 0;
        for (int i = 0; i < 9; i++)
        {
            float mid = (low + high) * .5f;
            if (SeventhPressSwing.ClearPath(p, p + Up * mid))
                low = mid;
            else
                high = mid;
        }
        return low;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int lane = -Inward; lane <= Outward; lane++)
        {
            float length = lengths[lane + Inward];
            if (length <= 4)
                continue;
            Vector2 p = Foot(lane);
            Vector2 min = new(p.X - Width / 2, Math.Min(p.Y, p.Y + Up.Y * length));
            Vector2 max = min + new Vector2(Width, length);
            if (targetHitbox.Right <= min.X || targetHitbox.Left >= max.X ||
                targetHitbox.Bottom <= min.Y || targetHitbox.Top >= max.Y)
                continue;
            Vector2 contact = Vector2.Clamp(p, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            if (SeventhPressSwing.ClearPath(p, contact))
                return true;
        }
        return false;
    }

    public override bool? CanHitNPC(NPC target) => SeventhPressSwing.Unspent(Projectile, target);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        SeventhPressSwing.Spend(Projectile, target);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        float fade = Math.Clamp((Life - Age) / 8f, 0, 1);
        Color mist = new(118, 177, 209), pearl = new(192, 224, 233);
        Color hot = new(255, 159, 67);
        var puff = TextureAssets.Projectile[Type].Value;
        Rectangle plume = new(0, 0, puff.Width, puff.Height * 3 / 5);
        for (int lane = -Inward; lane <= Outward; lane++)
        {
            float length = lengths[lane + Inward];
            if (length <= 4)
                continue;
            bool center = lane == 0;
            bool edge = lane is -Inward or Outward;
            // Keep bends and pressure pulses coherent across frames. Only the impact
            // vent sustains a solid core all the way through the mist.
            float phase = lane * 2.39f + lane * lane * .23f;
            float surge = .5f + .5f * MathF.Sin(phase + .23f * Age);
            float pressure = center ? 1 : .23f + .41f * surge + (edge ? .13f : 0);
            float sway = center ? 0 : 10 * MathF.Sin(phase);
            Vector2 foot = Foot(lane) + Vector2.UnitX * sway;
            Glow(foot, 35 + pressure * 55, Color.OrangeRed, (.14f + .42f * pressure) * fade);
            int steps = Math.Clamp((int)MathF.Ceiling(length / (25 + 7 * surge)), 2, center ? 17 : 15);
            Vector2 last = foot;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float wave = MathF.Sin(14 * t - .53f * Age + phase);
                float drift = MathF.Sin(6 * t - .29f * Age + lane * 1.45f);
                float bend = center ? wave * 4 + drift * 5 : wave * 7 + drift * 13;
                float x = MathHelper.Lerp(sway, bend, Math.Min(1, 3 * t));
                Vector2 next = Foot(lane) + Up * (t * length) + Vector2.UnitX * x;
                float pulse = Math.Clamp(.38f + .54f * wave + .37f * drift, 0, 1);
                float density = fade * (1 - .62f * t * t * t) * pressure;
                float cool = Math.Min(1, t * (6 - 3 * pressure));
                Color tint = Color.Lerp(hot, center ? pearl : mist, cool);
                Color fog = Color.Lerp(Color.OrangeRed, mist, cool);
                float coreWidth = (center ? 9 + 4 * pulse : 2 + 5 * pulse) * (1 - .62f * t);
                SeventhPressSwing.Ribbon(last, next, coreWidth, tint,
                    density * (center ? .66f + .24f * pulse : .05f + .75f * pulse),
                    Width * (.64f + .64f * pulse + .35f * t), fog, density * (.17f + .11f * pulse));
                if (wave > .48f || i == steps)
                    Glow(next, 38 + 55 * t + 16 * drift, mist, density * (.19f + .16f * pulse));
                last = next;
            }
            // The fading mist marks the full reach even where the cooler vapor
            // condenses well below the front. Avoid a repeated row of cloud caps.
            if (center || surge > .44f)
            {
                float height = center ? .97f : .68f + .28f * (.5f + .5f * MathF.Sin(phase * 1.8f - Age * .17f));
                float size = Math.Min(1, length / 84f) * (center ? .69f : .15f + .31f * surge);
                Vector2 cloud = last - Up * (length * (1 - height));
                SpriteEffects flip = Up.Y > 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
                if (sway < 0)
                    flip |= SpriteEffects.FlipHorizontally;
                Main.EntitySpriteDraw(puff, cloud - Main.screenPosition, plume,
                    pearl * (.32f * fade * pressure), .44f * MathF.Sin(Age * .22f + phase), plume.Size() / 2,
                    size, flip);
            }
        }
        return false;
    }
}
