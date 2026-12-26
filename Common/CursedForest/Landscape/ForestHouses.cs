using System;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void Walkway()
    {
        // Open a low gallery through the central trunk. Leave the ladder ends
        // projecting above the floor so players can keep holding Up to dismount.
        for (int x = Hollow - 8; x <= Altar + 18; x++)
        {
            if (x > Hollow + 8)
                for (int y = Canopy - 10; y < Canopy; y++)
                    Main.tile[x, y].ClearTile();
            Block(x, Canopy, TileID.Platforms, PaintID.BrownPaint);
            if (x > Hollow + 13 && x < Heart - 32)
                for (int dy = 1; dy <= 2; dy++)
                    Wall(x, Canopy - dy, WallID.RichMahoganyFence);
        }

        const int lodge = Hollow + 98;
        for (int x = Hollow + 16; x < Altar - 20; x += 24)
        {
            if (Math.Abs(x - lodge) > 17)
                Post(x, Canopy, 6);
            if (x < Heart - 35 && Math.Abs(x - lodge) > 17)
                HangingDeck(x);
        }
        Lodge(lodge, Canopy, 12, false);
        Spring();
    }

    private static void HangingDeck(int x, int ceiling = Canopy)
    {
        for (int dx = -7; dx <= 7; dx++)
        {
            if (Math.Abs(dx) == 6)
                for (int dy = 1; dy < 14; dy++)
                    Block(x + dx, ceiling + dy, TileID.WoodenBeam);
            Block(x + dx, ceiling + 14, TileID.Platforms, PaintID.BrownPaint);
        }
        Lantern(x, ceiling + 1);
        Lantern(x, ceiling + 15);
    }

    private static void Spring()
    {
        for (int dx = -14; dx <= 14; dx++)
        {
            int x = Altar + dx;
            int width = Math.Abs(dx);
            int rise = 16 - dx * dx / 28;
            for (int y = Canopy - rise; y <= Canopy + 3; y++)
                Wall(x, y, width >= 11 ? WallID.MarbleBlock :
                    (ushort)ModContent.WallType<PortArchWindowWall>(), PaintID.CyanPaint);
            Block(x, Canopy - rise, TileID.MarbleBlock);
            Block(x, Canopy - rise - 1, (ushort)ModContent.TileType<PortBronzeGiltBlock>());
            if (width is 10 or 13)
                for (int y = Canopy - rise + 1; y < Canopy; y++)
                    Block(x, y, TileID.MarbleColumn);
            for (int dy = 0; dy <= 5 - width / 5; dy++)
            {
                if (width <= 5 && dy < 3)
                {
                    Main.tile[x, Canopy + dy].ClearTile();
                    Water(x, Canopy + dy);
                }
                else
                    Block(x, Canopy + dy, dy == 5 - width / 5 ? TileID.GraniteBlock : TileID.MarbleBlock);
            }
        }
        foreach (int dx in new[] { -8, 0, 8 })
            Lantern(Altar + dx, Canopy - 15 + dx * dx / 28, PaintID.CyanPaint);
        foreach (int dx in new[] { -7, 7 })
            Post(Altar + dx, Canopy, 4, PaintID.CyanPaint);
    }

    // Actuated blocks do not retain water. Drain just the basin for the fight
    // so there is no suspended liquid slowing a player in the middle of a dash.
    private static void SetSpringWater(bool full)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        byte amount = full ? byte.MaxValue : (byte)0;
        bool changed = false;
        for (int x = Altar - 5; x <= Altar + 5; x++)
            for (int y = Canopy; y < Canopy + 3; y++)
            {
                Tile t = Main.tile[x, y];
                changed |= t.LiquidAmount != amount;
                t.LiquidAmount = amount;
            }
        if (changed && Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, Altar - 5, Canopy, 11, 3);
    }

    private static void Hamlet()
    {
        Lodge(Village - 40, Floor, 16, false);
        Lodge(Village + 42, Floor, 19, true);
        Decor<PortLumberRackTile>(Village - 58, Floor - 2);
        Decor<PortBenchTile>(Village - 48, Floor - 2);
        Decor<PortKegRackTile>(Village - 32, Floor - 2);
        Decor<PortFlowerBoxTile>(Village + 31, Floor - 2);
        Decor<PortBenchTile>(Village + 44, Floor - 2);
        Decor<PortCrateTile>(Village + 56, Floor - 2);
        foreach (int x in new[] { Village - 18, Village - 8, Village + 8, Village + 66 })
            Post(x, Floor, 6);
    }

    private static void Lodge(int center, int floor, int radius, bool stepped)
    {
        // Real load-bearing roof, open colonnade at street level, enough room
        // to walk through either house without forcing doors on the main path.
        for (int dx = -radius; dx <= radius; dx++)
        {
            int x = center + dx;
            int edge = radius - Math.Abs(dx);
            int eave = floor - 10;
            int rise = stepped ? edge / 4 * 2 : edge * 2 / 3;
            if (edge >= 2)
                for (int y = eave - rise + 1; y < floor; y++)
                {
                    bool glass = Math.Abs(dx) % 8 <= 2 && y >= floor - 8 && y < floor - 3;
                    Wall(x, y, glass ? (ushort)ModContent.WallType<PortArchWindowWall>() :
                        stepped ? WallID.StoneSlab : WallID.Planked);
                }
            if (edge is 2 or 5)
                for (int y = eave + 1; y < floor; y++)
                    Block(x, y, stepped ? TileID.SandstoneColumn : TileID.RichMahoganyBeam);
            Block(x, eave, stepped ? TileID.SandstoneBrick : TileID.BorealWood);
            Block(x, eave - rise, stepped ? TileID.SmoothSandstone : TileID.RichMahogany);
            Block(x, eave - rise - 1, stepped ? TileID.CopperPlating : TileID.LeafBlock,
                stepped ? PaintID.TealPaint : PaintID.OrangePaint);
        }
        foreach (int dx in new[] { -radius + 4, 0, radius - 4 })
            Lantern(center + dx, floor - 9);
        foreach (int side in new[] { -1, 1 })
            Decor<PortBannerTile>(center + side * (radius - 1), floor - 9);
    }

    private static void Post(int x, int bottom, int height, byte paint = PaintID.None)
    {
        for (int y = bottom - height + 2; y < bottom; y++)
            Block(x, y, TileID.RichMahoganyBeam);
        Lantern(x, bottom - height, paint);
    }

    private static void Lantern(int x, int y, byte paint = PaintID.None)
    {
        for (short dy = 0; dy < 2; dy++)
        {
            Tile t = Block(x, y + dy, (ushort)ModContent.TileType<ForestLantern>(), paint);
            t.TileFrameY = (short)(dy * 18);
        }
    }

    // The port fixtures all use 16 px cells with 2 px padding.
    private static void Decor<T>(int x, int y) where T : ModTile
    {
        ushort type = (ushort)ModContent.TileType<T>();
        TileObjectData data = TileObjectData.GetTileData(type, 0);
        for (int dx = 0; dx < data.Width; dx++)
            for (int dy = 0; dy < data.Height; dy++)
            {
                Tile t = Block(x + dx, y + dy, type);
                t.TileFrameX = (short)(dx * 18);
                t.TileFrameY = (short)(dy * 18);
            }
    }
}
