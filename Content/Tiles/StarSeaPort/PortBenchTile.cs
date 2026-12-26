using FracturedRefrain.Common.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortBenchTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(168, 114, 75));
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
        TileID.Sets.CanBeSatOnForPlayers[Type] = TileID.Sets.CanBeSatOnForNPCs[Type] = true;
        AdjTiles = [TileID.Benches];
        Fixture(3, 2, FixtureMount.Floor);
    }

    public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
    {
        Tile tile = Main.tile[i, j];
        info.AnchorTilePosition = new Point(i, j + 1 - tile.TileFrameY / 18);
        info.TargetDirection = info.RestingEntity?.direction ?? 1;
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        settings.player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance);

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server ||
            !Main.LocalPlayer.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance))
            return false;
        Main.LocalPlayer.GamepadEnableGrappleCooldown();
        Main.LocalPlayer.sitting.SitDown(Main.LocalPlayer, i, j);
        return true;
    }
}
