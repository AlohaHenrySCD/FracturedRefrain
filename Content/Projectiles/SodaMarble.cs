using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Renderers;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class SodaMarble : ModProjectile
{
    private static ParticlePool<FadingParticle> ripples;
    private float reflectedTravel;

    public override void Unload() => ripples = null;

    private int Wave => (int)Projectile.ai[0];
    private bool Bounced => Projectile.ai[1] == 1f;
    private MarbleSodaPlayer Shooter => Main.player[Projectile.owner].GetModPlayer<MarbleSodaPlayer>();

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.friendly = Projectile.tileCollide = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 52;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough,
        ref Vector2 hitboxCenterFrac)
    {
        fallThrough = true;
        return true;
    }

    public override void AI()
    {
        if (Wave != 0)
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 12);
        // Never project a reflected trail back through the wall, including a late ai[1] sync.
        if (Main.netMode != NetmodeID.Server && Bounced && reflectedTravel < 28f)
            reflectedTravel = Math.Min(28f, reflectedTravel + Projectile.velocity.Length());
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Wave != 0 || Bounced)
            return true;

        bool x = oldVelocity.X != Projectile.velocity.X;
        bool y = oldVelocity.Y != Projectile.velocity.Y;
        if (!x && !y)
            return true;
        Projectile.velocity = new Vector2(x ? -oldVelocity.X : oldVelocity.X, y ? -oldVelocity.Y : oldVelocity.Y);
        Projectile.ai[1] = 1f;
        Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item37, Projectile.Center);
            Ripple(reflection: true);
            for (int i = -2; i <= 2; i++)
                Dust.NewDustPerfect(Projectile.Center, DustID.Water,
                    Projectile.velocity.RotatedBy(i * .38f) * .22f).noGravity = true;
        }
        return false;
    }

    private static int Pool(NPC target) => (uint)target.realLife < Main.maxNPCs ? target.realLife : target.whoAmI;

    public override bool? CanHitNPC(NPC target) =>
        Wave != 0 && !Shooter.CanHit(Wave, Pool(target)) ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Wave != 0)
            Shooter.RecordHit(Wave, Pool(target));
        if (Main.netMode != NetmodeID.Server)
            Ripple(reflection: false);
    }

    // A hit consumes the marble. Let the native renderer finish one small ring after it vanishes.
    private void Ripple(bool reflection)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D ring))
            return;

        ripples ??= new ParticlePool<FadingParticle>(12, () => new FadingParticle());
        FadingParticle bubble = ripples.RequestParticle();
        bubble.SetBasicInfo(ModVfxAssets.ShockwaveRing, null, Vector2.Zero, Projectile.Center);
        bubble.SetTypeInfo(reflection ? 10f : 7f);
        bubble.FadeInNormalizedTime = 0.1f;
        bubble.FadeOutNormalizedTime = 0.2f;
        bubble.ColorTint = reflection ? new Color(255, 210, 111, 190) : new Color(107, 217, 248, 170);
        bubble.Scale = new Vector2(9f / ring.Width);
        bubble.ScaleVelocity = new Vector2((Wave == 0 ? 2.6f : 1.6f) / ring.Width);
        Main.ParticleSystem_World_BehindPlayers.Add(bubble);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        lightColor = Color.Lerp(lightColor, Color.White, 0.6f);
        float length = Bounced ? reflectedTravel : Wave == 0 ? 28f : 16f;
        if (length > 0 && ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D trail))
        {
            Color tint = Bounced ? new Color(254, 187, 75, 142) : new Color(98, 196, 250, 154);
            Vector2 size = new(length / trail.Width, 12f / trail.Height);
            Main.EntitySpriteDraw(trail, Projectile.Center - Main.screenPosition, null, tint,
                Projectile.velocity.ToRotation(), trail.Size() * new Vector2(0.93f, 0.5f), size, SpriteEffects.None);
        }
        return true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Wave != 0)
            modifiers.SourceDamage *= 0.76f;
        else if (Bounced)
            modifiers.SourceDamage *= 1.4f;
    }
}
