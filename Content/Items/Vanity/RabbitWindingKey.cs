using FracturedRefrain.Content.Buffs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Vanity;

public sealed class RabbitWindingKey : ModItem
{
    public override void SetDefaults()
    {
        Item.DefaultToVanitypet(ModContent.ProjectileType<ClockworkRabbitPet>(), ModContent.BuffType<ClockworkRabbitPetBuff>());
        Item.width = 26;
        Item.height = 30;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(silver: 60);
        Item.UseSound = SoundID.Item37;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
            player.AddBuff(Item.buffType, 2);
        return false;
    }
}
