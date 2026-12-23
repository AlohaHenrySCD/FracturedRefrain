using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Accessories;

public sealed class RabbitCufflink : ModItem
{
    private const int Range = 30 * 16;

    // The very same brass button the gentleman fired at the players.
    public override string Texture => "FracturedRefrain/Content/Projectiles/RabbitButton";
    public override string LocalizationCategory => "RabbitCufflink.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 20;
        Item.accessory = true;
        Item.rare = ItemRarityID.Green;
        Item.value = Item.sellPrice(silver: 30);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetDamage(DamageClass.Generic) += 0.06f;
        player.moveSpeed += 0.08f;

        // Read the same synchronized slots on both sides. Another player's
        // UpdateAccessory may not have run yet this tick.
        if (!player.active || player.dead || player.ghost || !Wearing(player))
            return;
        foreach (Player other in Main.ActivePlayers)
        {
            if (other.whoAmI == player.whoAmI || other.dead || other.ghost ||
                player.InOpposingTeam(other) || player.DistanceSQ(other.Center) > Range * Range || !Wearing(other))
                continue;

            player.statDefense += 2;
            break;
        }
    }

    private bool Wearing(Player player)
    {
        for (int slot = 3; slot < 10; slot++)
            if (player.IsItemSlotUnlockedAndUsable(slot) &&
                player.armor[slot] is { IsAir: false } accessory && accessory.type == Type)
                return true;
        return false;
    }
}
