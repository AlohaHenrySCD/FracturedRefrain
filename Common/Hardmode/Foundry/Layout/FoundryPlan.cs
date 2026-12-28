using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Enums;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.Foundry;

// All coordinates except Node's return value are relative to the surveyed rectangle.
internal readonly struct FoundryPlan(Rectangle site)
{
    private int Width => site.Width;
    private bool Annex => Width == 54;
    private int Upper => Width switch { 240 => 31, 156 => 23, _ => 10 };
    internal static int Deck(int width) => width switch { 240 => 64, 156 => 49, _ => 21 };
    private int Middle => Deck(Width);
    private int Lower => site.Height - (Annex ? 3 : 9);
    private int Column(int n) => Width * n / 12;

    internal Point Node(StationKind kind)
    {
        (int column, int floor) = kind switch
        {
            StationKind.Desk => (1, Upper),
            StationKind.Locker => (3, Upper),
            StationKind.Lift => (5, Upper),
            StationKind.Switch => (7, Upper),
            StationKind.Stores => (9, Upper),
            StationKind.Vault => (11, Upper),
            StationKind.BladePress => (1, Middle),
            StationKind.GunPress => (3, Middle),
            StationKind.Furnace => (6, Middle),
            StationKind.Blower => (9, Middle),
            StationKind.Lamp => (11, Middle),
            StationKind.Scrap => (1, Lower),
            StationKind.Freight => (5, Lower),
            StationKind.Secret => (6, Lower),
            StationKind.Pump => (10, Lower),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return new Point(site.X + Column(column), site.Y + floor - 2);
    }

    internal Point Landing(int floor) => floor switch
    {
        0 => Node(StationKind.Lift),
        1 => new Point(site.X + Column(5), site.Y + Middle - 2),
        2 => Node(StationKind.Freight),
        _ => throw new ArgumentOutOfRangeException(nameof(floor))
    };

    private Tile At(int x, int y) => Main.tile[x + site.X, y + site.Y];
    private void Wall(int x, int y, ushort type)
    {
        Tile tile = At(x, y);
        tile.WallType = type;
    }

    private void Block(int x, int y, ushort type)
    {
        Tile tile = At(x, y);
        tile.ResetToType(type);
        if (type == TileID.Platforms)
        {
            tile.TileFrameX = 0;
            tile.TileFrameY = 0;
        }
    }

    internal void Build()
    {
        for (int x = 0; x < Width; x++)
        {
            int bay = Width / 6;
            int dx = Math.Abs(x % bay - bay / 2);
            int roof = (Annex ? 1 : 3) + dx / 2;
            int edge = Math.Min(x, Width - 1 - x);
            for (int y = 0; y < site.Height; y++)
            {
                At(x, y).ClearEverything();
                if (y < roof) continue;
                if (y == roof || y == roof + 1)
                    Block(x, y, y == roof ? TileID.CopperPlating : TileID.ObsidianBrick);
                else if (y >= Lower)
                    Block(x, y, y == Lower || y == site.Height - 1 ? TileID.IronBrick : TileID.ObsidianBrick);
                else if (y == Upper || y == Middle)
                    Block(x, y, x % 6 == 0 ? TileID.CopperPlating : TileID.IronBrick);
                else if (edge < (Annex ? 1 : 2))
                {
                    // Both portals span the same uninterrupted horizontal corridor.
                    if (y < Middle - (Annex ? 5 : 7) || y > Middle)
                        Block(x, y, y % 7 == 0 ? TileID.CopperPlating : TileID.ObsidianBrick);
                }
                if (edge > 0 && y > roof && y < Lower)
                    Backdrop(x, y, dx, bay);
            }
        }
        Furnace();
        if (!Annex)
        {
            for (int n = 1; n < 6; n++)
                Stack(Column(n * 2), n % 2 == 0 ? 0 : 2);
            Furnish();
        }
        for (int n = 1; n < 6; n++)
        {
            int x = Column(n * 2);
            Arch(x, Upper, Math.Min(Upper - 6, 10));
            if (n is 1 or 5) Arch(x, Middle, Annex ? 5 : 8);
            if (n is 1 or 3 or 5) Arch(x, Lower, Annex ? 4 : 7);
        }
        foreach (int direction in new[] { -1, 1 })
        {
            int start = Column(direction < 0 ? 4 : 8);
            Stair(start, Upper, Middle, direction);
            Stair(Annex && direction > 0 ? start - 1 : start, Middle, Lower, direction);
        }
        for (int n = 1; n < 12; n += 2)
        {
            int x = Column(n);
            Light(x, Upper - (Annex ? 4 : 7));
            Light(x, Lower - (Annex ? 4 : 6));
            if (n is not (5 or 7)) Light(x, Middle - (Annex ? 4 : 7));
        }
        Equip(false);
        WorldGen.RangeFrame(site.Left, site.Top, site.Right - 1, site.Bottom - 1);
        for (int x = site.Left; x < site.Right; x++)
        for (int y = site.Top; y < site.Bottom; y++)
            Framing.WallFrame(x, y);
    }

    internal void Equip(bool upgrade)
    {
        // Only fill unused space in existing factories. Never force placement through player furniture.
        if (Annex)
        {
            if (upgrade) TrimLegacyStair();
            Place(7, Upper, TileID.Bookcases);
            Place(10, Upper, TileID.WorkBenches);
        }
        Place(Column(6) - 1, Upper, TileID.Hellforge);
        Place(Column(6) + 1, Upper, TileID.MythrilAnvil);
        foreach (StationKind kind in Enum.GetValues<StationKind>())
            FoundryStation.Place(Node(kind), kind, upgrade);
        FoundryStation.Place(Landing(1), StationKind.Lift, upgrade);
    }

    private void TrimLegacyStair()
    {
        // The original annex's last sloped platform occupies the pump's bottom-left cell.
        // Only trim a continuous, unmodified run, leaving wiring and the wall intact.
        int start = Column(8);
        for (int d = 1; d < Lower - Middle; d++)
        {
            Tile stair = At(start + d, Middle + d);
            if (!stair.HasTile || stair.TileType != TileID.Platforms || stair.TileFrameY != 0 ||
                stair.Slope != SlopeType.SlopeDownRight || stair.HasActuator || stair.IsActuated ||
                stair.TileColor != PaintID.None || stair.LiquidAmount != 0) return;
        }
        Tile end = At(Column(10) - 1, Lower - 1);
        end.HasTile = false;
        end.Slope = SlopeType.Solid;
    }

    private void Backdrop(int x, int y, int dx, int bay)
    {
        int floor = y < Upper ? Upper : y < Middle ? Middle : Lower;
        int up = floor - y;
        ushort wall = WallID.ObsidianBrickUnsafe;
        if (y < Upper)
        {
            // Narrow cusped windows over timber panelling, with cool glass on the office side.
            int rib = Annex ? 3 : 5;
            int mullion = Math.Abs((dx + rib / 2) % rib - rib / 2);
            int crown = Upper - (Annex ? 4 : 9) - dx / 2 - mullion;
            if (up <= (Annex ? 2 : 5)) wall = x < Column(4) ? WallID.Planked : WallID.IronBrick;
            else if (dx < bay / 3 && up < crown && mullion < rib / 2)
                wall = x < Column(4) ? WallID.BlueStainedGlass : WallID.OrangeStainedGlass;
            if (up == (Annex ? 2 : 5) || dx == bay / 3) wall = WallID.CopperPlating;
        }
        else if (y < Middle)
        {
            // Trussed press galleries and a line of overhead belt wheels.
            int radius = Annex ? 2 : 5;
            int dy = y - Upper - radius - 2;
            int d2 = dx * dx + dy * dy;
            if (d2 < radius * radius) wall = WallID.CogWall;
            if (Math.Abs(d2 - radius * radius) <= radius || dx == 0 && Math.Abs(dy) <= radius)
                wall = WallID.CopperPlating;
            if (up <= 3) wall = WallID.WroughtIronFence;
            if (up == 4 || y == Upper + 1) wall = WallID.IronBrick;
        }
        else
        {
            // Supply and return pipes lead from the sump into the central workshop.
            if (up <= 2) wall = WallID.IronBrick;
            if (Math.Abs(x - Column(10)) <= 2 || up == 4 || up == 6) wall = WallID.CopperPipeWallpaper;
            else if (up == 5) wall = WallID.TinPlating;
            if (Math.Abs(x - Column(1)) <= 2) wall = WallID.MetalFence;
        }
        if (dx >= bay / 2 - 1) wall = WallID.IronBrick;
        if (Math.Abs(x - Column(5)) == (Annex ? 2 : 4)) wall = WallID.CogWall;
        Wall(x, y, wall);
    }

    private void Furnace()
    {
        // Wall relief keeps the full nave open for the furnace trial.
        int height = Middle - Upper;
        for (int x = Column(4) + 1; x < Column(8); x++)
        for (int up = 1; up < height; up++)
        {
            int dx = Math.Abs(x - Column(6));
            int throat = height / 6;
            int jacket = throat + Math.Min(height - up, height / 3);
            if (dx > jacket + 1) continue;
            ushort wall = WallID.HellstoneBrickUnsafe;
            if (dx >= jacket) wall = WallID.IronBrick;
            else if (dx == jacket - 1 || up == height / 2 || up == height - 3) wall = WallID.CopperPlating;
            else if (up < height / 2 - dx && dx < height / 4)
                wall = dx % 4 == 3 ? WallID.IronBrick : up == 1 ? WallID.AmberGemspark : WallID.RedStainedGlass;
            Wall(x, Middle - up, wall);
        }
        foreach (int side in new[] { -1, 1 })
        {
            int x = Column(6) + side * (Annex ? 3 : 7);
            Light(x, Middle - height / 3);
            if (!Annex) Light(x, Upper + 6);
        }
    }

    private void Stack(int center, int top)
    {
        for (int dx = -2; dx <= 2; dx++)
        for (int y = top; y <= 3 + Width / 24; y++)
        {
            if (y == top || y == top + 3) Block(center + dx, y, TileID.CopperPlating);
            else if (Math.Abs(dx) < 2) Block(center + dx, y, TileID.ObsidianBrick);
        }
    }

    private void Arch(int center, int floor, int clearance)
    {
        int end = floor == Upper ? 4 + Width / 24 : floor == Middle ? Upper + 1 : Middle + 1;
        int height = floor - clearance;
        for (int y = end; y < height; y++)
        {
            int span = Math.Clamp((end + 3) - y, 0, Annex ? 1 : 3);
            for (int dx = -span; dx <= span; dx++)
                Block(center + dx, y, y == height - 1 ? TileID.CopperPlating : TileID.ObsidianBrick);
        }
    }

    private void Stair(int start, int top, int bottom, int direction)
    {
        // Retain a drop-through landing so the straight run across the middle stays walkable.
        for (int d = 0; d <= 5; d++)
            Block(start + d * direction, top, TileID.Platforms);
        for (int d = 1; d < bottom - top; d++)
        {
            int x = start + d * direction;
            Block(x, top + d, TileID.Platforms);
            Tile tile = At(x, top + d);
            tile.Slope = direction < 0 ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight;
        }
    }

    private void Light(int x, int y)
    {
        if (!At(x, y).HasTile)
            WorldGen.PlaceTile(site.X + x, site.Y + y, TileID.Torches, mute: true);
    }

    private void Place(int x, int floor, int type) =>
        WorldGen.PlaceTile(site.X + x, site.Y + floor - 1, type, mute: true);

    private void Furnish()
    {
        Place(Column(1) - 6, Upper, TileID.Bookcases);
        Place(Column(1) + 4, Upper, TileID.Tables);
        Place(Column(1) + 6, Upper, TileID.Chairs);
        Place(Column(3) - 7, Upper, TileID.Beds);
        Place(Column(3) + 8, Upper, TileID.GrandfatherClocks);
        Place(Column(7) + 5, Upper, TileID.Lever);
        Place(Column(9) - 5, Upper, TileID.Sawmill);
        Place(Column(11) - 6, Upper, TileID.HeavyWorkBench);
        Place(Column(1) - 5, Middle, TileID.Anvils);
        Place(Column(3) + 5, Middle, TileID.WorkBenches);
        Place(Column(9) + 5, Middle, TileID.Furnaces);
        Place(Column(11) + 5, Middle, TileID.Lamps);
        Place(Column(1) - 5, Lower, TileID.Extractinator);
        Place(Column(6) + 5, Lower, TileID.WorkBenches);
        Place(Column(10) + 9, Lower, TileID.InletPump);
        Place(Column(10) + 5, Lower, TileID.OutletPump);
    }
}
