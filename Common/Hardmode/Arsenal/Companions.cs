using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public abstract class CompanionStaff : ArsenalWeapon
{
    public override void SetStaticDefaults() => ItemID.Sets.StaffMinionSlotsRequired[Type] = this is TwinSpirits ? 2 : 1;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        player.AddBuff(Item.buffType, 2);
        Projectile.NewProjectile(source, player.Center, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI);
    }
}

public sealed class TwinSpirits : CompanionStaff
{
    public override void SetDefaults()
    {
        Equip<TwinFish>(DamageClass.Summon, 53, 27, mana: 10, rarity: ItemRarityID.Pink);
        Item.buffType = ModContent.BuffType<TwinFishBuff>();
    }
    public override bool CanUseItem(Player player) => player.maxMinions >= 2;
    public override void AddRecipes() => Coast().AddIngredient<MarineCrystal>(2).Register();
}

public sealed class WarFactory : CompanionStaff
{
    public override void SetDefaults()
    {
        Equip<WarMachine>(DamageClass.Summon, 57, 23, mana: 10, rarity: ItemRarityID.Lime);
        Item.buffType = ModContent.BuffType<WarMachineBuff>();
    }
    public override void AddRecipes() => Works().Register();
}

public sealed class AncientSwarm : CompanionStaff
{
    public override void SetDefaults()
    {
        Equip<AncientQueen>(DamageClass.Summon, 65, 25, mana: 10);
        Item.buffType = ModContent.BuffType<AncientQueenBuff>();
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.ChlorophyteBar, 8)
        .AddIngredient<AncientPollen>(5).AddCondition(Condition.DownedPlantera).AddTile(TileID.MythrilAnvil).Register();
}

public abstract class CompanionBuff : ModBuff
{
    protected abstract int Minion { get; }
    public override string LocalizationCategory => "Arsenal.Buffs";
    public override void SetStaticDefaults() => Main.buffNoSave[Type] = Main.buffNoTimeDisplay[Type] = true;

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.ownedProjectileCounts[Minion] > 0) player.buffTime[buffIndex] = 18000;
        else player.DelBuff(buffIndex--);
    }
}

public sealed class TwinFishBuff : CompanionBuff
{
    protected override int Minion => ModContent.ProjectileType<TwinFish>();
}

public sealed class WarMachineBuff : CompanionBuff
{
    protected override int Minion => ModContent.ProjectileType<WarMachine>();
}

public sealed class AncientQueenBuff : CompanionBuff
{
    protected override int Minion => ModContent.ProjectileType<AncientQueen>();
}

public abstract class Companion : ArsenalShot
{
    protected abstract int Buff { get; }
    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
    }

    public override void SetDefaults()
    {
        Setup(DamageClass.Summon, 34, 3, 12);
        Projectile.minion = Projectile.netImportant = true;
        Projectile.minionSlots = this is TwinFish ? 2 : 1;
    }

    public sealed override void AI()
    {
        if (!Owner.active || Owner.dead || Mine && !Owner.HasBuff(Buff))
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 3;
        if (Mine && !Projectile.WithinRange(Owner.Center, 1500))
        {
            Projectile.Center = Owner.Center;
            Projectile.netUpdate = true;
        }

        int tick = (int)Projectile.ai[0]++;
        if (Mine && tick % 12 == 0)
        {
            NPC target = Target(Owner.MinionAttackTargetNPC);
            if (target == null || !target.WithinRange(Owner.Center, 1000))
                target = ArsenalWeapon.Nearest(Owner.Center, 780);
            int id = (target?.whoAmI ?? -1) + 1;
            if (Projectile.ai[1] != id)
            {
                Projectile.ai[1] = id;
                Projectile.netUpdate = true;
            }
        }
        Attack(tick, Target((int)Projectile.ai[1] - 1));
    }

    protected abstract void Attack(int tick, NPC target);
    protected Vector2 Idle => Owner.Center + new Vector2(-Owner.direction * (50 + Projectile.minionPos * 30), -72);
}

public sealed class TwinFish : Companion
{
    protected override int Buff => ModContent.BuffType<TwinFishBuff>();
    public override bool MinionContactDamage() => true;
    public override bool? CanDamage() => Projectile.ai[1] > 0 ? null : false;
    internal static Vector2 SwimOffset(float tick) =>
        new(MathF.Cos(tick * .118f) * 112, MathF.Sin(tick * .236f) * 52);
    private Vector2 Offset => SwimOffset(Projectile.ai[0]);

