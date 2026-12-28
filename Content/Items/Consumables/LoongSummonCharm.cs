using System.Collections.Generic;
using FracturedRefrain.Common.Systems;
using Terraria.Localization;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class LoongSummonCharm : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 36;
        Item.height = 36;
        Item.rare = ItemRarityID.LightPurple;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.consumable = false;
    }

    public override bool CanUseItem(Player player) => NPC.downedBoss2 &&
        ShatteredFirmamentSystem.InMainWorld && !NPC.AnyNPCs(ModContent.NPCType<AzureLoong>());

    public override void ModifyTooltips(List<TooltipLine> tooltips) =>
        tooltips.Add(new TooltipLine(Mod, "Inspect", Language.GetTextValue("Mods.FracturedRefrain.LoongStory.Inspect")));

    public override bool CanRightClick() => NPC.downedBoss2 && Main.netMode != NetmodeID.Server &&
        Main.playerInventory && Main.npcShop == 0 && Main.LocalPlayer.talkNPC < 0 &&
        Main.LocalPlayer.chest == -1 && Main.mouseItem.IsAir && InventorySlot(Main.LocalPlayer) >= 0;

    private int InventorySlot(Player player)
    {
        for (int i = 0; i < 50; i++)
            if (ReferenceEquals(player.inventory[i], Item))
                return i;
        return -1;
    }

    public override bool ConsumeItem(Player player) => false;

    public override void RightClick(Player player)
    {
        if (CanRightClick() && player.whoAmI == Main.myPlayer)
            LoongInvestigationSystem.Inspect(player, InventorySlot(player));
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return true;

        if (!CanUseItem(player))
            return false;
        if (Main.hardMode && !AzureLoongWorldSystem.CanRecall)
        {
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.HardmodeBlocked"));
            return true;
        }
        if (AzureLoongWorldSystem.Fate == AzureLoongFate.Spared)
        {
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Visit"));
            return true;
        }
        int type = ModContent.NPCType<AzureLoong>();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: type);
        else
            NPC.SpawnOnPlayer(player.whoAmI, type);
        return true;
    }

    public override void AddRecipes()
    {
        foreach (int bar in new[] { ItemID.GoldBar, ItemID.PlatinumBar })
            CreateRecipe()
                .AddIngredient(ItemID.Cloud, 20)
                .AddIngredient(ItemID.Feather, 5)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddIngredient(bar, 8)
                .AddTile(TileID.Anvils)
                .AddCondition(Condition.DownedEowOrBoc)
                .Register();
    }
}
