using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class UniversalRoar : ArsenalWeapon
{
    public override void SetDefaults() => Equip<GearBlade>(DamageClass.Melee, 86, 35, rarity: ItemRarityID.Lime);
    public override void AddRecipes()
    {
        Works().AddIngredient<TideChapter>().Register();
        Works().AddIngredient<DriveShaft>().Register();
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 focus = pos + v.SafeNormalize(Vector2.UnitX) * Math.Clamp(pos.Distance(Main.MouseWorld), 100, 560);
        for (int i = 0; i < 5; i++)
            Projectile.NewProjectile(source, pos, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI, i, focus.X, focus.Y);
    }
}

public sealed class GearBlade : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 30, 70);
    public override bool? CanDamage() => Projectile.timeLeft > 48 ? false : null;

    public override void AI()
    {
        int t = 70 - Projectile.timeLeft;
        Vector2 center = new(Projectile.ai[1], Projectile.ai[2]);
        if (t < 30)
        {
            float angle = Projectile.ai[0] * MathHelper.TwoPi / 5 + t * .09f;
            Vector2 goal = center + angle.ToRotationVector2() * Math.Min(126, (30 - t) * 16);
            Projectile.velocity = (goal - Projectile.Center) / Math.Max(1, 13 - t);
            Projectile.rotation = angle - MathHelper.Pi;
            return;
        }
        if (Projectile.ai[0] != 0 || Owner.WithinRange(Projectile.Center, 31))
        {
            Projectile.Kill();
            return;
        }
        Projectile.velocity = (Owner.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 28;
        if (t == 30)
        {
            Array.Clear(Projectile.localNPCImmunity);
            Projectile.Resize(72, 72);
            Projectile.scale = 2;
            Projectile.netUpdate = Mine;
        }
        Face(DustID.Electric);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= Projectile.timeLeft <= 40 ? 2f : .65f;
}

public sealed class SiegeBreaker : ArsenalWeapon
{
    public override void SetDefaults() => Equip<CavalryRush>(DamageClass.Melee, 138, 36, 19, rarity: ItemRarityID.Lime);
    public override void AddRecipes() => Works().Register();
}

public sealed class HeadlessBequest : ArsenalWeapon
{
    public override void SetDefaults() => Equip<CavalryRush>(DamageClass.Melee, 164, 42, 24);
    public override void AddRecipes() => CreateRecipe().AddIngredient<HarvestWax>(6).AddTile(TileID.MythrilAnvil).Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
        => Projectile.NewProjectile(source, pos, new Vector2(v.X < 0 ? -24 : 24, 0), Item.shoot, damage, kb, player.whoAmI, 1);
}

public sealed class CavalryRush : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 76, 18);
    public override bool ShouldUpdatePosition() => false;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.ai[0] != 1) return base.PreDraw(ref lightColor);
        if (Main.netMode == NetmodeID.Server) return false;
        // The rider shares the hammer's rush, but carries the pumpkin blade.
        int item = ModContent.ItemType<HeadlessBequest>();
        Main.instance.LoadItem(item);
        var blade = TextureAssets.Item[item].Value;
        Main.EntitySpriteDraw(blade, Projectile.Center - Main.screenPosition, null, Projectile.GetAlpha(lightColor),
            Projectile.rotation, blade.Size() * .5f, Projectile.width / blade.Size().Length(), 0);
        return false;
    }

    public override void AI()
    {
        bool rider = Projectile.ai[0] == 1;
        int t = 18 - Projectile.timeLeft;
        if (!Owner.active || Owner.dead || Owner.CCed || Owner.mount.Active ||
            Owner.HeldItem.type != (rider ? ModContent.ItemType<HeadlessBequest>() : ModContent.ItemType<SiegeBreaker>()))
        {
            if (Mine) Projectile.Kill();
            return;
        }

        Projectile.Center = Owner.Center + Projectile.velocity * 2;
        Projectile.rotation = t * .45f;
        if (Mine)
        {
            if (rider)
            {
                Owner.velocity.X = Projectile.velocity.X;
                if (t % 5 == 0)
                    Spawn<PumpkinShade>(Owner.Center, Vector2.Zero, .5f);
            }
            else if (t < 9 && Projectile.ai[1] == 0)
                Owner.velocity = Projectile.velocity;
            else if (t == 9 && Projectile.ai[1] == 0)
                Owner.velocity *= .3f;
        }
        if (Main.netMode != NetmodeID.Server)
            Dust.NewDust(Projectile.position, 76, 76, rider ? DustID.Pumpkin : DustID.Torch);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.ai[0] != 0 || Projectile.ai[1] != 0) return;
        Projectile.ai[1] = 1;
        Projectile.netUpdate = true;
        Owner.velocity = -Projectile.velocity * .5f;
        Spawn<HammerBlast>(Projectile.Center, Vector2.Zero);
    }
}

