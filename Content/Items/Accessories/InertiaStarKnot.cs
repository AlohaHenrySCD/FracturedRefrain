using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Content.Items.Accessories;

public sealed class InertiaStarKnot : ModItem
{
    public override string LocalizationCategory => "Rehearsal.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.accessory = true;
        Item.rare = ItemRarityID.Orange;
        Item.value = 0;
    }

    // Even a movement prefix would stay active while the knot sleeps.
    public override bool? PrefixChance(int pre, UnifiedRandom rand) => false;
    public override bool CanReforge() => false;

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var knot = player.GetModPlayer<InertiaStarKnotPlayer>();
        knot.Equipped = true;
        knot.Hidden = hideVisual;
    }
}
