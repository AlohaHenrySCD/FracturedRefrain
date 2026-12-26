using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using static Terraria.ID.SlopeType;

namespace FracturedRefrain.Common.StarSeaPort;

internal sealed class StarSeaPortPrototypeBuilder
{
    private const int Width = 70, Height = 31;
    internal int Left { get; }
    internal int Top { get; }

    internal StarSeaPortPrototypeBuilder(Player player)
    {
        Point feet = player.Bottom.ToTileCoordinates();
        Left = feet.X + (player.direction > 0 ? 2 : -Width - 1);
        Top = feet.Y - Height;
    }

    private bool SiteClear()
    {
        if (!WorldGen.InWorld(Left, Top, 15) || !WorldGen.InWorld(Left + Width, Top + Height, 15))
            return false;

        Rectangle bounds = new(Left * 16, Top * 16, Width * 16, Height * 16);
        foreach (Player other in Main.ActivePlayers)
            if (bounds.Intersects(other.Hitbox))
                return false;

        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.townNPC && bounds.Intersects(npc.Hitbox))
                return false;

        for (int x = Left; x < Left + Width; x++)
            for (int y = Top; y < Top + Height; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.WallType != WallID.None || t.LiquidAmount != 0 || t.HasActuator || t.RedWire || t.BlueWire
                    || t.GreenWire || t.YellowWire || t.TileColor != PaintID.None)
                    return false;
                if (!t.HasTile || t.TileType is TileID.Plants or TileID.Plants2)
                    continue;
                // Only shave surface bumps within the four quay courses.
                if (y < Top + Height - 4 || t.TileType is not (TileID.Grass
                    or TileID.Dirt or TileID.Stone or TileID.Sand or TileID.SnowBlock or TileID.ClayBlock
                    or TileID.Mud or TileID.JungleGrass or TileID.HallowedGrass))
                    return false;
            }
        return true;
    }

    internal bool TryBuild(out int homes)
    {
        homes = 0;
        if (Main.netMode == NetmodeID.MultiplayerClient || !SiteClear())
            return false;

        for (int i = Left; i < Left + Width; i++)
            for (int j = Top; j < Top + Height; j++)
                Main.tile[i, j].ClearEverything();

        BuildQuay();
        BuildShop();
        BuildResidence();
        BuildRoof();

        // Finish all multi-tiles before the first anchor checks. Square framing also
        // updates the one-tile border on either side of the plot.
        for (int i = Left; i < Left + Width; i++)
            for (int j = Top; j < Top + Height; j++)
            {
                WorldGen.SquareTileFrame(i, j);
                WorldGen.SquareWallFrame(i, j);
            }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, Left - 1, Top - 1, Width + 2, Height + 2);
        if (Suitable(28, 23))
            homes++;
        if (Suitable(28, 14))
            homes++;
        return true;
    }

    private bool Suitable(int x, int y)
    {
        if (!WorldGen.StartRoomCheck(Left + x, Top + y) || !WorldGen.RoomNeeds(NPCID.Guide))
            return false;
        WorldGen.ScoreRoom(-1, NPCID.Guide);
        return WorldGen.hiScore > 0;
    }

    private void Wall<T>(int x, int y, int width, int height) where T : ModWall
    {
        ushort type = (ushort)ModContent.WallType<T>();
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                Tile t = Main.tile[Left + x + dx, Top + y + dy];
                t.WallType = type;
            }
    }

    private void Block<T>(int x, int y, int width = 1, int height = 1, SlopeType slope = Solid) where T : ModTile
    {
        ushort type = (ushort)ModContent.TileType<T>();
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                Tile t = Main.tile[Left + x + dx, Top + y + dy];
                t.ResetToType(type);
                t.Slope = slope;
            }
    }

    // All port objects have a 16px cell + 2px gutter and horizontal alternates.
    private void Decor<T>(int x, int y, int alternate = 0) where T : ModTile
    {
        ushort type = (ushort)ModContent.TileType<T>();
        TileObjectData data = TileObjectData.GetTileData(type, 0);
        for (int dx = 0; dx < data.Width; dx++)
            for (int dy = 0; dy < data.Height; dy++)
            {
                Tile t = Main.tile[Left + x + dx, Top + y + dy];
                t.ResetToType(type);
                t.TileFrameX = (short)((data.Width * alternate + dx) * 18);
                t.TileFrameY = (short)(dy * 18);
            }
    }

    private void BuildQuay()
    {
        Block<PortLimestoneBlock>(4, 27, 62);
        Block<PortQuayStoneBlock>(4, 28, 62, 3);
        for (int i = 0; i < 4; i++)
        {
            Block<PortLimestoneBlock>(i, 30 - i, 1, 1, SlopeDownRight);
            Block<PortLimestoneBlock>(69 - i, 30 - i, 1, 1, SlopeDownLeft);
            Block<PortQuayStoneBlock>(i, 31 - i, 1, i);
            Block<PortQuayStoneBlock>(69 - i, 31 - i, 1, i);
        }
        foreach (int x in new[] { 8, 24, 39, 56 })
        {
            Wall<PortQuayDrainWall>(x, 28, 3, 3);
            for (int i = x; i < x + 3; i++)
                for (int j = 28; j < 31; j++)
                    ClearBlock(i, j);
        }
        foreach (int x in new[] { 16, 33, 48, 62 })
        {
            ClearBlock(x, 28);
            ClearBlock(x, 29);
            Wall<PortRecessStoneWall>(x, 28, 1, 2);
            Decor<PortHarborLantern>(x, 28);
        }

        // The uninterrupted run from x=51 to 65 is the expansion plot.
        Wall<PortBalustradeWall>(52, 25, 13, 2);
        Decor<PortStreetLamp>(53, 23);
        Decor<PortCrateTile>(55, 25);
        Decor<PortCrateTile>(57, 25);
        Decor<PortStreetLamp>(64, 23);
    }

    private void ClearBlock(int x, int y) => Main.tile[Left + x, Top + y].ClearTile();

    private void BuildShop()
    {
        // Nine walkable steps to the open terrace. Keep x=13 clear at street level.
        for (int i = 0; i < 9; i++)
        {
            Wall<PortRecessStoneWall>(5 + i, 26 - i, 1, i + 1);
            Block<PortStairPlatform>(5 + i, 26 - i, 1, 1, SlopeDownRight);
            Wall<PortBalustradeWall>(5 + i, 24 - i, 1, 2);
        }
        Wall<PortTimberWall>(9, 22, 1, 5);
        Wall<PortTimberWall>(13, 19, 1, 8);
        Decor<PortShadowArchTile>(10, 23);
        Decor<PortStreetLamp>(4, 23);

        // The shop, hall and cargo bay share a single continuous NPC room.
        Block<PortTimberBeamBlock>(14, 18, 38);
        Wall<PortPlasterWall>(15, 19, 35, 8);
        Wall<PortRecessStoneWall>(15, 19, 35, 1);
        Wall<PortTimberWall>(15, 26, 35, 1);
        foreach (int x in new[] { 14, 50 })
        {
            Block<PortLimestoneBlock>(x, 19, 1, 4);
            Block<PortCorniceTrimBlock>(x, 23);
            Decor<PortDoorClosed>(x, 24);
        }

        // Carry both upper walls through the beam down to the quay. The lower
        // four cells of each pier are passable, with a timber post behind them.
        foreach (int x in new[] { 21, 45 })
        {
            Block<PortLimestoneBlock>(x, 18, 1, 4);
            Block<PortCorniceTrimBlock>(x, 22);
            Wall<PortTimberWall>(x, 23, 1, 4);
            Block<PortCorniceTrimBlock>(x - 1, 27, 3);
            Block<PortQuayStoneBlock>(x, 27);
        }
        foreach (int x in new[] { 30, 36 })
        {
            Block<PortTimberBeamBlock>(x, 19, 1, 2);
            Wall<PortTimberWall>(x, 21, 1, 6);
        }

        // Street counter tucked under the terrace.
        Wall<PortArchWindowWall>(16, 23, 3, 3);
        Decor<PortAwningTile>(15, 21);
        Decor<PortAwningTile>(18, 21);
        Decor<PortHarborLantern>(17, 19);
        Decor<PortBracketTile>(19, 19, 1);
        Decor<PortTableTile>(16, 25);
        Decor<PortCrateTile>(19, 25);

        // Central arcade on the same axis as the high window and dormer.
        Wall<PortRecessStoneWall>(31, 20, 5, 7);
        Wall<PortArchWindowWall>(24, 21, 3, 4);
        Wall<PortArchWindowWall>(39, 21, 3, 4);
        Decor<PortShadowArchTile>(32, 23);
        Decor<PortBannerTile>(33, 19);
        Decor<PortBracketTile>(22, 19);
        Decor<PortBracketTile>(43, 19, 1);
        foreach (int x in new[] { 27, 31, 35, 39 })
            Decor<PortHarborLantern>(x, 19);
        Decor<PortTableTile>(25, 25);
        Decor<PortChairTile>(24, 25, 1);
        Decor<PortChairTile>(28, 25);
        Decor<PortCrateTile>(40, 25);
        Decor<PortCrateTile>(42, 25);

        Wall<PortRecessStoneWall>(46, 20, 4, 7);
        Decor<PortStarVineTile>(46, 19);
        Decor<PortHarborLantern>(49, 19);
        Decor<PortCrateTile>(46, 25);
    }

    private void BuildResidence()
    {
        // The left shop roof doubles as a seven-tile open terrace.
        Wall<PortBalustradeWall>(14, 16, 7, 2);
        Decor<PortStreetLamp>(15, 14);
        Decor<PortCrateTile>(18, 16);
        Block<PortLimestoneBlock>(21, 10, 1, 4);
        Block<PortCorniceTrimBlock>(21, 14);
        Decor<PortDoorClosed>(21, 15);
        Block<PortLimestoneBlock>(45, 10, 1, 8);

        Wall<PortPlasterWall>(22, 10, 23, 8);
        Wall<PortRecessStoneWall>(22, 10, 23, 1);
        Wall<PortTimberWall>(22, 17, 23, 1);
        foreach (int x in new[] { 30, 36 })
            Wall<PortTimberWall>(x, 10, 1, 8);
        Wall<PortArchWindowWall>(24, 12, 3, 3);
        Wall<PortArchWindowWall>(32, 11, 3, 5);
        Wall<PortRecessStoneWall>(39, 14, 3, 4);
        Decor<PortShadowArchTile>(39, 14);
        Decor<PortTableTile>(32, 16);
        Decor<PortChairTile>(31, 16, 1);
        Decor<PortChairTile>(35, 16);
        Decor<PortBracketTile>(22, 10);
        Decor<PortBracketTile>(43, 10, 1);
        Decor<PortBannerTile>(40, 10);
        Decor<PortStarVineTile>(19, 10);
        Decor<PortStarVineTile>(37, 10);
        foreach (int x in new[] { 28, 31, 35, 42 })
            Decor<PortHarborLantern>(x, 10);
    }

    private void BuildRoof()
    {
        // Six courses above the timber plate. Both eaves project two tiles
        // beyond the masonry, and the stepped hips use the same 1:1 pitch.
        Block<PortTimberBeamBlock>(19, 9, 29);
        Block<PortTealShingleBlock>(19, 8, 11);
        Block<PortTealShingleBlock>(37, 8, 11);
        Block<PortTealShingleBlock>(24, 3, 19);
        for (int i = 0; i < 5; i++)
        {
            Block<PortTealShingleBlock>(23 - i, 3 + i, 1, 1, SlopeDownRight);
            Block<PortTealShingleBlock>(43 + i, 3 + i, 1, 1, SlopeDownLeft);
            Block<PortTealShingleBlock>(23 - i, 4 + i);
            Block<PortTealShingleBlock>(43 + i, 4 + i);
            if (i < 4)
                Wall<PortTealRoofWall>(24 - i, 4 + i, 19 + 2 * i, 1);
        }
        Decor<PortBannerTile>(33, 0, 1);
        foreach (int x in new[] { 21, 45 })
            Block<PortCorniceTrimBlock>(x - 1, 9, 3);

        // One central dormer, with jambs directly over the two inner posts.
        Block<PortTimberBeamBlock>(33, 4);
        for (int i = 0; i < 3; i++)
        {
            Block<PortTimberBeamBlock>(32 - i, 4 + i, 1, 1, SlopeDownRight);
            Block<PortTimberBeamBlock>(34 + i, 4 + i, 1, 1, SlopeDownLeft);
            Wall<PortRecessStoneWall>(32 - i, 5 + i, 3 + 2 * i, 1);
        }
        Block<PortTimberBeamBlock>(30, 7, 1, 2);
        Block<PortTimberBeamBlock>(36, 7, 1, 2);
        Wall<PortRecessStoneWall>(31, 8, 5, 1);
        Wall<PortArchWindowWall>(32, 6, 3, 3);
        Block<PortCorniceTrimBlock>(31, 9, 5);

        // Lean-to flashed into the right pier. Water sheds away from the hall.
        for (int i = 0; i < 6; i++)
        {
            if (i > 1)
                Wall<PortTealRoofWall>(46, 12 + i, i - 1, 1);
            Block<PortTealShingleBlock>(46 + i, 12 + i, 1, 1, SlopeDownLeft);
            if (i > 0)
                Block<PortTealShingleBlock>(45 + i, 12 + i);
        }
    }
}
