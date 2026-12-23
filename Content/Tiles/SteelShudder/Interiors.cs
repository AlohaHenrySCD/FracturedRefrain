using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.SteelShudder;

internal sealed class CityStoneTile : CityBlock;
internal sealed class PavingBrickTile : CityBlock;
internal sealed class WhitePanelTile : CityBlock;
internal sealed class CurtainGlassTile : CityBlock;

internal sealed class OfficeDeskTile() : Furniture(3, 2);
internal sealed class FoldingTableTile() : Furniture(3, 2);
internal sealed class PendantLightTile() : Furniture(3, 3);
internal sealed class StreetLampTile() : Furniture(2, 5);
internal sealed class ShopSignTile() : Furniture(3, 2);
internal sealed class AirConditionerTile() : Furniture(3, 2);
internal sealed class BougainvilleaTile() : Furniture(3, 2);
internal sealed class OfficeChairTile() : Seat(1);
internal sealed class CitySofaTile() : Seat(3);

internal sealed class CityBedTile() : Furniture(4, 2)
{
    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;
    public override void ModifySmartInteractCoords(ref int width, ref int height, ref int frameWidth, ref int frameHeight, ref int extraY)
        => width = height = 2;

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Player player = Main.LocalPlayer;
        Tile tile = Main.tile[i, j];
        if (!Player.IsHoveringOverABottomSideOfABed(i, j))
        {
            if (player.IsWithinSnappngRangeToTile(i, j, PlayerSleepingHelper.BedSleepingMaxDistance))
                player.sleeping.StartSleeping(player, i, j);
            return true;
        }
        int x = i - tile.TileFrameX / 18 + (tile.TileFrameX >= 72 ? 5 : 2);
        int y = j + 2 - tile.TileFrameY / 18;
        player.FindSpawn();
        if (player.SpawnX == x && player.SpawnY == y)
        {
            player.RemoveSpawn();
            Main.NewText(Language.GetTextValue("Game.SpawnPointRemoved"), Color.Gold);
        }
        else if (Player.CheckSpawn(x, y))
        {
            player.ChangeSpawn(x, y);
            Main.NewText(Language.GetTextValue("Game.SpawnPointSet"), Color.Gold);
        }
        return true;
    }
}
