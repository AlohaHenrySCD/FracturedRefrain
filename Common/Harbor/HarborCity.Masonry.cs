using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Harbor;

internal static partial class HarborCity
{
    private readonly record struct Finish(ushort Wall, byte Paint = PaintID.None, bool Lit = false)
    {
        public static implicit operator Finish(ushort wall) => new(wall);
    }

    private static readonly Finish Limestone = new(WallID.MarbleBlock, PaintID.WhitePaint);
    private static readonly Finish Chalk = new(WallID.WhiteDynasty, PaintID.WhitePaint, true);
    private static readonly Finish Slate = new(WallID.GraniteBlock);
    private static readonly Finish Timber = new(WallID.PalmWood);
    private static readonly Finish Gilt = new(WallID.GoldBrick, Lit: true);
    private static readonly Finish Brass = new(WallID.AncientGoldBrickWall);
    private static readonly Finish Copper = new(WallID.CopperPlating);
    private static readonly Finish Teal = new(WallID.BlueDynasty, PaintID.DeepTealPaint, true);
    private static readonly Finish SeaBlue = new(WallID.BlueDynasty, PaintID.DeepSkyBluePaint, true);
    private static readonly Finish Garnet = new(WallID.Sail, PaintID.DeepRedPaint, true);
    private static readonly Finish Rose = new(WallID.Sail, PaintID.PinkPaint, true);
    private static readonly Finish Linen = new(WallID.Sail, PaintID.WhitePaint, true);
    private static readonly Finish Amber = new(WallID.AmberGemspark, Lit: true);
    private static readonly Finish Halo = new(WallID.TopazGemspark, Lit: true);
    private static readonly Finish Star = new(WallID.DiamondGemspark, Lit: true);

    private static void Wall(int x, int y, Finish finish)
    {
        Tile t = Main.tile[x, y];
        t.WallType = finish.Wall;
        t.WallColor = finish.Paint;
        t.IsWallFullbright = finish.Lit;
    }

    // Inclusive coordinates throughout the painter.
    private static void Panel(int left, int top, int right, int bottom, Finish finish)
    {
        for (int x = left; x <= right; x++)
        for (int y = top; y <= bottom; y++)
            Wall(x, y, finish);
    }

    private static void Stroke(int x, int y, int endX, int endY, Finish finish)
    {
        int steps = Math.Max(1, Math.Max(Math.Abs(endX - x), Math.Abs(endY - y)));
        for (int i = 0; i <= steps; i++)
            Wall(x + (int)Math.Round((endX - x) * i / (double)steps),
                y + (int)Math.Round((endY - y) * i / (double)steps), finish);
    }

    private static void Disc(int x, int y, int radius, Finish finish)
    {
        for (int i = -radius; i <= radius; i++)
        {
            int h = (int)Math.Sqrt(radius * radius - i * i);
            Panel(x + i, y - h, x + i, y + h, finish);
        }
    }

    private static void Platform(int x, int y, SlopeType slope = SlopeType.Solid)
    {
        Tile t = Main.tile[x, y];
        t.HasTile = true;
        t.TileType = TileID.Platforms;
        t.TileFrameX = 0;
        t.TileFrameY = MarblePlatform;
        t.Slope = slope;
    }

    private static void Balcony(int left, int right, int y)
    {
        Panel(left, y, right, y, Slate);
        Panel(left, y - 2, right, y - 1, WallID.WroughtIronFence);
        for (int x = left; x <= right; x++)
            if (!Main.tile[x, y].HasTile || Main.tile[x, y].Slope == SlopeType.Solid)
                Platform(x, y);
    }

    private static void Stairs(int x, int y, int direction, int rise)
    {
        // The last slope must meet the gallery at the same Y. Otherwise a player
        // walking without holding Up falls through the last step.
        for (int i = 1; i <= rise; i++)
        {
            int col = x + direction * i;
            Platform(col, y - i, direction > 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft);
            Panel(col, y - i + 1, col, Math.Min(y - i + 2, y - 1), Limestone);
            if (i > 3)
                Wall(col, y - i + 3, Brass);
        }
    }

    private static void Sconce(int x, int y, int style = TorchID.Torch)
    {
        // The flame is a real light, even when the street is in shadow.
        if (!Main.tile[x, y].HasTile)
            WorldGen.PlaceTile(x, y, TileID.Torches, mute: true, style: style);
    }

    private static void Lantern(int x, int y)
    {
        Panel(x - 1, y - 1, x + 1, y + 1, Brass);
        Panel(x, y - 1, x, y + 1, Amber);
        Wall(x, y + 2, Gilt);
        Sconce(x, y);
    }

    private static void Portico(Point p)
    {
        int x = p.X, y = p.Y;
        for (int i = -3; i <= 3; i++)
        {
            int top = y - 7 + Math.Abs(i) / 2;
            Panel(x + i, top, x + i, y - 1, Math.Abs(i) == 3 ? Chalk : i == 0 ? Slate : Timber);
            Wall(x + i, top, Gilt);
            if (Math.Abs(i) < 3)
                Wall(x + i, top + 1, Amber);
        }
        Wall(x - 1, y - 2, Gilt);
        Wall(x + 1, y - 2, Gilt);
        Wall(x, y - 8, Star);
        Sconce(x - 3, y - 4);
        Sconce(x + 3, y - 4);
    }

    private static void Window(int x, int floor, Finish light)
    {
        Panel(x - 2, floor - 8, x + 2, floor - 3, Slate);
        Panel(x - 1, floor - 9, x + 1, floor - 9, Brass);
        Panel(x - 2, floor - 2, x + 2, floor - 2, Chalk);
        Panel(x - 1, floor - 7, x + 1, floor - 4, light);
        Panel(x - 1, floor - 6, x + 1, floor - 6, Brass);
        Panel(x, floor - 7, x, floor - 4, Brass);
        Wall(x, floor - 8, light);
    }

