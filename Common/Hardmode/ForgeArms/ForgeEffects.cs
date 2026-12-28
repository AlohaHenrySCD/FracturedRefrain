using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class HeatSoak : ModBuff
{
    public override string Texture => "Terraria/Images/Buff_" + BuffID.OnFire;
    public override string LocalizationCategory => "ForgeArms.Buffs";
    public override void SetStaticDefaults() => Main.debuff[Type] = true;
}

public sealed class HeatDamage : GlobalNPC
{
    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if ((projectile.ModProjectile is BellowsFlame or MagmaVent or
            SlagRound or MoltenIron or ForgeBurst or ForgeWave or Wardrobe.DemonFlare ||
            projectile.type is ProjectileID.Flames or ProjectileID.FlamesTrap or ProjectileID.Fireball or
                ProjectileID.FlamingArrow or ProjectileID.Flamelash) && npc.HasBuff<HeatSoak>())
            modifiers.FinalDamage *= 1.25f;
    }
}

public sealed class ForgeWave : ForgeShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/ForgeArms/SlagRound";
    private bool Fan => Projectile.ai[0] > 0;
    private bool Drop => Projectile.ai[0] < 0;
    private const int Segments = 12;

    public override void SetDefaults()
    {
        SetShot(DamageClass.Melee, 64, 28, -1);
        Projectile.tileCollide = false;
    }

    public override void AI()
    {
        if (Fan)
        {
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 12);
        }
        else if (Drop)
        {
            Projectile.Resize(16, 16);
            Projectile.tileCollide = true;
            Projectile.velocity.Y += .38f;
        }
    }

    private Vector2 Arc(int index)
    {
        Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float radius = Fan ? 20 + (13 - Projectile.timeLeft) * 16 : 36;
        float angle = (index / 6f - 1) * (Fan ? .62f : 1.2f);
        return Projectile.Center + (forward.RotatedBy(angle) - forward) * radius;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Drop) return null;
        if (!Projectile.WithinRange(targetHitbox.ClosestPointInRect(Projectile.Center), Fan ? 164 : 62))
            return false;
        Vector2 start = Arc(0);
        for (int i = 1; i <= Segments; ++i)
        {
            Vector2 next = Arc(i);
            float distance = 0;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                start, next, Fan ? 24 : 18, ref distance))
                return true;
            start = next;
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 velocity = Projectile.velocity;
        if (Drop)
        {
            var iron = TextureAssets.Projectile[Type].Value;
            WeaponLight.Streak(Projectile.Center - velocity * 3, Projectile.Center, 17, ForgeColors.Iron, .7f);
            Main.EntitySpriteDraw(iron, Projectile.Center - Main.screenPosition, null, Color.White,
                velocity.ToRotation(), iron.Size() * .5f, .9f, 0);
            WeaponLight.Glow(Projectile.Center, 26, ForgeColors.Gold, .55f);
            return false;
        }

        float fade = Math.Clamp(Projectile.timeLeft / 4f, .25f, 1);
        Vector2 start = Arc(0);
        for (int i = 1; i <= Segments; i++)
        {
            Vector2 next = Arc(i);
            float strength = fade * (1 - Math.Abs(i - 6.5f) * .09f);
            WeaponLight.Beam(start, next, Fan ? 29 : 21, ForgeColors.Iron, strength);
            WeaponLight.Streak(start - velocity * (1.3f + i % 3 * .7f), next, 13,
                i % 3 == 0 ? ForgeColors.Air : ForgeColors.Gold, strength * .72f);
            start = next;
        }
        WeaponLight.Star(Projectile.Center, 35, ForgeColors.Gold, fade * .56f, velocity.ToRotation());
        return false;
    }
}

public sealed class ForgeBurst : ForgeShot
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.Bullet;

    internal static void Spawn(Projectile parent, Vector2 center, bool trail = false) =>
        Projectile.NewProjectile(parent.GetSource_FromThis(), center, Vector2.Zero, ModContent.ProjectileType<ForgeBurst>(),
            System.Math.Max(1, parent.damage / 3), 1, parent.owner, trail ? 1 : 0,
            parent.ModProjectile is MoltenIron ? 1 : parent.ModProjectile is SlagRound ? 2 : 0);

    public override void SetDefaults()
    {
        SetShot(DamageClass.Generic, 84, 60, -1);
        Projectile.tileCollide = false;
        Projectile.localNPCHitCooldown = 20;
    }

    public override void AI()
    {
        if (Projectile.ai[0] == 0)
            Projectile.timeLeft = System.Math.Min(Projectile.timeLeft, 8);
        else
            Projectile.Resize(48, 18);
        Projectile.DamageType = Projectile.ai[1] switch
        {
            1 => DamageClass.Summon,
            2 => DamageClass.Ranged,
            _ => DamageClass.Generic
        };
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => target.AddBuff(BuffID.OnFire3, 180);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.ai[0] > 0)
            WeaponLight.Glow(Projectile.Center, 36, ForgeColors.Iron, Projectile.timeLeft / 80f);
        else
        {
            WeaponLight.Ring(Projectile.Center, 46 - Projectile.timeLeft * 4, ForgeColors.Gold, .65f, 1);
            WeaponLight.Star(Projectile.Center, 32, ForgeColors.Iron, .8f, Projectile.timeLeft * .2f);
        }
        return false;
    }
}
