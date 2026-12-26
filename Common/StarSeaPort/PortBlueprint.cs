using System.Collections.Generic;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.StarSeaPort;

// Replay the builders against a recording sink once, including on reload. No
// snapshot of the player's world is used as the definition of an intact town.
internal sealed class PortBlueprint
{
    private readonly record struct Cell(ushort Block, SlopeType Slope, ushort Wall, short FrameX = 0, short FrameY = 0);
    private readonly Dictionary<Point, Cell> original = new();
    private readonly Dictionary<Point, Cell> holes = new();
    private readonly List<(Point Origin, ushort Type)> doors = new();
    private readonly ushort wood = (ushort)ModContent.TileType<PortDoorClosed>();
    private readonly ushort bronze = (ushort)ModContent.TileType<PortPortalDoorTile>();

    internal PortBlueprint() => StarSeaPortPrototypeBuilder.BuildPort(this);

    private static bool Managed(Point p) => p.Y < 500 ||
        (FirmamentPort.HasShipyard || p.X is < 1953 or > 2027) &&
        p.Y <= FirmamentPort.Street && p.X is >= 1140 and <= 2050
        and not (>= 1225 and <= 1260 or >= 1743 and <= 1780 or >= 1795 and <= 1836);

    internal void Block(Point p, ushort type, SlopeType slope)
    {
        if (Managed(p))
            original[p] = original.GetValueOrDefault(p) with { Block = type, Slope = slope };
    }

    internal void Wall(Point p, ushort type)
    {
        if (Managed(p))
            original[p] = original.GetValueOrDefault(p) with { Wall = type };
    }

    internal void Door(Point p, ushort type)
    {
        if (type == wood || type == bronze)
            doors.Add((p, type));
    }

    private static bool OccupiedByPlayer(Point p)
    {
        Rectangle cell = new(p.X * 16, p.Y * 16, 16, 16);
        foreach (Player player in Main.ActivePlayers)
            if (!player.dead && !player.ghost && player.Hitbox.Intersects(cell))
                return true;
        return false;
    }

    internal (int Count, bool BrokenPortal) Inspect()
    {
        holes.Clear();
        foreach ((Point p, Cell cell) in original)
        {
            Tile t = Main.tile[p.X, p.Y];
            bool block = cell.Block != 0 && !t.HasTile &&
                (!Main.tileSolid[cell.Block] || Main.tileSolidTop[cell.Block] || !OccupiedByPlayer(p));
            bool wall = cell.Wall != 0 && t.WallType == WallID.None;
            if (block || wall)
                holes[p] = cell with { Block = block ? cell.Block : (ushort)0, Wall = wall ? cell.Wall : (ushort)0 };
        }

        bool broken = false;
        foreach ((Point p, ushort type) in doors)
        {
            if (type == bronze)
                broken |= !PortPassage.Usable(p);
            if (Main.tile[p.X, p.Y].HasTile || !CanRestoreDoor(p, type == bronze))
                continue;
            int w = type == bronze ? 3 : 1, h = type == bronze ? 4 : 3;
            for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                Point q = p + new Point(i, j);
                holes[q] = new(type, SlopeType.Solid, holes.GetValueOrDefault(q).Wall, (short)(i * 18), (short)(j * 18));
            }
        }
        return (holes.Count, broken);
    }

    private bool CanRestoreDoor(Point p, bool portal)
    {
        bool Attachable(int x, int y)
        {
            if (holes.GetValueOrDefault(new Point(x, y)).Block is ushort planned && planned != 0)
                return Main.tileSolid[planned] && !Main.tileSolidTop[planned] && !Main.tileNoAttach[planned];
            Tile t = Main.tile[x, y];
            return WorldGen.SolidTile(x, y) && !Main.tileNoAttach[t.TileType];
        }
        if (!portal && !Attachable(p.X, p.Y - 1))
            return false;
        int width = portal ? 3 : 1, height = portal ? 4 : 3;
        for (int i = 0; i < width; i++)
        {
            if (!Attachable(p.X + i, p.Y + height))
                return false;
            for (int j = 0; j < height; j++)
            {
                Point q = new(p.X + i, p.Y + j);
                Tile t = Main.tile[q.X, q.Y];
                if (t.HasTile || (!portal && OccupiedByPlayer(q)))
                    return false; // An open wooden door or a new furnishing also occupies the site.
            }
        }
        return true;
    }

    // Called immediately after a fresh inspection and payment on the authority.
    // Setting the foreground fields individually preserves wiring, wall paint and liquid.
    internal void Restore()
    {
        var sections = new HashSet<Point>();
        foreach ((Point p, Cell cell) in holes)
        {
            Tile t = Main.tile[p.X, p.Y];
            if (cell.Wall != 0 && t.WallType == WallID.None)
                t.WallType = cell.Wall;
            if (cell.Block != 0 && !t.HasTile)
            {
                t.HasTile = true;
                t.TileType = cell.Block;
                t.IsHalfBlock = false;
                t.Slope = cell.Slope;
                t.TileFrameX = cell.FrameX;
                t.TileFrameY = cell.FrameY;
            }
            sections.Add(new Point(p.X / 24, p.Y / 24));
        }
        // Frame only after all parts of each door and its supporting wall are present.
        foreach ((Point p, Cell cell) in holes)
        {
            if (cell.Block != 0)
                WorldGen.SquareTileFrame(p.X, p.Y);
            if (cell.Wall != 0)
                WorldGen.SquareWallFrame(p.X, p.Y);
        }
        if (Main.netMode == NetmodeID.Server)
            foreach (Point section in sections)
                NetMessage.SendTileSquare(-1, section.X * 24 - 4, section.Y * 24 - 4, 32, 32);
    }
}
