using FracturedRefrain.Common.SeaStation;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;

namespace FracturedRefrain.Content.SeaStation;

public sealed class SeaBench : SeaFixture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileID.Sets.CanBeSatOnForPlayers[Type] = true;
    }

    public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
    {
        Tile tile = Main.tile[i, j];
        int column = tile.TileFrameX / 18;
        info.AnchorTilePosition = new Point(i - column + (column < 4 ? 2 : 5), j + 2 - tile.TileFrameY / 18);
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
