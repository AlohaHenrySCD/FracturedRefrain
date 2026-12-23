using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class CornerSun : ArsenalWeapon
{
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults() => Equip<Sunbeam>(DamageClass.Magic, 107, 16, 21, 10);
    public override void AddRecipes() => CreateRecipe().AddIngredient<TrapRubbing>(3)
        .AddIngredient(ItemID.LihzahrdPowerCell).AddTile(TileID.MythrilAnvil).Register();
    public override bool AltFunctionUse(Player player) => true;
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        int lens = ModContent.ProjectileType<CornerLens>();
        Projectile corner = Find(player.whoAmI, lens);
        if (player.altFunctionUse == 2)
        {
            corner?.Kill();
            Vector2 at = pos + v.SafeNormalize(Vector2.UnitX) * Math.Min(600, pos.Distance(Main.MouseWorld));
            Projectile.NewProjectile(source, at, Vector2.Zero, lens, 0, 0, player.whoAmI);
            return;
        }
        if (corner == null || corner.WithinRange(pos, 22))
            base.Fire(player, source, pos, v, damage, kb);
        else
            Projectile.NewProjectile(source, pos, (corner.Center - pos).SafeNormalize(Vector2.UnitX) * 21, Item.shoot, damage, kb,
                player.whoAmI, corner.identity + 1, (Main.MouseWorld - corner.Center).SafeNormalize(Vector2.UnitX).ToRotation());
    }
}

public sealed class CornerLens : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Magic, 20, 420);
    public override bool? CanDamage() => false;
    public override void AI()
    {
        Projectile.rotation += .05f;
        if (Mine && (!Owner.WithinRange(Projectile.Center, 750) || Owner.dead)) Projectile.Kill();
    }
}

public sealed class Sunbeam : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Magic, 19, 70, tiles: true);
    public override void AI()
    {
        Face(DustID.Torch);
        if (!Mine || Projectile.ai[0] <= 0) return;
        Projectile lens = ArsenalWeapon.Find(Projectile.owner, ModContent.ProjectileType<CornerLens>());
        if (lens == null || lens.identity + 1 != Projectile.ai[0] || !Projectile.WithinRange(lens.Center, 20)) return;
        for (int i = -1; i <= 1; i++)
            Spawn<Sunbeam>(lens.Center, (Projectile.ai[1] + i * .105f).ToRotationVector2() * 21, .8f);
        Projectile.Kill();
    }
}

public sealed class ThousandEyes : ArsenalWeapon
{
    public override void SetDefaults() => Equip<WatchingArrow>(DamageClass.Ranged, 91, 21, 19, ammo: AmmoID.Arrow);
    public override void AddRecipes() => CreateRecipe().AddIngredient<SunPrism>(4)
        .AddIngredient(ItemID.ChlorophyteBar, 8).AddTile(TileID.MythrilAnvil).Register();

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        int locks = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || !npc.WithinRange(Main.MouseWorld, 380) || !npc.WithinRange(pos, 1000)) continue;
            Projectile.NewProjectile(source, pos, (npc.Center - pos).SafeNormalize(Vector2.UnitX) * v.Length(), Item.shoot,
                damage, kb, player.whoAmI, npc.whoAmI + 1);
            if (++locks == 5) break;
        }
        if (locks < 2) base.Fire(player, source, pos, v, damage, kb);
    }
}

public sealed class WatchingArrow : ArsenalShot
{
    public override void SetDefaults()
    {
        Setup(DamageClass.Ranged, 18, 70, tiles: true);
        Projectile.penetrate = 1;
    }
    public override void AI()
    {
        if (Target((int)Projectile.ai[0] - 1) is NPC target)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 22, .21f);
        Face(DustID.GoldFlame);
    }
}

public sealed class DungeonRequiem : ArsenalWeapon
{
    public override void SetDefaults()
    {
        Equip<OrganPipe>(DamageClass.Magic, 68, 51, mana: 26);
        Item.UseSound = SoundID.Item26;
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Ectoplasm, 10)
        .AddIngredient(ItemID.Bone, 30).AddTile(TileID.MythrilAnvil).Register();

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 dir = v.SafeNormalize(Vector2.UnitX);
        Vector2 focus = pos + dir * Math.Clamp(pos.Distance(Main.MouseWorld), 100, 850);
        for (int i = 0; i < 12; i++)
        {
            float angle = (i - 5.5f) * .23f;
            Projectile.NewProjectile(source, pos - dir.RotatedBy(angle) * 142, Vector2.Zero, Item.shoot, damage,
                kb, player.whoAmI, focus.X, focus.Y);
        }
    }
}

public sealed class OrganPipe : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Magic, 20, 80);
    public override bool? CanDamage() => Projectile.timeLeft > 60 ? false : null;
    public override void AI()
    {
        Vector2 focus = new(Projectile.ai[0], Projectile.ai[1]);
        if (Projectile.timeLeft == 60) Projectile.velocity = (focus - Projectile.Center).SafeNormalize(Vector2.UnitX) * 19;
        if (Projectile.timeLeft > 60) Projectile.rotation = (focus - Projectile.Center).ToRotation();
        else Face(DustID.DungeonSpirit);
    }
}

public sealed class SkatingStarter : ArsenalWeapon
{
    public override void SetDefaults() => Equip<IceSkater>(DamageClass.Ranged, 91, 25, 18, ammo: AmmoID.Bullet);
    public override void AddRecipes() => CreateRecipe().AddIngredient<FrostGear>(6).AddTile(TileID.MythrilAnvil).Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 center = pos + v.SafeNormalize(Vector2.UnitX) * Math.Clamp(pos.Distance(Main.MouseWorld), 70, 710);
        for (int i = 0; i < 3; i++)
            Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI,
                center.X, center.Y, MathHelper.TwoPi * i / 3);
    }
}

public sealed class IceSkater : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Ranged, 24, 92, 24);
    public override void AI()
    {
        Vector2 center = new(Projectile.ai[0], Projectile.ai[1]);
        if (Projectile.timeLeft > 50)
        {
            if (!Projectile.WithinRange(center, 24))
            {
                Projectile.velocity = (center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 19;
                Face(DustID.IceTorch);
                return;
            }
            Projectile.timeLeft = 50;
        }

        float radius = MathF.Sin(Projectile.timeLeft * MathHelper.Pi / 50) * 104;
        Vector2 offset = (Projectile.ai[2] + Projectile.timeLeft * .28f).ToRotationVector2() * radius;
        Projectile.velocity = center + offset - Projectile.Center;
        Face(DustID.IceTorch);
    }
}
