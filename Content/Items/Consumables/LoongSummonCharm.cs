using FracturedRefrain.Common.Systems;
using Terraria.Localization;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Terraria;
using Terraria.Audio;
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

    public override bool CanUseItem(Player player) => Main.hardMode ||
        AzureLoongWorldSystem.Fate == AzureLoongFate.Spared ||
        !NPC.AnyNPCs(ModContent.NPCType<AzureLoong>());

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return true;

        if (Main.hardMode)
        {
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.HardmodeBlocked"));
            return true;
        }
        if (AzureLoongWorldSystem.Fate == AzureLoongFate.Spared)
        {
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Visit"));
            return true;
        }
        SoundEngine.PlaySound(SoundID.Roar, player.Center);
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
                .Register();
    }
}
