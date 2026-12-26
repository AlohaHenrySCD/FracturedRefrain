using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class MapleDrop : ModItem
{
    public override string Texture => ForestFoe.Art + Name;
    public override string LocalizationCategory => "ForestFoes.Items";

    public override void SetStaticDefaults()
    {
        Main.RegisterItemAnimation(Type, new DrawAnimationVertical(-1, 3) { NotActuallyAnimating = true });
        ItemID.Sets.IsFood[Type] = true;
        ItemID.Sets.FoodParticleColors[Type] = [new Color(255, 224, 108), new Color(251, 139, 54), new Color(188, 63, 40)];
        Item.ResearchUnlockCount = 5;
    }

    public override void SetDefaults()
    {
        Item.DefaultToFood(24, 22, BuffID.WellFed2, 5 * 60 * 60);
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(silver: 1);
    }
}
