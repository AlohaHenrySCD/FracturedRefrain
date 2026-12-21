using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Items.Placeable;
using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Tools;

public sealed class NeutroniumDismantler : ModItem
{
    private const int ExtraReach = 5;

    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 10;
        Item.tileBoost = ExtraReach;
        Item.autoReuse = true;
        Item.useTurn = true;
        Item.noMelee = true;
    }

    public override bool? UseItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return null;

        int x = Player.tileTargetX;
        int y = Player.tileTargetY;
        if (Main.netMode == NetmodeID.SinglePlayer)
            return TryDismantle(player, x, y);

        if (!CanDismantle(player, x, y))
            return false;

        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)PacketType.NeutroniumDismantle);
        packet.Write((short)x);
        packet.Write((short)y);
        packet.Send();
        return true;
    }

    private static bool CanDismantle(Player player, int x, int y)
    {
        if (!player.active || player.dead || player.CCed || player.noItems ||
            player.HeldItem.type != ModContent.ItemType<NeutroniumDismantler>() ||
            !WorldGen.InWorld(x, y, 1))
            return false;

        // Player.tileRangeX/Y are local statics. Use the same base reach on every peer.
        TileReachCheckSettings reach = new() { OverrideXReach = 5 + ExtraReach, OverrideYReach = 4 + ExtraReach };
        Tile tile = Main.tile[x, y];
        return tile.HasTile && tile.TileType == ModContent.TileType<NeutroniumTile>() &&
            player.IsInTileInteractionRange(x, y, reach);
    }

    internal static bool TryDismantle(Player player, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !CanDismantle(player, x, y))
            return false;

        Tile tile = Main.tile[x, y];
        tile.ClearTile();
        tile.ClearBlockPaintAndCoating();
        WorldGen.SquareTileFrame(x, y);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, x, y, 3);

        Rectangle area = new(x * 16, y * 16, 16, 16);
        Item.NewItem(new EntitySource_TileBreak(x, y), area, ModContent.ItemType<NeutroniumBlock>());
        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Tink, area.Center.ToVector2());
            for (int i = 0; i < 5; i++)
                Dust.NewDust(area.TopLeft(), 16, 16, DustID.Obsidian);
        }
        return true;
    }
}
