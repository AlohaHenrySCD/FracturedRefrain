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

internal abstract class CityBlock : ModTile
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = this is not CurtainGlassTile;
        Main.tileLighted[Type] = false;
        AddMapEntry(new Color(164, 184, 198), CreateMapEntryName());
    }
}

internal abstract class Furniture(int width, int height) : ModTile
{
    public override string LocalizationCategory => "SteelShudder";
    private bool Light => this is PendantLightTile or StreetLampTile or ShopSignTile;
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        Main.tileLavaDeath[Type] = true;
        AddMapEntry(new Color(154, 191, 193), CreateMapEntryName());
        var data = TileObjectData.newTile;
        data.CopyFrom(this is CityBedTile ? TileObjectData.Style4x2 : TileObjectData.Style1x1);
        data.Width = width;
        data.Height = height;
        data.CoordinateHeights = new int[height];
        System.Array.Fill(data.CoordinateHeights, 16);
        data.StyleHorizontal = true;
        data.Origin = new Point16((width - 1) / 2, height - 1);
        data.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, width, 0);
        if (this is PendantLightTile or ShopSignTile or AirConditionerTile)
        {
            data.AnchorBottom = AnchorData.Empty;
            data.Origin = new Point16(width / 2, 0);
            if (this is PendantLightTile)
                data.AnchorTop = new AnchorData(AnchorType.SolidTile | AnchorType.SolidSide, 1, width / 2);
            else data.AnchorWall = true;
        }
        if (Light)
        {
            Main.tileLighted[Type] = true;
            AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
            // Two horizontal banks are the on/off frames of a single item style.
            data.StyleMultiplier = data.StyleWrapLimit = 2;
        }
        if (this is OfficeDeskTile or FoldingTableTile)
        {
            Main.tileSolidTop[Type] = Main.tileTable[Type] = true;
            AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);
            AdjTiles = [TileID.Tables];
        }
        if (this is Seat or CityBedTile)
            AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
        if (this is Seat)
        {
            TileID.Sets.CanBeSatOnForNPCs[Type] = TileID.Sets.CanBeSatOnForPlayers[Type] = true;
            AdjTiles = [TileID.Chairs];
            if (this is OfficeChairTile)
            {
                data.StyleWrapLimit = data.StyleMultiplier = 2;
                data.Direction = TileObjectDirection.PlaceLeft;
                TileObjectData.newAlternate.CopyFrom(data);
                TileObjectData.newAlternate.Direction = TileObjectDirection.PlaceRight;
                TileObjectData.addAlternate(1);
            }
        }
        if (this is CityBedTile)
        {
            TileID.Sets.IsValidSpawnPoint[Type] = TileID.Sets.CanBeSleptIn[Type] = true;
            AdjTiles = [TileID.Beds];
        }
        TileObjectData.addTile(Type);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Light && Main.tile[i, j].TileFrameX < width * 18)
            (r, g, b) = this is ShopSignTile ? (.3f, .8f, .96f) : (.95f, .78f, .56f);
    }

    public override void HitWire(int i, int j)
    {
        if (!Light || Main.netMode == NetmodeID.MultiplayerClient) return;
        Tile t = Main.tile[i, j];
        int left = i - t.TileFrameX / 18 % width, top = j - t.TileFrameY / 18;
        short delta = (short)(t.TileFrameX < width * 18 ? width * 18 : -width * 18);
        for (int x = left; x < left + width; x++)
        for (int y = top; y < top + height; y++)
        {
            Wiring.SkipWire(x, y);
            Tile tile = Main.tile[x, y];
            tile.TileFrameX += delta;
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, left, top, width, height);
    }
}

internal abstract class Seat(int width) : Furniture(width, 2)
{
    public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
    {
        Tile tile = Main.tile[i, j];
        info.TargetDirection = this is OfficeChairTile ? tile.TileFrameX == 0 ? -1 : 1 : info.RestingEntity.direction;
        info.AnchorTilePosition = new Point(i, tile.TileFrameY == 0 ? j + 1 : j);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        settings.player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance);
    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server ||
            !Main.LocalPlayer.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance))
            return false;
        Main.LocalPlayer.sitting.SitDown(Main.LocalPlayer, i, j);
        return true;
    }
}
