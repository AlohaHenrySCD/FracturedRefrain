using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Vanity;

[AutoloadEquip(EquipType.Head)]
public sealed class ClockworkRabbitEars : ModItem
{
    public override void SetStaticDefaults() => ArmorIDs.Head.Sets.DrawFullHair[Item.headSlot] = true;

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 24;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 30);
        Item.vanity = true;
    }
}
