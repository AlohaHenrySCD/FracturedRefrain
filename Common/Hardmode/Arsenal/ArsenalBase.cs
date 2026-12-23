using System;
using FracturedRefrain.Content.Items.Materials;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public abstract class ArsenalWeapon : ModItem
{
    public override string LocalizationCategory => "Arsenal.Items";

    public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode == NetmodeID.Server || damageDone <= 0) return;
        Color ink = this switch
        {
            TideChapter => WeaponTrace.Surf,
            UniversalRoar => WeaponTrace.Arc,
            Silhouette => WeaponTrace.Iris,
            ThousandFolio => WeaponTrace.Jade,
            _ => WeaponTrace.Brass
        };
        WeaponImpact.Emit(Vector2.Clamp(player.Center, target.TopLeft, target.BottomRight),
            target.Center - player.Center, ink, hit.Crit, false);
    }

    protected void Equip<T>(DamageClass school, int damage, int ticks, float speed = 16, int mana = 0,
        int ammo = 0, int rarity = ItemRarityID.Yellow) where T : ModProjectile
    {
        bool blade = school == DamageClass.Melee;
        Item.width = Item.height = blade ? 50 : 36;
        Item.damage = damage;
        Item.DamageType = school;
        Item.knockBack = blade ? 6 : 3;
        Item.useStyle = blade || school == DamageClass.Summon ? ItemUseStyleID.Swing : ItemUseStyleID.Shoot;
        Item.useAnimation = Item.useTime = ticks;
        Item.noMelee = !blade;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<T>();
        Item.shootSpeed = speed;
        Item.mana = mana;
        Item.useAmmo = ammo;
        Item.rare = rarity;
        Item.value = Item.sellPrice(gold: 5);
        Item.UseSound = blade ? SoundID.Item1 : school == DamageClass.Summon ? SoundID.Item44 :
            ammo == AmmoID.Bullet ? SoundID.Item11 : school == DamageClass.Ranged ? SoundID.Item5 : SoundID.Item20;
    }

    protected Recipe Coast() => CreateRecipe().AddIngredient<DeepPearl>().AddTile(TileID.MythrilAnvil);
    protected Recipe Works() => CreateRecipe().AddIngredient<OverloadCore>().AddIngredient<ServicePart>(4).AddTile(TileID.MythrilAnvil);
    protected Recipe Paper() => CreateRecipe().AddIngredient<OriginalInk>().AddIngredient<ChewedPage>(2)
        .AddIngredient<OrigamiCardstock>(2).AddIngredient<ForbiddenGraphiteCore>(2).AddTile(TileID.MythrilAnvil);

    public sealed override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (Main.myPlayer == player.whoAmI)
            Fire(player, source, position, velocity, damage, knockback);
        return false;
    }

    protected virtual void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos,
        Vector2 v, int damage, float kb) =>
        Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI);

    internal static Projectile Find(int owner, int type, int target = -1)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == owner && p.type == type && (target < 0 || p.ai[0] == target))
                return p;
        return null;
    }

    internal static NPC Nearest(Vector2 center, float range, int skip = -1)
    {
        NPC result = null;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == skip || !npc.CanBeChasedBy() || !npc.WithinRange(center, range))
                continue;
            range = npc.Distance(center);
            result = npc;
        }
        return result;
    }
}

public abstract class ArsenalShot : ModProjectile
{
    public override string LocalizationCategory => "Arsenal.Projectiles";
    protected bool Mine => Projectile.owner == Main.myPlayer && Projectile.owner < Main.maxPlayers;
    protected Player Owner => Main.player[Projectile.owner];

    protected void Setup(DamageClass school, int size, int lifetime, int cooldown = -1, bool tiles = false)
    {
        Projectile.width = Projectile.height = size;
        Projectile.DamageType = school;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = tiles;
        Projectile.penetrate = -1;
        Projectile.timeLeft = lifetime;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = cooldown;
    }

    protected void Spawn<T>(Vector2 pos, Vector2 velocity, float factor = 1, float a = 0, float b = 0, float c = 0)
        where T : ModProjectile
    {
        if (Mine && Owner.active && !Owner.dead)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), pos, velocity, ModContent.ProjectileType<T>(),
                (int)(Projectile.damage * factor), Projectile.knockBack, Projectile.owner, a, b, c);
    }

    protected NPC Target(int index) => (uint)index < Main.maxNPCs && Main.npc[index].CanBeChasedBy()
        ? Main.npc[index] : null;

    protected void Face(int dust)
    {
        if (Projectile.velocity != Vector2.Zero)
            Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server && Projectile.timeLeft % 2 == 0)
            Dust.NewDustPerfect(Projectile.Center, dust, -Projectile.velocity * .1f).noGravity = true;
    }

    // Keep scaled and non-square sprites centered on the same point as their hitboxes.
    public override bool PreDraw(ref Color lightColor) => DrawCentered(lightColor);

    protected bool DrawCentered(Color lightColor, SpriteEffects effects = SpriteEffects.None,
        float? rotation = null, bool fitWidth = false)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        float scale = fitWidth ? Projectile.width / (float)texture.Width : Projectile.scale;
        Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, null, Projectile.GetAlpha(lightColor),
            rotation ?? Projectile.rotation, texture.Size() * .5f, scale, effects);
        return false;
    }

    protected bool DrawSideView(Color lightColor, float direction) =>
        DrawCentered(lightColor, direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);

    protected bool DrawFlying(Color lightColor, Vector2 heading) =>
        DrawCentered(lightColor, heading.X < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None, heading.ToRotation());

    public override bool CanHitPvp(Player target) => false;
}
