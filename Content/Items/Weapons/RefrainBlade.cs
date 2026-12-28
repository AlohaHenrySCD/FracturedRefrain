using FracturedRefrain.Common.Configs;
using Microsoft.Xna.Framework;
using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class RefrainBlade : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 12;
        Item.shoot = ModContent.ProjectileType<StarEcho>();
        Item.shootSpeed = 1f;
        Item.knockBack = 4f;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 20;
        Item.autoReuse = true;
        Item.value = Item.sellPrice(copper: 20);
        Item.rare = ItemRarityID.White;
        Item.UseSound = SoundID.Item1;
    }

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        damage *= ModContent.GetInstance<FracturedRefrainServerConfig>().RefrainBladeDamageScale;
    }

    public override void MeleeEffects(Player player, Rectangle hitbox)
    {
        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(3))
        {
            Dust.NewDust(hitbox.TopLeft(), hitbox.Width, hitbox.Height, DustID.IceTorch,
                Scale: 0.9f);
        }
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.Wood, 10)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}
