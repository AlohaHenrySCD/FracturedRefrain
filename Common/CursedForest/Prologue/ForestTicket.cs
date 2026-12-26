using FracturedRefrain.Content.NPCs.Town.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class PassageStock : GlobalNPC
{
    public override void ModifyShop(NPCShop shop)
    {
        if (shop.NpcType == ModContent.NPCType<PortNavigatorNPC>() && ModLoader.HasMod("SubworldLibrary"))
            shop.Add<ForestTicket>();
    }
}

public sealed class ForestTicket : ModItem
{
    public override string Texture => "FracturedRefrain/Common/CursedForest/Prologue/" + Name;
    public override string LocalizationCategory => "ForestPrologue.Items";

    public override void SetDefaults()
    {
        Item.width = 44;
        Item.height = 36;
        Item.useAnimation = Item.useTime = 24;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Cyan;
        Item.value = Item.buyPrice(silver: 10);
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return true;

        // Reserve right-click for people and fixtures. A missed lantern must
        // never send the last traveller home and reset the entire forest.
        if (ForestStory.Exploring)
            JourneyCard.Unfold(toggle: true);
        else if (ForestCommand.PassageError is { } why)
            Main.NewText(Language.GetTextValue(ForestWorld.Key + why), Color.Wheat);
        else
            ForestWorld.Passage.Cross();
        return true;
    }
}
