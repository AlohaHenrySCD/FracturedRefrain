using System;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class RehearsalBall : ModProjectile
{
    private const int LockTicks = 18;
    internal bool Live => Projectile.active && Projectile.ModProjectile == this;
    internal bool Locked => Projectile.ai[0] < LockTicks;
    internal bool Overdue => Projectile.ai[0] >= Math.Abs(Projectile.ai[1]) + 7;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.aiStyle = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.netImportant = true;
        Projectile.timeLeft = RehearsalRules.Duration + 60;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;

    internal void Toss(Vector2 aim, int remaining, bool caught)
    {
        Vector2 delta = aim - Projectile.Center;
        int ticks = Math.Clamp((int)(delta.Length() / 7), 76, 125);
        Projectile.velocity = new(delta.X / ticks, RehearsalRules.VerticalSpeed(delta.Y, ticks));
        Projectile.ai[0] = 0;
        Projectile.ai[1] = caught ? -ticks : ticks;
        Projectile.ai[2] = remaining;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server && Projectile.owner != Main.maxPlayers)
        {
            Projectile.Kill();
            return;
        }
        Projectile.velocity.Y += RehearsalRules.Gravity;
        Projectile.rotation += Projectile.velocity.X * 0.045f + 0.025f;
        if (Main.netMode != NetmodeID.Server)
        {
            if (Projectile.ai[0] <= 1 && Projectile.ai[1] < 0 && Projectile.localAI[0] == 0)
            {
                Projectile.localAI[0] = 1;
                SoundEngine.PlaySound(SoundID.Item35 with { Volume = 0.55f }, Projectile.Center);
                for (int i = 0; i < 8; i++)
                    Dust.NewDustPerfect(Projectile.Center, (i & 1) == 0 ? DustID.Confetti_Yellow : DustID.Confetti_Blue,
                        Vector2.UnitY.RotatedBy(i * MathHelper.PiOver4) * 2f);
            }
            if (Projectile.ai[0] > 1)
                Projectile.localAI[0] = 0;
            if (Projectile.ai[2] is > 0 and <= RehearsalRules.Confetti && Projectile.ai[2] % 5 == 0)
                Dust.NewDustDirect(Projectile.position, 24, 24,
                    Main.rand.NextBool() ? DustID.Confetti_Blue : DustID.Confetti_Yellow, 0, -1);
        }
        Projectile.ai[0]++;
        Projectile.ai[2]--;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
            return true;

        Vector2 center = Projectile.Center - Main.screenPosition;
        Vector2 origin = star.Size() / 2;
        float age = Projectile.ai[0];
        // Undo the discrete gravity steps of this toss only. Never draw a straight
        // bridge across a catch or a network correction to a different arc.
        for (int lag = 3; lag <= 9 && lag <= age; lag += 3)
        {
            Vector2 past = center - Projectile.velocity * lag;
            past.Y += RehearsalRules.Gravity * lag * (lag - 1) / 2;
            Color color = lag == 6 ? new Color(255, 113, 151, 0) : new Color(85, 242, 224, 0);
            Main.EntitySpriteDraw(star, past, null, color * (1f - lag / 12f), Projectile.rotation,
                origin, (23f - lag) / star.Width, SpriteEffects.None);
        }

        if (!Locked)
        {
            float flash = MathHelper.Clamp(1f - (age - LockTicks) / 10f, 0f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 rim = center + new Vector2(side * (17f + 4f * flash), 0);
                Main.EntitySpriteDraw(star, rim, null, new Color(255, 221, 129, 0), 0f,
                    origin, (21f + 14f * flash) / star.Width, SpriteEffects.None);
            }
        }
        return true;
    }

    public override Color? GetAlpha(Color lightColor) =>
        Color.Lerp(lightColor, Color.White, 0.72f) * (Locked ? 0.72f : 1f);
}
