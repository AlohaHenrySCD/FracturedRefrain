using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class OverclockedObsidianChandelier : ObsidianChandelier
{
    protected override int StockType => ModContent.ItemType<ObsidianChandelier>();
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 82;
        Item.rare = ItemRarityID.Lime;
    }
}

public class ObsidianChandelier : ForgeWeapon
{
    public override int Index => 3;
    public override bool AltFunctionUse(Player player) => false;

    public override void SetDefaults()
    {
        Configure(DamageClass.Summon, 44, 30, ModContent.ProjectileType<HangingCrucible>(), 0);
        Item.sentry = true;
        Item.mana = 10;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.autoReuse = false;
        Item.UseSound = SoundID.Item83;
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 point = Main.MouseWorld;
        player.LimitPointToPlayerReachableArea(ref point);
        if (Collision.SolidCollision(point - new Vector2(16), 32, 32))
            return;
        Projectile.NewProjectile(source, point, Vector2.Zero, type, damage, knockback, player.whoAmI, Refit + (Overclocked ? 4 : 0));
        player.UpdateMaxTurrets();
    }
}

public sealed class HangingCrucible : ForgeShot
{
    private int Part => (int)Projectile.ai[0] % 4;
    private int lastDrip;
    private int sampledTimeLeft = Projectile.SentryLifeTime;

    public override bool? CanDamage() => false;

    public override void SetDefaults()
    {
        SetShot(DamageClass.Summon, 32, Projectile.SentryLifeTime, -1);
        Projectile.sentry = true;
        Projectile.netImportant = true;
        Projectile.tileCollide = false;
    }

    public override void AI()
    {
        if (Projectile.ai[1] > 0)
            Projectile.ai[1]--;
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Projectile.Center, .95f, .47f, .12f);
        if (!Mine || !Main.player[Projectile.owner].active || Main.player[Projectile.owner].dead)
            return;

        if (++Projectile.ai[2] >= (Part == 1 ? 15 : 21))
        {
            Projectile.ai[2] = 0;
            Drip(Vector2.UnitY * (Part == 2 ? 10f : 5f), Part == 1 ? .88f : 1f);
        }

        // Only the lamp's owner may spend its shared cooldown, even for a teammate's flame.
        if (Projectile.ai[1] > 0)
            return;
        foreach (Projectile flame in Main.ActiveProjectiles)
        {
            if (flame.friendly && !flame.hostile && ProjectileID.Sets.IsAWhip[flame.type] &&
                flame.Colliding(flame.Hitbox, Projectile.Hitbox))
            {
                Rain(Vector2.UnitY * 10, 2);
                break;
            }
            if (flame.ModProjectile is not BellowsFlame || !flame.Hitbox.Intersects(Projectile.Hitbox) ||
                !float.IsFinite(flame.velocity.LengthSquared()) ||
                flame.owner >= Main.maxPlayers || !Main.player[flame.owner].active || Main.player[flame.owner].dead)
                continue;

            Vector2 velocity = flame.velocity.SafeNormalize(Vector2.UnitY) * 13f;
            Rain(velocity, flame.ai[1] > 0 ? 4 : Part == 3 ? 3 : 2);
            break;
        }
    }

    internal void Rain(Vector2 velocity, int half)
    {
        if (!Mine || Projectile.ai[1] > 0)
            return;
        Projectile.ai[1] = 120;
        Projectile.netUpdate = true;
        for (int i = -half; i <= half; i++)
            Drip(velocity.RotatedBy(i * .19f), Part == 3 && half == 4 ? 1f : .86f, true);
    }

    private void Drip(Vector2 velocity, float power, bool rain = false) =>
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, velocity,
            ModContent.ProjectileType<MoltenIron>(), (int)(Projectile.damage * power),
            Projectile.knockBack, Projectile.owner, Projectile.ai[0], rain ? 1 : 0);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 center = Projectile.Center;
        float ready = 1f - Projectile.ai[1] / 120f;
        float burst = (120 - Projectile.ai[1]) / 15f;
        WeaponLight.Glow(center, 80, ForgeColors.Iron, .23f);
        if (burst < 1)
            WeaponLight.Ring(center, 28 + burst * 75, ForgeColors.Gold, .6f * (1 - burst), .76f);
        base.PreDraw(ref lightColor);

        // Only the owner advances ai[2]. Between snapshots observers estimate the glow locally.
        int period = Part == 1 ? 15 : 21;
        if (Mine || lastDrip != (int)Projectile.ai[2])
        {
            lastDrip = (int)Projectile.ai[2];
            sampledTimeLeft = Projectile.timeLeft;
        }
        float fill = (lastDrip + sampledTimeLeft - Projectile.timeLeft) % period / (float)period;
        Vector2 lip = center + Vector2.UnitY * 11;
        Vector2 drop = lip + Vector2.UnitY * (8 * fill * fill);
        WeaponLight.Glow(lip, 23 + 17 * fill, ForgeColors.Iron, .25f + fill * .25f);
        WeaponLight.Streak(lip, drop, 11f, ForgeColors.Gold, .62f * fill);
        WeaponLight.Star(drop, 9 + 16 * fill, ForgeColors.Gold, .72f * fill);
        WeaponLight.Star(center - Vector2.UnitY * 6, 18, ForgeColors.Air, ready * ready * .57f);
        return false;
    }
}

public sealed class MoltenIron : ForgeShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.SentryShot[Type] = true;
    public override void SetDefaults() => SetShot(DamageClass.Summon, 14, 66, 2);

    public override void AI()
    {
        if (Projectile.ai[1] > 0 || Projectile.ai[0] >= 4)
        {
            NPC target = Wardrobe.WardrobePlayer.Nearest(Projectile.Center, 280);
            if (target != null)
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 13, .075f);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity.Y = MathHelper.Min(16, Projectile.velocity.Y + .22f);
        if (Main.netMode != NetmodeID.Server)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, -.1f * Projectile.velocity).noGravity = true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Mine && Projectile.ai[0] >= 4)
            ForgeBurst.Spawn(Projectile, Projectile.Center);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if ((int)Projectile.ai[0] % 4 == 2)
            modifiers.ArmorPenetration += 10;
    }

    public override void PostDraw(Color lightColor)
    {
        // Over the first five ticks, even the weighted drip stays slower than wind-blown iron.
        if (Main.netMode == NetmodeID.Server || Projectile.timeLeft <= 61 ||
            Projectile.velocity.LengthSquared() < 11.5f * 11.5f)
            return;
        float flash = (Projectile.timeLeft - 61) / 5f;
        WeaponLight.Star(Projectile.Center, 14 + flash * 12, ForgeColors.Gold, .6f * flash, Projectile.rotation);
    }
}

public sealed class CrucibleWhip : GlobalProjectile
{
    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        lateInstantiation && ProjectileID.Sets.IsAWhip[entity.type];

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.myPlayer != projectile.owner || Main.netMode == NetmodeID.Server || target.friendly)
            return;
        foreach (Projectile lamp in Main.ActiveProjectiles)
            if (lamp.owner == projectile.owner && lamp.ModProjectile is HangingCrucible crucible &&
                target.Center.Y >= lamp.Center.Y && target.Center.Y - lamp.Center.Y <= 560 &&
                System.Math.Abs(target.Center.X - lamp.Center.X) <= 160)
                crucible.Rain((target.Center - lamp.Center).SafeNormalize(Vector2.UnitY) * 10, 2);
    }
}
