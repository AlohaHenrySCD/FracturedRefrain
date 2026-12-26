using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortBedTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(72, 142, 150));
        TileID.Sets.CanBeSleptIn[Type] = TileID.Sets.IsValidSpawnPoint[Type] = true;
        TileID.Sets.InteractibleByNPCs[Type] = true;
        AdjTiles = [TileID.Beds];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
        Fixture(4, 2, FixtureMount.Floor, mirrored: true);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override void ModifySmartInteractCoords(ref int width, ref int height, ref int frameWidth, ref int frameHeight, ref int extraY)
        => width = height = 2;

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Player player = Main.LocalPlayer;
        if (!Player.IsHoveringOverABottomSideOfABed(i, j))
        {
            if (player.IsWithinSnappngRangeToTile(i, j, PlayerSleepingHelper.BedSleepingMaxDistance))
            {
                player.GamepadEnableGrappleCooldown();
                player.sleeping.StartSleeping(player, i, j);
            }
            return true;
        }

        Tile tile = Main.tile[i, j];
        int x = i - tile.TileFrameX / 18 % 4 + (tile.TileFrameX < 72 ? 2 : 1);
        int y = j + 2 - tile.TileFrameY / 18;
        player.FindSpawn();
        if (player.SpawnX == x && player.SpawnY == y)
        {
            player.RemoveSpawn();
            Main.NewText(Language.GetTextValue("Game.SpawnPointRemoved"), 255, 240, 20);
        }
        else if (Player.CheckSpawn(x, y))
        {
            player.ChangeSpawn(x, y);
            Main.NewText(Language.GetTextValue("Game.SpawnPointSet"), 255, 240, 20);
        }
        return true;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = Player.IsHoveringOverABottomSideOfABed(i, j)
            ? ModContent.ItemType<PortBedItem>() : ItemID.SleepingIcon;
    }
}
