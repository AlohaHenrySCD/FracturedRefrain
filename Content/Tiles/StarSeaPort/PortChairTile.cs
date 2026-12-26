using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortChairTile : PortTile
{
    public override void SetStaticDefaults()
    {
        TileID.Sets.CanBeSatOnForNPCs[Type] = TileID.Sets.CanBeSatOnForPlayers[Type] = true;
        AdjTiles = [TileID.Chairs];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
        Furniture(new Color(168, 114, 75));

        Fixture(1, 2, FixtureMount.Floor, mirrored: true);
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
        player.cursorItemIconID = ModContent.ItemType<PortChairItem>();
        player.cursorItemIconReversed = Main.tile[i, j].TileFrameX == 0;
    }
}
