using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Accessories;

public sealed class TriadSoulCore : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 34;
        Item.accessory = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 15);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        if (!state.Equipped)
        {
            player.GetDamage(DamageClass.Generic) += .15f;
            player.GetCritChance(DamageClass.Generic) += 8;
        }
        state.Equipped = true;
    }
}
