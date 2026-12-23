using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class ObsidianChandelier : ForgeWeapon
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
        Projectile.NewProjectile(source, point, Vector2.Zero, type, damage, knockback, player.whoAmI, Refit);
        player.UpdateMaxTurrets();
    }
}

public sealed class HangingCrucible : ForgeShot
{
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

        if (++Projectile.ai[2] >= (Projectile.ai[0] == 1 ? 15 : 21))
        {
            Projectile.ai[2] = 0;
            Drip(Vector2.UnitY * (Projectile.ai[0] == 2 ? 10f : 5f), Projectile.ai[0] == 1 ? .88f : 1f);
        }

        // Only the lamp's owner may spend its shared cooldown, even for a teammate's flame.
        if (Projectile.ai[1] > 0)
            return;
        foreach (Projectile flame in Main.ActiveProjectiles)
        {
            if (flame.ModProjectile is not BellowsFlame || !flame.Hitbox.Intersects(Projectile.Hitbox) ||
                !float.IsFinite(flame.velocity.LengthSquared()) ||
                flame.owner >= Main.maxPlayers || !Main.player[flame.owner].active || Main.player[flame.owner].dead)
                continue;

            Vector2 velocity = flame.velocity.SafeNormalize(Vector2.UnitY) * 13f;
            int half = Projectile.ai[0] == 3 ? 3 : 2;
            Projectile.ai[1] = 120;
            Projectile.netUpdate = true;
            for (int i = -half; i <= half; i++)
                Drip(velocity.RotatedBy(i * .19f), .86f);
            break;
        }
    }

    private void Drip(Vector2 velocity, float power) =>
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, velocity,
            ModContent.ProjectileType<MoltenIron>(), (int)(Projectile.damage * power),
            Projectile.knockBack, Projectile.owner, Projectile.ai[0]);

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
        int period = Projectile.ai[0] == 1 ? 15 : 21;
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
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity.Y = MathHelper.Min(16, Projectile.velocity.Y + .22f);
        if (Main.netMode != NetmodeID.Server)
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, -.1f * Projectile.velocity).noGravity = true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Projectile.ai[0] == 2)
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