    private static void Dial(int x, int y, int radius, bool clock)
    {
        Disc(x, y, radius, Slate);
        Disc(x, y, radius - 1, Gilt);
        Disc(x, y, radius - 2, clock ? Chalk : WallID.BlueStarryGlassWall);
        for (int i = 0; i < 12; i++)
        {
            double a = i * Math.PI / 6;
            Wall(x + (int)Math.Round((radius - 3) * Math.Cos(a)),
                y + (int)Math.Round((radius - 3) * Math.Sin(a)), clock ? Slate : Star);
        }
        Stroke(x, y, x + radius / 2, y - radius / 2, clock ? Slate : Gilt);
        Stroke(x, y, x - radius / 3, y - 1, clock ? Slate : Amber);
        Disc(x, y, 1, clock ? Brass : Star);
    }

    private static void Helm(int x, int y, int radius)
    {
        Disc(x, y, radius, Brass);
        Disc(x, y, radius - 1, Gilt);
        Disc(x, y, radius - 2, Slate);
        for (int i = 0; i < 8; i++)
        {
            int dx = (int)Math.Round(Math.Cos(i * Math.PI / 4) * (radius + 2));
            int dy = (int)Math.Round(Math.Sin(i * Math.PI / 4) * (radius + 2));
            Stroke(x, y, x + dx, y + dy, Timber);
            Disc(x + dx, y + dy, 1, Amber);
        }
        Disc(x, y, 2, Gilt);
        Wall(x, y, Star);
    }

    private static void Spire(int x, int baseY, int height, Finish flag)
    {
        Panel(x, baseY - height, x, baseY, Gilt);
        for (int i = 1; i <= height; i++)
        {
            int y = baseY - height + 1 + (int)Math.Round(Math.Sin(i * Math.PI * 2 / height));
            Panel(x + i, y, x + i, y + (height - i) / 3, flag);
        }
        Wall(x, baseY - height - 1, Star);
    }

    private static void Facade(int id)
    {
        House h = Houses[id];
        int x = h.X, floor = Door(id).Y, eave = floor - h.Floors * 12;
        int left = x - h.Radius, right = x + h.Radius;
        Finish roof = id switch
        {
            1 => Rose, 3 or 6 or 12 => Gilt, 4 => new(WallID.GreenStainedGlass, Lit: true),
            5 or 8 or 11 => Copper, 7 or 9 or 13 => SeaBlue, _ => Teal
        };
        Panel(left, eave, right, floor - 1, id is 0 or 5 or 8 ? WallID.WhiteDynasty : Limestone);
        for (int dx = -h.Radius; dx <= h.Radius; dx++)
        {
            int top = Roof(id, dx);
            for (int y = top; y < eave; y++)
            {
                bool rib = (dx == 0 || (Math.Abs(dx) + (eave - y) / 3) % 9 == 0);
                Wall(x + dx, y, rib ? roof == Gilt ? Brass : Gilt : roof);
            }
        }
        Spire(x, Roof(id, 0), id is 3 or 6 or 12 ? 14 : 8, roof == Gilt ? SeaBlue : Garnet);
        for (int level = 0; level < h.Floors; level++)
        {
            int sill = floor - level * 12;
            Panel(left, sill - 12, right, sill - 11, Slate);
            Panel(left, sill - 11, right, sill - 11, level == h.Floors - 1 ? Gilt : Chalk);
            for (int dx = -8 * ((h.Radius - 3) / 8); dx <= h.Radius - 3; dx += 8)
            {
                if (dx == 0 && level == 0)
                    continue;
                Window(x + dx, sill, id == 4 ? WallID.GreenStainedGlass :
                    (dx / 8 + level + id) % 4 == 0 ? WallID.BlueStarryGlassWall : Amber);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                int pillar = x + side * (h.Radius - 1);
                Panel(pillar, sill - 10, pillar, sill - 1, Chalk);
                Wall(pillar, sill - 10, Gilt);
                Wall(pillar, sill - 1, Brass);
            }
            if (level == 1 && id is 1 or 2 or 7 or 10 or 12)
                Balcony(left + 2, right - 2, sill);
        }
        if (id is 3 or 6)
            Dial(x, eave + 12, id == 3 ? 11 : 9, id == 3);
        if (id == 13)
            Helm(x, eave + 13, 9);
        if (id is 2 or 7 or 12)
        {
            Finish cloth = id == 2 ? Garnet : id == 7 ? Teal : SeaBlue;
            for (int side = -1; side <= 1; side += 2)
            {
                int post = x + side * 12;
                Panel(post - 1, eave + 1, post + 1, eave + 17, cloth);
                Panel(post - 1, eave + 15, post + 1, eave + 15, Gilt);
                Wall(post, eave + 18, Gilt);
                Wall(post, eave + 5, Star);
            }
        }
        if (id == 4)
        {
            for (int i = -3; i <= 3; i++)
            {
                int stem = x + 8 * i;
                int end = eave + 3 + i * i % 6;
                Panel(stem, eave, stem, end, WallID.LivingLeaf);
                Disc(stem, end, 1, WallID.Flower);
            }
        }
        if (id == 11)
        {
            for (int i = 0; i < 3; i++)
            {
                int stack = right - 4 - i * 4;
                int top = eave - 13 - i * 3;
                Panel(stack - 1, top, stack + 1, Roof(id, stack - x), Copper);
                Panel(stack - 1, top, stack + 1, top + 1, Brass);
            }
        }
        if (id is 1 or 2 or 10)
            Awning(x, floor - 9, 11, roof);
        Portico(Door(id));
    }
}
