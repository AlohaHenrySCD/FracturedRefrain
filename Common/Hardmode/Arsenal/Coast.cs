using System;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class TideChapter : ArsenalWeapon
{
    public override void SetDefaults() => Equip<TidalWave>(DamageClass.Melee, 58, 21, rarity: ItemRarityID.Pink);
    public override void AddRecipes()
    {
        Coast().AddIngredient<RefrainBlade>().Register();
        Coast().AddIngredient<TideSilk>(4).Register();
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player) => player.altFunctionUse != 2 ||
        player.ownedProjectileCounts[ModContent.ProjectileType<TideGuard>()] == 0;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(source, pos, Vector2.Zero, ModContent.ProjectileType<TideGuard>(), damage, kb,
                player.whoAmI, v.ToRotation());
            return;
        }
        int stage = 0;
        // Only the newest wave carries the next combo. Keep it alive even on a hit.
        int newest = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.type == Item.shoot && p.ai[0] != 3 && p.timeLeft > newest)
            {
                newest = p.timeLeft;
                stage = ((int)p.ai[0] + 1) % 3;
            }
        Projectile.NewProjectile(source, pos, v, Item.shoot, stage == 2 ? damage * 2 : damage, kb, player.whoAmI, stage);
    }
}

public sealed class TidalWave : ArsenalShot
{
    public override bool PreDraw(ref Color lightColor) => DrawFlying(lightColor, Projectile.velocity);
    public override void SetDefaults() => Setup(DamageClass.Melee, 36, 48);
    public override void AI()
    {
        if (Projectile.ai[0] >= 2)
        {
            Projectile.scale = Projectile.ai[0] == 3 ? 3 : 2;
            int size = (int)(36 * Projectile.scale);
            Projectile.Resize(size, size);
        }
        else
            Projectile.velocity = Projectile.velocity.RotatedBy((Projectile.ai[0] == 0 ? 1 : -1) *
                .032f * Math.Cos((48 - Projectile.timeLeft) * .18f));
        Face(DustID.Water);
    }
}

public sealed class TideGuard : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 24, 120);
    public override bool? CanDamage() => false;
    public override void AI()
    {
        if (Mine && (!Owner.active || Owner.dead)) Projectile.Kill();
        Projectile.Center = Owner.Center + Projectile.ai[0].ToRotationVector2() * 35;
        Projectile.hide = Projectile.timeLeft <= 105 || Projectile.ai[1] != 0;
    }

    public bool Block()
    {
        if (!Mine || Projectile.timeLeft <= 105 || Projectile.ai[1] != 0) return false;
        Projectile.ai[1] = 1;
        Projectile.netUpdate = true;
        Spawn<TidalWave>(Owner.Center, Projectile.ai[0].ToRotationVector2() * 20, 5, 3);
        Owner.SetImmuneTimeForAllTypes(30);
        return true;
    }
}

public sealed class LeviathanHarpoon : ArsenalWeapon
{
    public override void SetDefaults() => Equip<ReelingHarpoon>(DamageClass.Ranged, 41, 35, 19, rarity: ItemRarityID.Pink);
    public override void AddRecipes() => Coast().AddIngredient<WreckBrass>(2).Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        for (int i = -1; i <= 1; i++)
            Projectile.NewProjectile(source, pos, v.RotatedBy(i * .13), Item.shoot, damage, kb, player.whoAmI, -1);
    }
}

public sealed class ReelingHarpoon : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Ranged, 22, 80, 12, true);
    public override bool? CanDamage() => Projectile.ai[1] > 0 ? false : null;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.HitDirectionOverride = Owner.Center.X < target.Center.X ? -1 : 1;
        modifiers.Knockback *= 3;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.ai[1] > 0) return;
        Projectile.ai[0] = target.whoAmI;
        Projectile.ai[1] = 9;
        Projectile.netUpdate = true;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.ai[1] = 1;
        Projectile.netUpdate = Mine;
        return false;
    }

    public override void AI()
    {
        if (Projectile.timeLeft <= 48 && Projectile.ai[1] == 0) Projectile.ai[1] = 1;
        if (Projectile.ai[1] > 0)
        {
            Projectile.tileCollide = false;
            NPC pinned = Target((int)Projectile.ai[0]);
            if (Projectile.ai[1] > 1 && pinned != null)
            {
                Projectile.ai[1]--;
                Projectile.Center = pinned.Center;
                Projectile.velocity = Vector2.Zero;
                if (Mine && !Owner.dead && (pinned.boss || pinned.realLife >= 0) && !Owner.WithinRange(pinned.Center, 120))
                    Owner.velocity = (pinned.Center - Owner.Center).SafeNormalize(Vector2.UnitX) * 14;
                return;
            }
            Projectile.ai[1] = 1;
            if (Owner.WithinRange(Projectile.Center, 30)) Projectile.Kill();
            else Projectile.velocity = (Owner.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 26;
        }
        Face(DustID.Water);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 offset = Projectile.Center - Owner.MountedCenter;
        var chain = ModContent.Request<Microsoft.Xna.Framework.Graphics.Texture2D>(
            "FracturedRefrain/Common/Hardmode/Foundry/FactoryChain", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        Vector2 dir = offset.SafeNormalize(Vector2.UnitX);
        for (float i = 0; i < Math.Min(1200, offset.Length()); i += chain.Width)
            Main.EntitySpriteDraw(chain, Owner.MountedCenter + dir * i - Main.screenPosition, null,
                lightColor, dir.ToRotation(), chain.Size() * .5f, 1, 0);
        return base.PreDraw(ref lightColor);
    }
}

public class PolarFuneral : ArsenalWeapon
{
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults() => Equip<GlacialFork>(DamageClass.Magic, 53, 30, 18, 13, rarity: ItemRarityID.Pink);
    public override void AddRecipes() => Coast().AddIngredient<FrostFork>().Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        bool zero = this is AbsoluteZero;
        Vector2 across = v.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        int width = zero ? 2 : 1;
        for (int i = -width; i <= width; i++)
            Projectile.NewProjectile(source, pos + across * (i * 28), v - across * i, Item.shoot,
                damage, kb, player.whoAmI, i, zero ? 1 : 0);
    }
}

public sealed class AbsoluteZero : PolarFuneral
{
    public override void SetDefaults() => Equip<GlacialFork>(DamageClass.Magic, 89, 29, 21, 19);
    public override void AddRecipes() => CreateRecipe().AddIngredient<PolarFuneral>().AddIngredient<FrostGear>(6)
        .AddTile(TileID.MythrilAnvil).Register();
}

public sealed class GlacialFork : ArsenalShot
{
    public override void SetDefaults()
    {
        Setup(DamageClass.Magic, 18, 55, tiles: true);
        Projectile.penetrate = 1;
    }
    public override void AI() => Face(DustID.IceTorch);
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] == 0)
            Spawn<Iceberg>(Projectile.Center + Vector2.UnitY * 64, -Vector2.UnitY * 7, 1.25f, Projectile.ai[1]);
    }
}

public sealed class Iceberg : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Magic, 70, 40, 16);
    public override void AI()
    {
        Projectile.scale = 2.6f;
        Projectile.velocity *= .92f;
        if (Projectile.ai[0] == 1 && Projectile.timeLeft % 8 == 0)
        {
            Vector2 delta = (Projectile.timeLeft * 2.1f).ToRotationVector2() * 110;
            Spawn<GlacialFork>(Projectile.Center + delta, -delta / 7, .55f, 1);
        }
        if (Main.netMode != NetmodeID.Server)
            Dust.NewDust(Projectile.position, 70, 70, DustID.IceTorch);
    }
}
