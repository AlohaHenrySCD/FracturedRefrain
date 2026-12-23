using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedStarlightStream : ModProjectile
{
    private const int SteeringTicks = 12;
    private static Asset<Texture2D> moon;
    private int Target => (int)Projectile.ai[1] - 1;
    private NPC originalTarget;

    public override void Load()
    {
        if (Main.netMode != NetmodeID.Server)
            moon = ModContent.Request<Texture2D>("FracturedRefrain/Assets/VFX/vfx_vangogh_moon");
    }

    public override void Unload() => moon = null;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
        Projectile.penetrate = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 120;
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Projectile.owner == Main.myPlayer && (uint)Target < Main.maxNPCs)
            originalTarget = Main.npc[Target];
    }

    public override void AI()
    {
        if ((uint)Target < Main.maxNPCs && Projectile.ai[2] < SteeringTicks)
        {
            NPC npc = Main.npc[Target];
            bool mine = Projectile.owner == Main.myPlayer;
            if (npc.CanBeChasedBy(this) && (!mine || npc == originalTarget))
            {
                float desired = (npc.Center - Projectile.Center).ToRotation();
                float angle = Projectile.velocity.ToRotation().AngleTowards(desired, MathHelper.ToRadians(1f));
                Projectile.velocity = angle.ToRotationVector2() * Projectile.velocity.Length();
            }
            else if (mine)
            {
                Projectile.ai[1] = 0f;
                Projectile.netUpdate = true;
            }

            if (++Projectile.ai[2] == SteeringTicks && mine)
                Projectile.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.2f, 0.35f, 0.4f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        StitchedStardust.Scatter(Projectile, target, hit.SourceDamage, 80, 25);

    public override bool PreDraw(ref Color lightColor)
    {
        bool star = Projectile.ai[0] < 0f;
        float opacity = Projectile.owner == Main.myPlayer ? 1f : 0.4f;
        Color tint = (star ? new Color(255, 213, 111, 0) : new Color(84, 210, 255, 0)) * opacity;
        Vector2 center = Projectile.Center - Main.screenPosition;
        if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak))
        {
            for (int i = 0; i < Projectile.oldPos.Length; i++)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;
                float t = 1f - i / (float)Projectile.oldPos.Length;
                Vector2 pos = Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition;
                Vector2 normal = (Projectile.oldRot[i] + MathHelper.PiOver2).ToRotationVector2();
                pos += normal * (Projectile.ai[0] * MathF.Sin(MathHelper.Pi * t) * 9f);
                Main.EntitySpriteDraw(streak, pos, null, tint * (0.58f * t * t), Projectile.oldRot[i],
                    streak.Size() / 2f, new Vector2(0.3f, 0.22f * t), SpriteEffects.None);
            }
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            Main.EntitySpriteDraw(bloom, center, null, tint * 0.55f, 0f, bloom.Size() / 2f, 0.2f, SpriteEffects.None);

        if (star && ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            Main.EntitySpriteDraw(flare, center, null, tint, Projectile.timeLeft * 0.09f,
                flare.Size() / 2f, 0.18f, SpriteEffects.None);
        if (!star && ModVfxAssets.TryGet(moon, out Texture2D crescent))
            Main.EntitySpriteDraw(crescent, center, null, Color.White * opacity,
                Projectile.rotation, crescent.Size() / 2f, 0.23f, SpriteEffects.None);
        return false;
    }
}
