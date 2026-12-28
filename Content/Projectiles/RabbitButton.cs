using System;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class RabbitButton : ModProjectile
{
    private const float Gravity = .26f;
    internal const int Lifetime = 112;

    // Gravity runs before movement. Sample the original y(t) = vy*t + g*t*(t+1)/2
    // at t = age * pace, including the half-step correction at launch.
    internal static Vector2 Launch(Vector2 velocity) =>
        velocity * BossPace.Speed + Vector2.UnitY * (Gravity * .5f * BossPace.Speed * (1 - BossPace.Speed));

    private const int ArmTime = 10, FadeTime = 8;
    private int Bounces => (int)Projectile.ai[2] / 128;
    private int Age => (int)Projectile.ai[2] % 128;
    private bool Armed => Age >= ArmTime && Age < Lifetime - FadeTime;

    // Client-only history. Do not derive a tail through the floor from the outgoing velocity.
    private Vector2 tail, impact;
    private int bounceAge = -1;

    public override string LocalizationCategory => "ClockworkRabbit.Projectiles";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.hostile = Projectile.netImportant = Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = Lifetime;
        Projectile.aiStyle = -1;
    }

    private bool ValidOwner()
    {
        int index = (int)Projectile.ai[0];
        return (uint)index < Main.maxNPCs && Main.npc[index] is { active: true, ModNPC: ClockworkRabbitBoss boss } npc &&
            npc.ai[3] == Projectile.ai[1] && boss.Fighting;
    }

    public override bool? CanDamage() => Armed && ValidOwner() ? null : false;

    public override void AI()
    {
        if (!ValidOwner())
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Projectile.Kill();
            return;
        }
        Projectile.ai[2]++;
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, Math.Max(1, Lifetime + 1 - Age));
        Projectile.velocity.Y += Gravity * BossPace.Speed * BossPace.Speed;
        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.rotation += 0.15f + Projectile.velocity.X * 0.02f;
            Projectile.Opacity = MathHelper.Clamp((Lifetime - Age) / (float)FadeTime, 0, 1);
            if (!Armed || Age == ArmTime || Vector2.DistanceSquared(tail, Projectile.Center) > 48 * 48)
                tail = Projectile.Center;
            else
                tail = Vector2.Lerp(tail, Projectile.Center, 0.32f);
            if (Armed)
                Lighting.AddLight(Projectile.Center, 0.6f, 0.19f, 0.05f);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Bounces >= 2 || oldVelocity.X != Projectile.velocity.X ||
            oldVelocity.Y <= 0 || oldVelocity.Y == Projectile.velocity.Y)
            return true;

        if (Main.netMode != NetmodeID.Server)
        {
            bounceAge = Age;
            tail = Projectile.Center + Projectile.velocity;
            impact = tail + Vector2.UnitY * (Projectile.height * 0.5f);
        }
        Projectile.ai[2] += 128;
        Projectile.velocity.Y = -Math.Min(5.5f * BossPace.Speed, oldVelocity.Y * 0.72f);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.4f, Pitch = 0.3f }, Projectile.Center);
        return false;
    }

    public override Color? GetAlpha(Color lightColor)
    {
        if (!ValidOwner())
            return Color.Transparent;
        if (Armed)
            return Color.White * Projectile.Opacity;
        Color tint = new Color(150, 145, 164) * 0.6f;
        if (Age < ArmTime)
            tint = Color.Lerp(tint, Color.White, 0.65f * Age / ArmTime);
        return tint * Projectile.Opacity;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !ValidOwner())
            return false;
        if (!Armed)
            return true;

        Vector2 thread = Projectile.Center - tail;
        float length = thread.Length();
        const float rim = 8f;
        if (length > rim && ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak))
        {
            Color hot = Bounces > 0 ? new Color(255, 188, 60, 0) : new Color(255, 92, 35, 0);
            Vector2 start = Projectile.Center - thread * (rim / length) - Main.screenPosition;
            Main.EntitySpriteDraw(streak, start, null, hot * 0.78f, thread.ToRotation(),
                new Vector2(streak.Width, streak.Height / 2f),
                new Vector2(Math.Min(length - rim, 24f) / streak.Width, 15f / streak.Height), SpriteEffects.None);
        }
        int since = Age - bounceAge;
        if (bounceAge >= 0 && since is >= 0 and < 7 &&
            ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
        {
            float fade = 1f - since / 7f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 offset = new(side * (6 + since * 2), -2 - since);
                Main.EntitySpriteDraw(star, impact - Main.screenPosition + offset, null,
                    new Color(255, 201, 92, 0) * fade, side * 0.4f, star.Size() / 2,
                    27f * fade / star.Width, SpriteEffects.None);
            }
        }
        return true;
    }
}
