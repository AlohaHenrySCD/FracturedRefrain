using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

internal static class ForgeColors
{
    internal static readonly Color Air = new(83, 213, 229, 0);
    internal static readonly Color Iron = new(255, 83, 24, 0);
    internal static readonly Color Gold = new(255, 198, 79, 0);
}

public sealed class OverclockCore : WorkshopMaterial
{
    public override string LocalizationCategory => "ForgeArms.Items";
}

public abstract class ForgeWeapon : ModItem
{
    protected virtual int StockType => 0;
    protected bool Overclocked => StockType != 0;
    public abstract int Index { get; }
    public byte Refit { get; private set; }
    public override string LocalizationCategory => "ForgeArms.Items";

    // Grimm owns slot validation and SyncEquipment. A refit never changes the prefix.
    internal bool TryRefit(byte option)
    {
        if (!FoundryRules.CanRefit(Refit, option))
            return false;
        Refit = option;
        return true;
    }

    internal string DescribeRefit(byte option) => option is >= 1 and <= 3
        ? this.GetLocalizedValue($"Refit{option}")
        : Language.GetTextValue("Mods.FracturedRefrain.ForgeArms.Stock");

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "ForgeRefit", DescribeRefit(Refit)) { OverrideColor = Color.SandyBrown });
    }

    public sealed override void SaveData(TagCompound tag)
    {
        if (Refit != 0)
            tag["ForgeRefit"] = Refit;
    }

    private static byte Valid(byte option) => option <= 3 ? option : (byte)0;
    public sealed override void LoadData(TagCompound tag) => Refit = Valid(tag.GetByte("ForgeRefit"));
    public sealed override void NetSend(BinaryWriter writer) => writer.Write(Refit);
    public sealed override void NetReceive(BinaryReader reader) => Refit = Valid(reader.ReadByte());

    protected void Configure(DamageClass school, int damage, int ticks, int shot, float speed)
    {
        Item.width = Item.height = 40;
        Item.DamageType = school;
        Item.damage = damage;
        Item.useTime = Item.useAnimation = ticks;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.knockBack = 3f;
        Item.noMelee = true;
        Item.autoReuse = true;
        Item.shoot = shot;
        Item.shootSpeed = speed;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 3);
    }

    public sealed override void AddRecipes()
    {
        if (Overclocked)
        {
            CreateRecipe().AddIngredient(StockType).AddIngredient<OverclockCore>()
                .AddIngredient<InfernalSteel>(6).AddTile(TileID.Hellforge)
                .AddOnCraftCallback((recipe, result, consumed, destination) =>
                {
                    foreach (Item input in consumed)
                    {
                        if (input.type != StockType || input.ModItem is not ForgeWeapon stock)
                            continue;
                        // Clear the random crafting prefix before applying the original once.
                        result.SetDefaults(Type);
                        if (input.prefix != 0)
                            result.Prefix(input.prefix);
                        ((ForgeWeapon)result.ModItem).TryRefit(stock.Refit);
                        Foundry.TrialStamp.Inherit(input, result);
                        break;
                    }
                }).Register();
            return;
        }
        CreateRecipe()
            .AddIngredient(ItemID.HellstoneBar, 8)
            .AddIngredient<EmberAsh>(8)
            .AddIngredient<KilnGlass>(4)
            .AddTile(TileID.Hellforge)
            .AddCondition(FoundryAccess.Weapon(Index))
            .Register();
    }

    public override bool AltFunctionUse(Player player) => true;

    public sealed override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (Main.myPlayer == player.whoAmI)
            Fire(player, source, position, velocity, type, damage, knockback);
        return false;
    }

    protected abstract void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback);
}

public abstract class ForgeShot : ModProjectile
{
    public override string LocalizationCategory => "ForgeArms.Projectiles";
    protected bool Mine => Projectile.owner < Main.maxPlayers && Main.myPlayer == Projectile.owner;

    protected void SetShot(DamageClass school, int size, int lifespan, int hits)
    {
        Projectile.DamageType = school;
        Projectile.width = Projectile.height = size;
        Projectile.timeLeft = lifespan;
        Projectile.ignoreWater = true;
        Projectile.friendly = true;
        Projectile.penetrate = hits;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var texture = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, null, Projectile.GetAlpha(lightColor),
            Projectile.rotation, texture.Size() * .5f, Projectile.scale, 0);
        return false;
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;
    public override bool CanHitPvp(Player target) => false;
}
