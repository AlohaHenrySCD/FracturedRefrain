using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.StarSeaPort;

// A single read of the real dock. Rules and the certificate see exactly the same tiles.
internal sealed class ShipyardCanvas
{
    internal static readonly Rectangle Bounds = new(1966, 1020, 50, 28);
    internal const int HullMinimum = 40, SailMinimum = 24;
    internal const ushort Air = ushort.MaxValue; // Tile type 0 is dirt.

    internal readonly record struct Cell(ushort Tile, ushort Wall, short FrameX, short FrameY,
        BlockType Shape, byte Paint, byte WallPaint, ushort Flags)
    {
        internal bool Active => Tile != Air && (Flags & 1) == 0;
        internal bool Solid => Active && Main.tileSolid[Tile] && !Main.tileSolidTop[Tile];
        internal bool Hull => Solid && !TileID.Sets.NotReallySolid[Tile] && !Main.tileFrameImportant[Tile];

        internal static Cell Capture(Tile t) => new(t.HasTile ? t.TileType : Air, t.WallType,
            t.TileFrameX, t.TileFrameY, t.BlockType, t.TileColor, t.WallColor,
            (ushort)((t.IsActuated ? 1 : 0) | (t.HasActuator ? 2 : 0) | (t.RedWire ? 4 : 0) |
                (t.BlueWire ? 8 : 0) | (t.GreenWire ? 16 : 0) | (t.YellowWire ? 32 : 0) |
                (t.IsTileInvisible ? 64 : 0) | (t.IsWallInvisible ? 128 : 0) |
                (t.IsTileFullbright ? 256 : 0) | (t.IsWallFullbright ? 512 : 0)));
    }

    private readonly Cell[] cells = new Cell[Bounds.Width * Bounds.Height];
    internal ReadOnlySpan<Cell> Cells => cells;
    internal Cell this[int x, int y] => cells[y * Bounds.Width + x];

    private ShipyardCanvas() { }

    internal static ShipyardCanvas Capture()
    {
        var canvas = new ShipyardCanvas();
        for (int i = 0; i < canvas.cells.Length; i++)
            canvas.cells[i] = Cell.Capture(Main.tile[Bounds.Left + i % Bounds.Width, Bounds.Top + i / Bounds.Width]);
        return canvas;
    }

    internal int LargestHull()
    {
        var visited = new bool[cells.Length];
        var queue = new Queue<int>();
        int largest = 0;
        void Add(int i)
        {
            if (!visited[i] && cells[i].Hull)
            {
                visited[i] = true;
                queue.Enqueue(i);
            }
        }
        for (int i = 0; i < cells.Length; i++)
        {
            Add(i);
            int count = 0;
            while (queue.TryDequeue(out int p))
            {
                count++;
                if (p % Bounds.Width > 0) Add(p - 1);
                if (p % Bounds.Width < Bounds.Width - 1) Add(p + 1);
                if (p >= Bounds.Width) Add(p - Bounds.Width);
                if (p + Bounds.Width < cells.Length) Add(p + Bounds.Width);
            }
            largest = Math.Max(largest, count);
        }
        return largest;
    }

    // Port furniture uses an 18-pixel stride and a horizontal bank for each facing.
    internal bool HasFixture(int tile, int width, int height, int facings = 1, bool standingRoom = false)
    {
        for (int y = 0; y <= Bounds.Height - height; y++)
        for (int x = 0; x <= Bounds.Width - width; x++)
        {
            Cell first = this[x, y];
            if (first.Tile != tile || first.FrameY != 0 || first.FrameX < 0 ||
                first.FrameX % (18 * width) != 0 || first.FrameX >= 18 * width * facings)
                continue;
            bool intact = true;
            for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                Cell c = this[x + dx, y + dy];
                intact &= c.Active && c.Tile == tile && c.FrameX == first.FrameX + dx * 18 && c.FrameY == dy * 18;
            }
            if (!intact)
                continue;
            if (!standingRoom)
                return true;
            // The non-solid wheel shares the player's two columns. Require a deck
            // inside the ship and three clear rows, including the two wheel rows.
            if (y < 1 || y + height >= Bounds.Height)
                continue;
            bool clear = true;
            for (int dx = 0; dx < width; dx++)
            {
                Cell deck = this[x + dx, y + height];
                clear &= !this[x + dx, y - 1].Solid && deck.Active &&
                    (deck.Solid || TileID.Sets.Platforms[deck.Tile]) && deck.Shape == BlockType.Solid;
            }
            if (clear)
                return true;
        }
        return false;
    }

    internal readonly record struct Inspection(int Hull, int Sail, bool Wheel, bool HelmClear)
    {
        internal bool Passed => Hull >= HullMinimum && Sail >= SailMinimum && HelmClear;
    }

    internal Inspection Inspect()
    {
        int wheel = ModContent.TileType<PortShipWheelTile>();
        bool clear = HasFixture(wheel, 2, 2, standingRoom: true);
        int sail = 0;
        foreach (Cell cell in cells)
            if (ShipyardUpgradeRegistry.IsSail(cell))
                sail++;
        return new(LargestHull(), sail, clear || HasFixture(wheel, 2, 2), clear);
    }

    // V1 stores name palettes so changing the mod load order never renumbers a ship.
    // The same compressed data is saved and sent, including unknown mod materials.
    internal byte[] Pack()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(new DeflateStream(stream, CompressionLevel.Fastest, leaveOpen: true)))
        {
            var tiles = new Dictionary<ushort, ushort> { [Air] = 0 };
            var walls = new Dictionary<ushort, ushort> { [WallID.None] = 0 };
            void Material(ushort type, Dictionary<ushort, ushort> palette, bool wall)
            {
                if (palette.TryGetValue(type, out ushort id))
                    w.Write(id);
                else
                {
                    palette.Add(type, (ushort)palette.Count);
                    w.Write(ushort.MaxValue);
                    w.Write(wall ? WallID.Search.GetName(type) : TileID.Search.GetName(type));
                }
            }
            foreach (Cell c in cells)
            {
                Material(c.Tile, tiles, false);
                Material(c.Wall, walls, true);
                w.Write(c.FrameX);
                w.Write(c.FrameY);
                w.Write((byte)c.Shape);
                w.Write(c.Paint);
                w.Write(c.WallPaint);
                w.Write(c.Flags);
            }
        }
        return stream.ToArray();
    }

    internal static ShipyardCanvas Unpack(byte[] data)
    {
        using var r = new BinaryReader(new DeflateStream(new MemoryStream(data), CompressionMode.Decompress));
        var tiles = new List<ushort> { Air };
        var walls = new List<ushort> { WallID.None };
        ushort Material(List<ushort> palette, bool wall)
        {
            int index = r.ReadUInt16();
            if (index == ushort.MaxValue)
            {
                string name = r.ReadString();
                var ids = wall ? WallID.Search : TileID.Search;
                palette.Add(ids.TryGetId(name, out int type) ? (ushort)type : palette[0]);
                return palette[^1];
            }
            return index < palette.Count ? palette[index] : throw new InvalidDataException("Invalid ship material");
        }
        var canvas = new ShipyardCanvas();
        for (int i = 0; i < canvas.cells.Length; i++)
            canvas.cells[i] = new(Material(tiles, false), Material(walls, true), r.ReadInt16(), r.ReadInt16(),
                (BlockType)r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadUInt16());
        return canvas;
    }
}