public sealed class HammerBlast : ArsenalShot
{
    public override bool PreDraw(ref Color lightColor) => DrawCentered(Color.White, fitWidth: true);

    public override void SetDefaults() => Setup(DamageClass.Melee, 174, 6);
    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server)
            for (int i = 0; i < 5; i++)
                Dust.NewDust(Projectile.position, 174, 174, DustID.Torch);
    }
}

public sealed class PumpkinShade : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 30, 65);
    public override bool? CanDamage() => Projectile.timeLeft > 45 ? false : null;
    public override void AI()
    {
        if (Projectile.timeLeft == 45 && Mine)
        {
            NPC target = ArsenalWeapon.Nearest(Projectile.Center, 550);
            Projectile.velocity = target == null ? -Vector2.UnitY * 10 : (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 17;
            Projectile.netUpdate = true;
        }
        Projectile.rotation += .12f;
    }
}

public sealed class ReverseEngineering : ArsenalWeapon
{
    public override void SetDefaults() => Equip<Rivet>(DamageClass.Ranged, 50, 9, 19, ammo: AmmoID.Bullet, rarity: ItemRarityID.Lime);
    public override void AddRecipes() => Works().Register();
    public override bool AltFunctionUse(Player player) => true;
    public override bool NeedsAmmo(Player player) => player.altFunctionUse != 2;
    public override bool CanConsumeAmmo(Item ammo, Player player) => player.altFunctionUse != 2;
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        if (player.altFunctionUse != 2)
            Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI, -1);
        else
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.owner == player.whoAmI && p.ModProjectile is Rivet rivet) rivet.Recall();
    }
}

public sealed class Rivet : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Ranged, 15, 180, tiles: true);
    public override bool? CanDamage() => Projectile.ai[0] >= 0 ? false : null;

    public void Recall()
    {
        if (!Mine || Projectile.ai[0] == -2) return;
        Projectile.ai[0] = -2;
        Array.Clear(Projectile.localNPCImmunity);
        Projectile.netUpdate = true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.ai[0] != -1) return;
        Projectile.ai[0] = target.whoAmI;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        if (Projectile.ai[0] == -1 && Projectile.timeLeft <= 130) Recall();
        if (Projectile.ai[0] != -1) Projectile.tileCollide = false;
        if (Projectile.ai[0] >= 0)
        {
            NPC target = Target((int)Projectile.ai[0]);
            if (target == null || Projectile.timeLeft < 45 || !target.WithinRange(Projectile.Center, 180)) Recall();
            else
            {
                Projectile.Center = target.Center;
                Projectile.velocity = Vector2.Zero;
            }
        }
        if (Projectile.ai[0] == -2)
        {
            if (Owner.WithinRange(Projectile.Center, 26)) Projectile.Kill();
            else Projectile.velocity = (Owner.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 25;
        }
        Face(DustID.Silver);
    }
}

public sealed class MaxwellBox : ArsenalWeapon
{
    public override void SetDefaults() => Equip<MagneticPole>(DamageClass.Magic, 95, 18, mana: 12, rarity: ItemRarityID.Lime);
    public override bool AltFunctionUse(Player player) => true;
    public override void AddRecipes() => Works().Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        int polarity = player.altFunctionUse == 2 ? 1 : 0;
        Find(player.whoAmI, Item.shoot, polarity)?.Kill();
        Vector2 point = pos + v.SafeNormalize(Vector2.UnitX) * Math.Min(650, pos.Distance(Main.MouseWorld));
        Projectile.NewProjectile(source, point, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI, polarity);
    }
}

public sealed class MagneticPole : ArsenalShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    public override void SetDefaults() => Setup(DamageClass.Magic, 34, 240, 13);
    public override Color? GetAlpha(Color lightColor) => Projectile.ai[0] == 0 ? Color.Pink : Color.Cyan;
    // Resolve once per AI step, not once per NPC checked for line collision.
    private Projectile partner;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox)) return true;
        Projectile other = partner;
        float distance = 0;
        return other != null && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, other.Center, 22, ref distance);
    }

    public override void AI()
    {
        if (Mine && (Owner.dead || !Owner.WithinRange(Projectile.Center, 900))) Projectile.Kill();
        partner = Projectile.ai[0] == 0 ? ArsenalWeapon.Find(Projectile.owner, Type, 1) : null;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (partner is { active: true } other && other.owner == Projectile.owner && other.type == Type)
            AttackCues.Current(Projectile.Center, other.Center, Projectile.timeLeft);
        return base.PreDraw(ref lightColor);
    }
}
