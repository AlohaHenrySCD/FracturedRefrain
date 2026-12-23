using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

/// <summary>
/// Wall-piercing magic Kalton companion summoned by <see cref="StarryEncoreValise"/>.
/// Does not consume minion slots, hits 15 times per second via local i-frames with true-damage splash,
/// triggers a 6-hit <see cref="PlayerStarryBlast"/> every 12 hits, and absorbs 70% damage during Grand Encore.
/// ai[0] = cumulative hit count (0..12)
/// ai[1] = remaining durability (max 1000f)
/// ai[2] = high-speed spin visual timer
/// </summary>
public class PlayerKalton : ModProjectile
{
    public const float MaxDurability = 1000f;
    private const int WaltzTriggerHits = 12;
    protected virtual float DetectRange => 1600f;
    protected virtual StarryEncorePlayer State(Player owner) => owner.GetModPlayer<StarryEncorePlayer>();

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 4;
        ProjectileID.Sets.TrailCacheLength[Type] = 6;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 32;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.minion = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4;
        Projectile.timeLeft = 1800;
        Projectile.netImportant = true;
    }

    public override void ModifyDamageHitbox(ref Rectangle hitbox)
    {
        const int halfSize = 54; // 108x108 splash scratch area around Kalton
        hitbox = new Rectangle((int)Projectile.Center.X - halfSize, (int)Projectile.Center.Y - halfSize, halfSize * 2, halfSize * 2);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 99999;
        modifiers.DefenseEffectiveness *= 0f;

        if ((uint)Projectile.owner < Main.maxPlayers)
        {
            StarryEncorePlayer state = State(Main.player[Projectile.owner]);
            if (state.HasActiveDomain())
                modifiers.SourceDamage *= state.EncoreMultiplier;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.myPlayer != Projectile.owner)
        {
            return;
        }

        Projectile.ai[0]++;
        if (Projectile.ai[0] >= WaltzTriggerHits)
        {
            Projectile.ai[0] = 0f;
            Projectile.ai[2] = 24f;
            StarryEncorePlayer state = State(Main.player[Projectile.owner]);
            float encoreMult = state.HasActiveDomain() ? state.EncoreMultiplier : 1f;
            int blastDamage = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.35f * encoreMult));
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                Vector2.Zero,
                state.BlastType,
                blastDamage,
                6.5f,
                Projectile.owner,
                ai0: PlayerStarryBlast.DefaultRadius);
            Projectile.netUpdate = true;
        }
    }

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.Kill();
            }

            return;
        }

        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            if (Main.myPlayer == Projectile.owner)
            {
                Projectile.Kill();
            }

            return;
        }

        StarryEncorePlayer modPlayer = State(owner);
        bool encore = modPlayer.HasActiveDomain();
        bool holdingValise = owner.HeldItem is not null
            && !owner.HeldItem.IsAir
            && owner.HeldItem.type == modPlayer.ValiseType;

        if (encore || holdingValise)
        {
            if (Projectile.timeLeft < 1800)
            {
                Projectile.timeLeft = 1800;
            }
        }
        else if (Main.myPlayer == Projectile.owner && modPlayer.KaltonSustainTimer <= 0)
        {
            Projectile.Kill();
            return;
        }

        Projectile.scale = encore ? 1.12f : 1.0f;

        bool spinning = Projectile.ai[2] > 0f;
        if (spinning)
        {
            Projectile.ai[2]--;
            Projectile.rotation += 0.48f;
        }

        NPC target = FindBestTarget(owner.Center);
        if (target is not null)
        {
            float phase = (float)Main.GameUpdateCount * 0.14f + Projectile.identity * 1.37f;
            Vector2 weaveOffset = new Vector2(MathF.Cos(phase), MathF.Sin(phase * 1.3f)) * 28f;
            Vector2 desiredPos = target.Center + weaveOffset;
            float dashSpeed = encore ? 24f : 20f;
            Vector2 desiredVel = (desiredPos - Projectile.Center).SafeNormalize(Vector2.Zero) * dashSpeed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVel, 0.22f);
        }
        else
        {
            float angle = (float)Main.GameUpdateCount * 0.055f + Projectile.identity * 1.25f;
            float orbitRadius = 74f + MathF.Sin(angle * 0.7f + Projectile.identity) * 28f;
            float hopY = -MathF.Abs(MathF.Sin(angle * 2.2f)) * 18f;
            Vector2 patrolPos = owner.Center + new Vector2(
                MathF.Cos(angle) * orbitRadius,
                MathF.Sin(angle) * orbitRadius * 0.55f + hopY - 14f);

            Vector2 toPatrol = patrolPos - Projectile.Center;
            float dist = toPatrol.Length();
            if (dist > 480f)
            {
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, toPatrol / dist * 24f, 0.26f);
            }
            else if (dist > 6f)
            {
                float speed = MathHelper.Clamp(dist * 0.14f, 3.0f, 12.5f);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, toPatrol / dist * speed, 0.16f);
            }
            else
            {
                Projectile.velocity *= 0.90f;
            }
        }

        if (MathF.Abs(Projectile.velocity.X) > 0.2f)
        {
            Projectile.spriteDirection = Projectile.velocity.X >= 0f ? -1 : 1;
        }

        if (!spinning)
        {
            float targetTilt = MathHelper.Clamp(Projectile.velocity.X * 0.025f, -0.26f, 0.26f);
            Projectile.rotation = MathHelper.Lerp(Projectile.rotation, targetTilt, 0.18f);
        }

        if (Main.netMode != NetmodeID.Server)
        {
            UpdateClientAnimationAndDust(encore, spinning);
        }
    }

    protected virtual NPC FindBestTarget(Vector2 ownerCenter)
    {
        float maxRangeSq = DetectRange * DetectRange;
        NPC best = null;
        float bestDistSq = maxRangeSq;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy(this))
            {
                continue;
            }

            if (Vector2.DistanceSquared(ownerCenter, npc.Center) > (DetectRange + 400f) * (DetectRange + 400f))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = npc;
            }
        }

        return best;
    }

    private void UpdateClientAnimationAndDust(bool encore, bool spinning)
    {
        Projectile.frameCounter++;
        if (spinning)
        {
            if (Projectile.frame < 2)
            {
                Projectile.frame = 2;
            }

            if (Projectile.frameCounter >= 3)
            {
                Projectile.frameCounter = 0;
                Projectile.frame = Projectile.frame == 2 ? 3 : 2;
            }

            Lighting.AddLight(Projectile.Center, 0.34f, 0.72f, 0.68f);

            int dustType = Main.rand.NextBool() ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Vector2 edgeDir = Main.rand.NextVector2CircularEdge(1f, 1f);
            Dust spinDust = Dust.NewDustPerfect(
                Projectile.Center + edgeDir * 18f,
                dustType,
                edgeDir * Main.rand.NextFloat(1.8f, 3.8f),
                85,
                default,
                Main.rand.NextFloat(0.9f, 1.25f));
            spinDust.noGravity = true;
            return;
        }

        if (Projectile.frame >= 2)
        {
            Projectile.frame = 0;
        }

        if (Projectile.frameCounter >= 6)
        {
            Projectile.frameCounter = 0;
            Projectile.frame = Projectile.frame == 0 ? 1 : 0;
        }

        Lighting.AddLight(Projectile.Center, 0.20f, 0.44f, 0.44f);

        if (Main.rand.NextBool(encore ? 6 : 11))
        {
            int dustType = encore && Main.rand.NextBool(2)
                ? DustID.Enchanted_Gold
                : (Main.rand.NextBool(3) ? DustID.DungeonSpirit : DustID.Cloud);
            Dust dust = Dust.NewDustDirect(
                Projectile.position,
                Projectile.width,
                Projectile.height,
                dustType,
                -Projectile.velocity.X * 0.14f,
                -Projectile.velocity.Y * 0.14f - 0.25f,
                105,
                default,
                Main.rand.NextFloat(0.65f, 0.95f));
            dust.noGravity = true;
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        for (int i = 0; i < 10; i++)
        {
            int dustType = (i % 3) switch
            {
                0 => DustID.DungeonSpirit,
                1 => DustID.Enchanted_Gold,
                _ => DustID.Cloud
            };
            Vector2 vel = Main.rand.NextVector2Circular(2.6f, 2.6f);
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                dustType,
                vel,
                100,
                default,
                Main.rand.NextFloat(0.8f, 1.15f));
            d.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle sourceRect = texture.Frame(1, Main.projFrames[Type], 0, Projectile.frame);
        Vector2 origin = sourceRect.Size() * 0.5f;
        Vector2 drawPos = Projectile.Center - Main.screenPosition;
        SpriteEffects effects = Projectile.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        bool spinning = Projectile.ai[2] > 0f;
        bool encore = (uint)Projectile.owner < Main.maxPlayers
            && State(Main.player[Projectile.owner]).HasActiveDomain();

        Color tealGlow = new Color(62, 218, 206, 0);
        Color goldGlow = new Color(248, 214, 126, 0);

        if (encore || spinning)
        {
            float pulse = 0.92f + 0.08f * MathF.Sin((float)Main.GameUpdateCount * 0.12f + Projectile.identity);
            if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloomTex))
            {
                Main.EntitySpriteDraw(
                    bloomTex,
                    drawPos,
                    null,
                    (spinning ? goldGlow : tealGlow) * (spinning ? 0.40f : 0.26f),
                    0f,
                    bloomTex.Size() * 0.5f,
                    (spinning ? 0.34f : 0.26f) * pulse * Projectile.scale,
                    SpriteEffects.None,
                    0);
            }
        }

        if (spinning)
        {
            DrawSpinVfx(drawPos, texture, sourceRect, origin, effects, tealGlow, goldGlow);
        }

        Color spriteTint = Color.Lerp(Projectile.GetAlpha(lightColor), Color.White, spinning ? 0.65f : 0.40f);
        Main.EntitySpriteDraw(
            texture,
            drawPos,
            sourceRect,
            spriteTint,
            Projectile.rotation,
            origin,
            Projectile.scale,
            effects,
            0);

        return false;
    }

    private void DrawSpinVfx(
        Vector2 center,
        Texture2D texture,
        Rectangle sourceRect,
        Vector2 origin,
        SpriteEffects effects,
        Color tealGlow,
        Color goldGlow)
    {
        float spinT = MathHelper.Clamp(Projectile.ai[2] / 24f, 0f, 1f);
        Vector2 halfSize = Projectile.Size * 0.5f;

        // Soft luminous afterimages
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
            {
                continue;
            }

            float trailAlpha = (1f - i / (float)Projectile.oldPos.Length) * 0.32f * spinT;
            Vector2 trailPos = Projectile.oldPos[i] + halfSize - Main.screenPosition;
            Color afterTint = (i % 2 == 0 ? tealGlow : goldGlow) * trailAlpha;
            Main.EntitySpriteDraw(
                texture,
                trailPos,
                sourceRect,
                afterTint,
                Projectile.oldRot[i],
                origin,
                Projectile.scale,
                effects,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D shockTex))
        {
            float ringScale = (0.36f + 0.08f * MathF.Sin((1f - spinT) * MathHelper.Pi)) * Projectile.scale;
            Main.EntitySpriteDraw(
                shockTex,
                center,
                null,
                tealGlow * (0.62f * spinT),
                Projectile.rotation * 0.5f,
                shockTex.Size() * 0.5f,
                ringScale,
                SpriteEffects.None,
                0);
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D starTex))
        {
            Vector2 starOrigin = starTex.Size() * 0.5f;
            float baseAngle = (float)Main.GameUpdateCount * 0.18f + Projectile.identity;
            for (int i = 0; i < 3; i++)
            {
                float a = baseAngle + MathHelper.TwoPi * i / 3f;
                Vector2 starPos = center + a.ToRotationVector2() * (28f * Projectile.scale);
                Color starColor = i == 0 ? goldGlow : tealGlow;
                Main.EntitySpriteDraw(
                    starTex,
                    starPos,
                    null,
                    starColor * (0.85f * spinT),
                    a,
                    starOrigin,
                    0.11f,
                    SpriteEffects.None,
                    0);
            }
        }
    }
}
