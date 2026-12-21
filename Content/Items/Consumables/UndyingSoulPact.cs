using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Consumables;

public sealed class UndyingSoulPact : ModItem
{
    public override void SetStaticDefaults() => ItemID.Sets.SortingPriorityBossSpawns[Type] = 12;

    public override void SetDefaults()
    {
        Item.width = Item.height = 38;
        Item.rare = ItemRarityID.Red;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.consumable = false;
        Item.UseSound = SoundID.Roar;
    }

    public override bool CanUseItem(Player player) =>
        (player.ZoneOverworldHeight || player.ZoneSkyHeight) &&
        !NPC.AnyNPCs(ModContent.NPCType<CinderWyrm>()) && !NPC.AnyNPCs(ModContent.NPCType<BlightWyrm>()) &&
        !NPC.AnyNPCs(ModContent.NPCType<WeaveWyrm>());

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return true;
        int type = ModContent.NPCType<CinderWyrm>();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: type);
        else
            NPC.SpawnOnPlayer(player.whoAmI, type);
        return true;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient(ItemID.LunarBar, 10)
        .AddIngredient(ItemID.Ectoplasm, 15)
        .AddIngredient(ItemID.FragmentSolar, 8)
        .AddIngredient(ItemID.FragmentVortex, 8)
        .AddIngredient(ItemID.FragmentNebula, 8)
        .AddIngredient(ItemID.FragmentStardust, 8)
        .AddTile(TileID.LunarCraftingStation)
        .Register();
}
