using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Placeable;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class SketchChairTile : NotebookFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileID.Sets.CanBeSatOnForNPCs[Type] = TileID.Sets.CanBeSatOnForPlayers[Type] = true;
        TileID.Sets.HasOutlines[Type] = true;
        AdjTiles = [TileID.Chairs];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
        AddMapEntry(new Color(242, 235, 220), CreateMapEntryName());

        TileObjectData data = FurnitureData(TileObjectData.Style1x2);
        data.CoordinateHeights = [16, 18];
        data.CoordinatePaddingFix = new Point16(0, 2);
        data.StyleWrapLimit = data.StyleMultiplier = 2;
        data.Direction = TileObjectDirection.PlaceLeft;
        TileObjectData.newAlternate.CopyFrom(data);
        TileObjectData.newAlternate.Direction = TileObjectDirection.PlaceRight;
        TileObjectData.addAlternate(1);
        TileObjectData.addTile(Type);
    }

    public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
    {
        Tile tile = Main.tile[i, j];
        info.TargetDirection = tile.TileFrameX == 0 ? -1 : 1;
        info.AnchorTilePosition = new Point(i, tile.TileFrameY == 0 ? j + 1 : j);
    }

    private static bool InReach(Player player, int i, int j) =>
        player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance);

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        InReach(settings.player, i, j);

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server || !InReach(Main.LocalPlayer, i, j))
            return false;
        Player player = Main.LocalPlayer;
        player.GamepadEnableGrappleCooldown();
        player.sitting.SitDown(player, i, j);
        return true;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        if (!InReach(player, i, j))
            return;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ModContent.ItemType<SketchChair>();
        player.cursorItemIconReversed = Main.tile[i, j].TileFrameX == 0;
    }
}
