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
    private const int Width = 96, Height = 40;
    internal int Left { get; }
    internal int Top { get; }

    internal StarSeaPortPrototypeBuilder(Player player)
    {
        Point feet = player.Bottom.ToTileCoordinates();
        Left = feet.X + (player.direction > 0 ? 2 : -Width - 1);
        Top = feet.Y - Height + 9; // Keep the shop ridge flag at local y=0.
    }

    private StarSeaPortPrototypeBuilder(Point hall) => (Left, Top) = (hall.X, hall.Y);

    private static bool SiteClear(Rectangle site, bool empty)
    {
        if (!WorldGen.InWorld(site.Left, site.Top, 15) || !WorldGen.InWorld(site.Right, site.Bottom, 15))
            return false;

        Rectangle bounds = new(site.Left * 16, site.Top * 16, site.Width * 16, site.Height * 16);
        foreach (Player other in Main.ActivePlayers)
            if (bounds.Intersects(other.Hitbox))
                return false;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.townNPC && bounds.Intersects(npc.Hitbox))
                return false;

        for (int x = site.Left; x < site.Right; x++)
            for (int y = site.Top; y < site.Bottom; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.WallType != WallID.None || t.LiquidAmount != 0 || t.HasActuator || t.RedWire || t.BlueWire
                    || t.GreenWire || t.YellowWire || t.TileColor != PaintID.None)
                    return false;
                if (!t.HasTile)
                    continue;
                if (empty)
                    return false;
                if (t.TileType is TileID.Plants or TileID.Plants2)
                    continue;
                if (y < site.Bottom - 4 || t.TileType is not (TileID.Grass or TileID.Dirt or TileID.Stone
                    or TileID.Sand or TileID.SnowBlock or TileID.ClayBlock or TileID.Mud or TileID.JungleGrass or TileID.HallowedGrass))
                    return false;
            }
        return true;
    }

    private Point FindHall()
    {
        // Search to either side, beyond the street camera, leaving an empty moat.
        for (int distance = 160; distance < Main.maxTilesX; distance += 48)
            foreach (int sign in new[] { 1, -1 })
                for (int y = 55; y <= 73 && y + 24 < Main.worldSurface; y += 9)
                {
                    Point origin = new(Left + 26 + sign * distance, y);
                    if (SiteClear(new Rectangle(origin.X - 2, y - 2, 48, 26), empty: true))
                        return origin;
                }
        return Point.Zero;
    }

    internal bool TryBuild(out int homes)
    {
        homes = 0;
        Rectangle street = new(Left, Top - 9, Width, Height);
        if (Main.netMode == NetmodeID.MultiplayerClient || !SiteClear(street, empty: false))
            return false;
        Point hall = FindHall();
        if (hall == Point.Zero)
            return false;
        var site = new PortSite(new Point(Left, Top), hall);
        var interior = new StarSeaPortPrototypeBuilder(hall);
        for (int i = street.Left; i < street.Right; i++)
            for (int j = street.Top; j < street.Bottom; j++)
                Main.tile[i, j].ClearEverything();

        BuildQuay();
        BuildShop();
        BuildResidence();
        BuildRoof();
        BuildArcade();
        BuildTower();
        interior.BuildHall();
        FrameAndSend(street);
        FrameAndSend(site.Inside);
        StarSeaPortProtoWorldSystem.Sites.Add(site);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        if (Suitable(28, 23))
            homes++;
        if (Suitable(28, 14))
            homes++;
        if (interior.Suitable(31, 6))
            homes++;
        return true;
    }

    private static void FrameAndSend(Rectangle area)
    {
        for (int i = area.Left; i < area.Right; i++)
            for (int j = area.Top; j < area.Bottom; j++)
            {
                WorldGen.SquareTileFrame(i, j);
                WorldGen.SquareWallFrame(i, j);
            }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, area.Left - 1, area.Top - 1, area.Width + 2, area.Height + 2);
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
        Block<PortLimestoneBlock>(4, 27, 89);
        Block<PortQuayStoneBlock>(4, 28, 89, 3);
        for (int i = 0; i < 4; i++)
        {
            Block<PortLimestoneBlock>(i, 30 - i, 1, 1, SlopeDownRight);

            Block<PortQuayStoneBlock>(i, 31 - i, 1, i);
            if (i < 3)
            {
                Block<PortLimestoneBlock>(95 - i, 29 - i, 1, 1, SlopeDownLeft);
                Block<PortQuayStoneBlock>(95 - i, 30 - i, 1, i + 1);
            }
        }
        foreach (int x in new[] { 8, 24, 39, 53, 64, 74, 87 })
        {
            Wall<PortQuayDrainWall>(x, 28, 3, 3);
            for (int i = x; i < x + 3; i++)
                for (int j = 28; j < 31; j++)
                    ClearBlock(i, j);
        }
        foreach (int x in new[] { 16, 33, 48, 60, 70, 81, 91 })
        {
            ClearBlock(x, 28);
            ClearBlock(x, 29);
            Wall<PortRecessStoneWall>(x, 28, 1, 2);
            Decor<PortHarborLantern>(x, 28);
        }

        Wall<PortBalustradeWall>(84, 25, 9, 2);
        Decor<PortStreetLamp>(85, 23);
        Decor<PortCrateTile>(87, 25);
        Decor<PortCrateTile>(89, 25);
        Decor<PortStreetLamp>(92, 23);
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
        Block<PortLimestoneBlock>(45, 10, 1, 4);
        Block<PortCorniceTrimBlock>(45, 14);
        Decor<PortDoorClosed>(45, 15);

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
    }

    private void BuildArcade()
    {
        // Two springers and a shallow crown. The narrowest passage is four tiles high.
        Block<PortTimberBeamBlock>(51, 18, 10);
        Wall<PortBalustradeWall>(46, 16, 15, 2);
        Block<PortCorniceTrimBlock>(51, 19, 8);
        foreach (int x in new[] { 51, 58 })
        {
            Block<PortLimestoneBlock>(x, 20, 1, 2);
            Wall<PortTimberWall>(x, 22, 1, 5);
        }
        Block<PortLimestoneBlock>(52, 20);
        Block<PortCorniceTrimBlock>(51, 21, 2);
        Block<PortLimestoneBlock>(53, 20, 1, 1, SlopeUpLeft);
        Block<PortLimestoneBlock>(57, 20);
        Block<PortCorniceTrimBlock>(57, 21, 2);
        Block<PortLimestoneBlock>(56, 20, 1, 1, SlopeUpRight);
        Decor<PortHarborLantern>(54, 20);
        Decor<PortBannerTile>(55, 20);
        Decor<PortStreetLamp>(49, 14);
        Decor<PortStreetLamp>(58, 14);
        Decor<PortStarVineTile>(46, 10);
        Decor<PortBracketTile>(51, 22);
        Decor<PortBracketTile>(57, 22, 1);
    }

    private void BuildTower()
    {
        // Open street arcade. The two outer doorways stay clear even with cargo.
        Block<PortTimberBeamBlock>(59, 18, 24);
        Wall<PortPlasterWall>(59, 19, 24, 8);
        Wall<PortRecessStoneWall>(59, 19, 24, 1);
        Wall<PortTimberWall>(59, 26, 24, 1);
        foreach (int x in new[] { 61, 79, 82 })
        {
            Block<PortLimestoneBlock>(x, 19, 1, 4);
            Block<PortCorniceTrimBlock>(x, 23);
            Wall<PortTimberWall>(x, 24, 1, 3);
        }
        // The west eave overhangs the end of the public arcade.
        Wall<PortRecessStoneWall>(59, 19, 2, 8);
        Decor<PortStarVineTile>(59, 19);
        Wall<PortRecessStoneWall>(67, 19, 7, 8);
        foreach (int x in new[] { 67, 73 })
        {
            Block<PortTimberBeamBlock>(x, 19, 1, 3);
            Wall<PortTimberWall>(x, 22, 1, 5);
        }
        foreach (int x in new[] { 63, 75 })
        {
            Wall<PortArchWindowWall>(x, 22, 3, 4);
            Decor<PortAwningTile>(x, 20);
            Decor<PortCrateTile>(x, 25);
        }
        Decor<PortBracketTile>(68, 19);
        Decor<PortBracketTile>(71, 19, 1);
        Decor<PortBannerTile>(70, 19);
        foreach (int x in new[] { 62, 66, 74, 78 })
            Decor<PortHarborLantern>(x, 19);
        Decor<PortPortalDoorTile>(69, 23);

        Block<PortTimberBeamBlock>(60, 9, 21);
        Wall<PortPlasterWall>(62, 10, 17, 8);
        Wall<PortRecessStoneWall>(62, 10, 17, 1);
        Wall<PortTimberWall>(62, 17, 17, 1);
        Block<PortLimestoneBlock>(61, 10, 1, 5);
        Decor<PortDoorClosed>(61, 15);
        Block<PortLimestoneBlock>(79, 10, 1, 8);
        Wall<PortRecessStoneWall>(68, 10, 5, 8);
        foreach (int x in new[] { 63, 77 })
        {
            Wall<PortTimberWall>(x, 10, 1, 8);
            Block<PortCorniceTrimBlock>(x - 1, 9, 3);
        }
        Wall<PortArchWindowWall>(64, 12, 3, 4);
        Wall<PortArchWindowWall>(74, 12, 3, 4);
        Decor<PortBracketTile>(62, 10);
        Decor<PortBracketTile>(77, 10, 1);
        Decor<PortBannerTile>(80, 10);
        Decor<PortBannerTile>(70, 10);
        Decor<PortHarborLantern>(67, 10);
        Decor<PortHarborLantern>(73, 10);
        Decor<PortPortalDoorTile>(69, 14);
        Wall<PortBalustradeWall>(80, 16, 3, 2);

        // Stargazing loggia with open sides and a small covered central bay.
        Block<PortTimberBeamBlock>(62, 0, 17);
        Wall<PortBalustradeWall>(61, 7, 19, 2);
        Wall<PortRecessStoneWall>(68, 1, 5, 8);
        foreach (int x in new[] { 63, 77 })
        {
            Block<PortLimestoneBlock>(x, 1, 1, 2);
            Block<PortCorniceTrimBlock>(x, 3);
            Wall<PortTimberWall>(x, 4, 1, 5);
        }
        foreach (int x in new[] { 67, 73 })
            Wall<PortTimberWall>(x, 1, 1, 8);
        Wall<PortArchWindowWall>(69, 1, 3, 3);
        Decor<PortPortalDoorTile>(69, 5);
        Decor<PortBracketTile>(64, 1);
        Decor<PortBracketTile>(75, 1, 1);
        Decor<PortHarborLantern>(66, 1);
        Decor<PortHarborLantern>(74, 1);
        Decor<PortBannerTile>(62, 1);
        Decor<PortBannerTile>(78, 1);
        Decor<PortBannerTile>(60, 10);
        Block<PortTealShingleBlock>(62, -1, 17);
        Block<PortTealShingleBlock>(67, -5, 7);
        for (int i = 0; i < 4; i++)
        {
            Block<PortTealShingleBlock>(66 - i, -5 + i, 1, 1, SlopeDownRight);
            Block<PortTealShingleBlock>(74 + i, -5 + i, 1, 1, SlopeDownLeft);
            Block<PortTealShingleBlock>(66 - i, -4 + i);
            Block<PortTealShingleBlock>(74 + i, -4 + i);
            if (i < 3)
                Wall<PortTealRoofWall>(67 - i, -4 + i, 7 + 2 * i, 1);
        }
        Decor<PortStreetLamp>(70, -9);
        Decor<PortBannerTile>(68, -8, 1);
    }

    private void BuildHall()
    {
        Block<PortQuayStoneBlock>(0, 0, 44, 2);
        Block<PortQuayStoneBlock>(0, 20, 44, 2);
        Block<PortQuayStoneBlock>(0, 2, 2, 18);
        Block<PortQuayStoneBlock>(42, 2, 2, 18);
        Wall<PortPlasterWall>(2, 2, 40, 18);
        Wall<PortTimberWall>(2, 2, 40, 1);
        Wall<PortTimberWall>(2, 19, 40, 1);
        Wall<PortRecessStoneWall>(2, 3, 10, 17);
        Block<PortTimberBeamBlock>(2, 10, 2);
        Block<PortStairPlatform>(5, 10, 8);
        Block<PortTimberBeamBlock>(13, 10, 29);
        Block<PortTimberBeamBlock>(9, 15, 3);
        for (int i = 0; i < 5; i++)
        {
            Block<PortStairPlatform>(4 + i, 19 - i, 1, 1, SlopeDownRight);
            Block<PortStairPlatform>(8 - i, 14 - i, 1, 1, SlopeDownLeft);
        }
        Wall<PortArchWindowWall>(5, 4, 3, 5);
        // Opaque wainscoting keeps the sky out of the gallery.
        Wall<PortTimberWall>(12, 9, 11, 1);
        Wall<PortTimberWall>(12, 3, 1, 17);
        Decor<PortHarborLantern>(4, 2);
        Decor<PortHarborLantern>(10, 2);
        Decor<PortHarborLantern>(10, 16);
        Decor<PortCrateTile>(13, 18);
        Decor<PortCrateTile>(15, 18);

        // Closed guest room above the long table.
        Block<PortLimestoneBlock>(23, 2, 1, 5);
        Decor<PortDoorClosed>(23, 7);
        Wall<PortTimberWall>(24, 9, 18, 1);
        foreach (int x in new[] { 16, 26, 31 })
            Wall<PortArchWindowWall>(x, 4, 3, 4);
        Wall<PortRecessStoneWall>(37, 3, 3, 7);
        Decor<PortBannerTile>(38, 2);
        foreach (int x in new[] { 14, 21, 30, 35 })
            Decor<PortHarborLantern>(x, 2);
        Decor<PortStarVineTile>(19, 2);
        Decor<PortBracketTile>(24, 2);
        Decor<PortBracketTile>(40, 2, 1);
        Decor<PortTableTile>(31, 8);
        Decor<PortChairTile>(30, 8, 1);
        Decor<PortChairTile>(34, 8);
        Decor<PortShadowArchTile>(37, 6);

        Wall<PortRecessStoneWall>(18, 11, 7, 9);
        Wall<PortArchWindowWall>(27, 12, 3, 6);
        Wall<PortArchWindowWall>(34, 12, 3, 6);
        foreach (int x in new[] { 17, 25, 32, 38 })
        {
            Block<PortTimberBeamBlock>(x, 11, 1, 2);
            Wall<PortTimberWall>(x, 13, 1, 7);
        }
        Decor<PortBracketTile>(18, 11);
        Decor<PortBracketTile>(23, 11, 1);
        Decor<PortBracketTile>(26, 11);
        Decor<PortBracketTile>(36, 11, 1);
        Decor<PortPortalDoorTile>(20, 16);
        Decor<PortBannerTile>(21, 11);
        foreach (int x in new[] { 15, 20, 22, 30, 33, 40 })
            Decor<PortHarborLantern>(x, 11);
        Decor<PortTableTile>(28, 18);
        Decor<PortTableTile>(31, 18);
        Decor<PortTableTile>(34, 18);
        Decor<PortChairTile>(27, 18, 1);
        Decor<PortChairTile>(37, 18);
        Decor<PortShadowArchTile>(39, 16);
    }
}
