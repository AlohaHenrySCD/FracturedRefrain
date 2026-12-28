using FracturedRefrain.Content.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FerSparkleTrick : ModProjectile
{
    private const float EncoreSplashRadius = 115f;
    private const float KaltonDetonateRadius = 32f;

    // ai[0] >= 1f marks Grand Encore empowered sparkle shot
    // ai[1] = owner Fer NPC.whoAmI + 1
    private bool IsEncoreShot => Projectile.ai[0] >= 1f;
    private int OwnerFerWhoAmI => (int)Projectile.ai[1] - 1;

    private bool OwnerDefending => (uint)OwnerFerWhoAmI < Main.maxNPCs &&
        Main.npc[OwnerFerWhoAmI] is { active: true, IsShimmerVariant: false, ModNPC: Fer { Defending: true, IsRetreating: false } };

    private int lastSplashTick = -99;
    private int detonatedKaltonCount;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.npcProj = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
    }

    public override bool? CanHitNPC(NPC target)
    {
        return OwnerDefending && FerKalton.IsValidNonBossTarget(target) ? null : false;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !OwnerDefending)
        {
            Projectile.ai[0] = 0f; // Retiring a volley must not trigger its splash.
            Projectile.Kill();
            return;
        }
        bool encore = IsEncoreShot;
        Projectile.scale = encore ? 1.28f : 1f;

        Projectile.velocity.Y += encore ? 0.045f : 0.08f;
        if (Projectile.velocity.Y > 12f)
        {
            Projectile.velocity.Y = 12f;
        }

        Projectile.rotation += (encore ? 0.30f : 0.22f) * Projectile.direction;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            TryDetonateNearbyKalton();
        }

        if (Main.netMode != NetmodeID.Server)
        {
            if (encore)
            {
                Lighting.AddLight(Projectile.Center, 0.38f, 0.78f, 0.72f);
                SpawnTrailDust(2, 1.0f, 1.35f);
            }
            else
            {
                Lighting.AddLight(Projectile.Center, 0.16f, 0.52f, 0.50f);
                if (Main.rand.NextBool(2))
                {
                    SpawnTrailDust(1, 0.75f, 1.05f);
                }
            }
        }
    }

    private void SpawnTrailDust(int count, float minScale, float maxScale)
    {
        for (int i = 0; i < count; i++)
        {
            int dustType = Main.rand.NextBool(3) ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
            Dust dust = Dust.NewDustDirect(
                Projectile.position,
                Projectile.width,
                Projectile.height,
                dustType,
                -Projectile.velocity.X * 0.2f,
                -Projectile.velocity.Y * 0.2f,
                90,
                default,
                Main.rand.NextFloat(minScale, maxScale));
            dust.noGravity = true;
        }
    }

    private void TryDetonateNearbyKalton()
    {
        int ownerFer = OwnerFerWhoAmI;
        int kaltonType = ModContent.ProjectileType<FerKalton>();
        float radiusSq = KaltonDetonateRadius * KaltonDetonateRadius;

        foreach (Projectile other in Main.ActiveProjectiles)
        {
            if (other.type != kaltonType || other.ModProjectile is not FerKalton kalton || kalton.IsDetonating)
            {
                continue;
            }

            if (ownerFer >= 0 && kalton.OwnerFerWhoAmI != ownerFer)
            {
                continue;
            }

            if (Vector2.DistanceSquared(Projectile.Center, other.Center) > radiusSq)
            {
                continue;
            }

            kalton.TriggerWaltzDetonation(byFer: true);
            detonatedKaltonCount++;

            // Keep 1 pierce so chained detonations feel crisp while preventing infinite multi-pops.
            if (detonatedKaltonCount >= 2)
            {
                Projectile.Kill();
            }
            else if (Projectile.penetrate > 1)
            {
                Projectile.penetrate--;
                Projectile.netUpdate = true;
            }
            else
            {
                Projectile.Kill();
            }

            break;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsEncoreShot && Main.netMode != NetmodeID.MultiplayerClient)
        {
            TriggerEncoreSplash(excludeNpcWhoAmI: target.whoAmI);
        }
    }

    private void TriggerEncoreSplash(int excludeNpcWhoAmI)
    {
        if (!OwnerDefending)
            return;
        int currentTick = (int)Main.GameUpdateCount;
        if (currentTick - lastSplashTick <= 2)
        {
            return;
        }

        lastSplashTick = currentTick;
        int splashDamage = (int)(Projectile.damage * 0.70f);
        if (splashDamage <= 0)
        {
            return;
        }

        float radiusSq = EncoreSplashRadius * EncoreSplashRadius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == excludeNpcWhoAmI || !FerKalton.IsValidNonBossTarget(npc))
            {
                continue;
            }

            if (Vector2.DistanceSquared(Projectile.Center, npc.Center) > radiusSq)
            {
                continue;
            }

            int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
            npc.SimpleStrikeNPC(splashDamage, hitDir, crit: false, knockBack: 4.5f, noPlayerInteraction: true);
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.penetrate--;
        if (Projectile.penetrate <= 0)
        {
            Projectile.Kill();
            return false;
        }

        if (Projectile.velocity.X != oldVelocity.X)
        {
            Projectile.velocity.X = -oldVelocity.X * 0.65f;
        }

        if (Projectile.velocity.Y != oldVelocity.Y)
        {
            Projectile.velocity.Y = -oldVelocity.Y * 0.65f;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.45f }, Projectile.Center);
        }

        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (IsEncoreShot && Main.netMode != NetmodeID.MultiplayerClient)
        {
            TriggerEncoreSplash(excludeNpcWhoAmI: -1);
        }

        if (Main.netMode == NetmodeID.Server)
        {
            return;
        }

        int burstCount = IsEncoreShot ? 16 : 8;
        float maxSpeed = IsEncoreShot ? 4.4f : 2.8f;
        for (int i = 0; i < burstCount; i++)
        {
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Vector2 speed = Main.rand.NextVector2Circular(maxSpeed, maxSpeed);
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                dustType,
                speed,
                75,
                default,
                Main.rand.NextFloat(IsEncoreShot ? 1.0f : 0.85f, IsEncoreShot ? 1.38f : 1.2f));
            dust.noGravity = true;
        }

        SoundEngine.PlaySound(
            SoundID.Item25 with { Volume = IsEncoreShot ? 0.58f : 0.45f, Pitch = IsEncoreShot ? 0.3f : 0.2f },
            Projectile.Center);
    }
}