    protected override void Attack(int tick, NPC target) =>
        Projectile.velocity = ((target?.Center ?? Idle) - Projectile.Center) * .24f;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        FishBox(Projectile.Center + Offset).Intersects(targetHitbox) || FishBox(Projectile.Center - Offset).Intersects(targetHitbox);

    private static Rectangle FishBox(Vector2 point) => Utils.CenteredRectangle(point, new Vector2(36, 26));

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
        for (int i = -1; i <= 1; i += 2)
            Main.EntitySpriteDraw(texture, Projectile.Center + Offset * i - Main.screenPosition, null,
                i == 1 ? Color.LightSkyBlue : Color.White, 0, texture.Size() / 2, 36f / texture.Width,
                MathF.Sin(Projectile.ai[0] * .118f) * i <= 0 ? 0 : Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally);
        return false;
    }
}

public sealed class WarMachine : Companion
{
    public override bool PreDraw(ref Color lightColor) =>
        DrawSideView(lightColor, Target((int)Projectile.ai[1] - 1) is NPC target ? target.Center.X - Projectile.Center.X : Owner.direction);

    protected override int Buff => ModContent.BuffType<WarMachineBuff>();
    public override bool? CanDamage() => false;

    protected override void Attack(int tick, NPC target)
    {
        Projectile leader = ArsenalWeapon.Find(Projectile.owner, Type);
        int modules = Math.Clamp(Owner.ownedProjectileCounts[Type], 1, 20);
        if (leader != Projectile)
        {
            Vector2 mount = leader.Center + (tick * .04f + Projectile.minionPos * 2.4f).ToRotationVector2() * 42;
            Projectile.velocity = (mount - Projectile.Center) * .35f;
            Projectile.scale = .5f;
            return;
        }

        Projectile.scale = 1 + Math.Min(4, modules - 1) * .2f;
        Projectile.velocity = (Idle - Projectile.Center) * .18f;
        if (target == null || tick % 27 != 0) return;
        int guns = Math.Min(3, modules);
        for (int i = 0; i < guns; i++)
        {
            Vector2 muzzle = Projectile.Center + new Vector2(0, (i - (guns - 1) / 2f) * 28);
            Spawn<FactoryShell>(muzzle, (target.Center - muzzle).SafeNormalize(Vector2.UnitX) * 19, 1.25f * modules / guns,
                modules >= 4 ? target.whoAmI + 1 : 0);
        }
    }
}

public sealed class FactoryShell : ArsenalShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;
    public override void SetDefaults() => Setup(DamageClass.Summon, 19, 65);
    public override void AI()
    {
        if (Target((int)Projectile.ai[0] - 1) is NPC target && Projectile.timeLeft > 30)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 21, .15f);
        Face(DustID.Torch);
    }
}

public sealed class AncientQueen : Companion
{
    public override bool PreDraw(ref Color lightColor) => DrawSideView(lightColor, Projectile.velocity.X);

    protected override int Buff => ModContent.BuffType<AncientQueenBuff>();
    public override bool MinionContactDamage() => true;

    protected override void Attack(int tick, NPC target)
    {
        int t = (tick + Projectile.minionPos * 11) % 78;
        if (target == null) Projectile.velocity = (Idle - Projectile.Center) * .15f;
        else if (t == 0 || t == 18) Projectile.velocity = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 22;
        else if (t >= 36)
        {
            Projectile.velocity = (target.Center - Vector2.UnitY * 160 - Projectile.Center) * .14f;
            if (t % 10 == 0)
                Spawn<AncientBee>(Projectile.Center, new Vector2((t % 20 == 0 ? 1 : -1) * 12, 2), .68f, target.whoAmI);
        }
    }
}

public sealed class AncientBee : ArsenalShot
{
    public override bool PreDraw(ref Color lightColor) => DrawSideView(lightColor, Projectile.velocity.X);

    public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;
    public override void SetDefaults()
    {
        Setup(DamageClass.Summon, 18, 56);
        Projectile.penetrate = 1;
    }
    public override void AI()
    {
        Projectile.scale = .75f;
        if (Target((int)Projectile.ai[0]) is NPC target)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 14, .18f);
    }
}
