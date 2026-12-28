using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class TrialHalberd : SeventhPress
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 270;
        Item.knockBack = 6f;
        Item.shoot = ModContent.ProjectileType<TrialHalberdSwing>();
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 4);
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient<InfernalSteel>(6)
        .AddIngredient(ItemID.HallowedBar, 8)
        .AddTile(TileID.MythrilAnvil)
        .AddCondition(Condition.DownedMechBossAny)
        .Register();
}
