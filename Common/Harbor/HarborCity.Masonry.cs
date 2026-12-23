using System;
using FracturedRefrain.Content.Walls.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

internal sealed partial class HarborCity
{
    private readonly record struct Finish(ushort Wall, byte Paint = PaintID.None, bool Lit = false,
        ushort OldWall = WallID.None, byte OldPaint = PaintID.None)
    {
        public static implicit operator Finish(ushort wall) => new(wall);

        public static Finish From<T>(bool lit = true, byte oldPaint = PaintID.None) where T : HarborWall
        {
            T wall = ModContent.GetInstance<T>();
            return new(wall.Type, PaintID.None, lit, wall.Original, oldPaint);
        }
    }

    private static readonly Finish Limestone = new(WallID.MarbleBlock, PaintID.WhitePaint);
    private static readonly Finish Chalk = new(WallID.WhiteDynasty, PaintID.WhitePaint, true);
    private static readonly Finish Slate = new(WallID.GraniteBlock);
    private static readonly Finish Timber = new(WallID.PalmWood);
    private readonly Finish Gilt = Finish.From<AstrolabeGiltWall>();
    private readonly Finish Brass = Finish.From<MarinerBrassWall>(lit: false);
    private static readonly Finish Copper = new(WallID.CopperPlating);
    private readonly Finish Shingles = Finish.From<TideShingleWall>(oldPaint: PaintID.DeepTealPaint);
    private static readonly Finish Teal = new(WallID.BlueDynasty, PaintID.DeepTealPaint, true);
    private static readonly Finish SeaBlue = new(WallID.BlueDynasty, PaintID.DeepSkyBluePaint, true);
    private readonly Finish Garnet = Finish.From<MadderSailWall>(oldPaint: PaintID.DeepRedPaint);
    private static readonly Finish Rose = new(WallID.Sail, PaintID.PinkPaint, true);
    private static readonly Finish Linen = new(WallID.Sail, PaintID.WhitePaint, true);
    private readonly Finish Amber = Finish.From<LanternAmberWall>();
    private readonly Finish Halo = Finish.From<DawnGlassWall>();
    private readonly Finish Star = Finish.From<StarlightOpalWall>();

    private void Wall(int x, int y, Finish finish)
    {
        if (wallPlan != null)
        {
            wallPlan[new Point(x, y)] = finish;
            return;
        }
        Tile t = Main.tile[x, y];
        t.WallType = finish.Wall;
        t.WallColor = finish.Paint;
        t.IsWallFullbright = finish.Lit;
    }

    // Inclusive coordinates throughout the painter.
    private void Panel(int left, int top, int right, int bottom, Finish finish)
    {
        for (int x = left; x <= right; x++)
        for (int y = top; y <= bottom; y++)
            Wall(x, y, finish);
    }

    private void Stroke(int x, int y, int endX, int endY, Finish finish)
    {
        int steps = Math.Max(1, Math.Max(Math.Abs(endX - x), Math.Abs(endY - y)));
        for (int i = 0; i <= steps; i++)
            Wall(x + (int)Math.Round((endX - x) * i / (double)steps),
                y + (int)Math.Round((endY - y) * i / (double)steps), finish);
    }

    private void Disc(int x, int y, int radius, Finish finish)
    {
        for (int i = -radius; i <= radius; i++)
        {
            int h = (int)Math.Sqrt(radius * radius - i * i);
            Panel(x + i, y - h, x + i, y + h, finish);
        }
    }

    private void Platform(int x, int y, SlopeType slope = SlopeType.Solid)
    {
        if (wallPlan != null)
            return;
        Tile t = Main.tile[x, y];
        t.HasTile = true;
        t.TileType = TileID.Platforms;
        t.TileFrameX = 0;
        t.TileFrameY = MarblePlatform;
        t.Slope = slope;
    }

    private void Balcony(int left, int right, int y)
    {
        Panel(left, y, right, y, Slate);
        Panel(left, y - 2, right, y - 1, WallID.WroughtIronFence);
        for (int x = left; x <= right; x++)
            if (!Main.tile[x, y].HasTile || Main.tile[x, y].Slope == SlopeType.Solid)
                Platform(x, y);
    }

    private void Stairs(int x, int y, int direction, int rise)
    {
        // The last slope must meet the gallery at the same Y. Otherwise a player
        // walking without holding Up falls through the last step.
        // The first course bleeds across a painted diagonal on both axes.
        int inset = rise == Tier && HarborSystem.Terraced && !originalOutline ? 1 : 0;
        for (int i = 1; i <= rise; i++)
        {
            int col = x + direction * i;
            Platform(col, y - i, direction > 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft);
            if (i > rise - inset)
                continue;
            Panel(col, y - i + 1 + inset, col, Math.Min(y - i + 2, y - 1 - inset), Limestone);
            if (i > 3 + inset)
                Wall(col, y - i + 3, Brass);
        }
    }

    private void Sconce(int x, int y, int style = TorchID.Torch)
    {
        // The flame is a real light, even when the street is in shadow.
        if (wallPlan == null && !Main.tile[x, y].HasTile)
            WorldGen.PlaceTile(x, y, TileID.Torches, mute: true, style: style);
    }

    private void OldLantern(int x, int y)
    {
        Panel(x - 1, y - 1, x + 1, y + 1, Brass);
        Panel(x, y - 1, x, y + 1, Amber);
        Wall(x, y + 2, Gilt);
    }

    private void Portico(Point p, int inset = 0)
    {
        int x = p.X, y = p.Y;
        for (int i = -3; i <= 3; i++)
        {
            int top = y - 7 + Math.Abs(i) / 2;
            Panel(x + i, top, x + i, y - 1 - inset, Math.Abs(i) == 3 ? Chalk : i == 0 ? Slate : Timber);
            Wall(x + i, top, Gilt);
            if (Math.Abs(i) < 3)
                Wall(x + i, top + 1, Amber);
        }
        Wall(x - 1, y - 2, Gilt);
        Wall(x + 1, y - 2, Gilt);
        Wall(x, y - 8, Star);
        if (p.Y >= 500 && !oldLamps)
            HangStar(x, y - 9);
    }

    private void Window(int x, int floor, Finish light)
    {
        Panel(x - 2, floor - 8, x + 2, floor - 3, Slate);
        Panel(x - 1, floor - 9, x + 1, floor - 9, Brass);
        Panel(x - 2, floor - 2, x + 2, floor - 2, Chalk);
        Panel(x - 1, floor - 7, x + 1, floor - 4, light);
        Panel(x - 1, floor - 6, x + 1, floor - 6, Brass);
        Panel(x, floor - 7, x, floor - 4, Brass);
        Wall(x, floor - 8, light);
    }

    private void Dial(int x, int y, int radius, bool clock)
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

    private void Helm(int x, int y, int radius)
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

    private void Spire(int x, int baseY, int height, Finish flag)
    {
        Panel(x, baseY - height, x, baseY, Gilt);
        for (int i = 1; i <= height; i++)
        {
            int y = baseY - height + 1 + (int)Math.Round(Math.Sin(i * Math.PI * 2 / height));
            Panel(x + i, y, x + i, y + (height - i) / 3, flag);
        }
        Wall(x, baseY - height - 1, Star);
    }

    private void Facade(int id)
    {
        House h = Building(id);
        int floor = Door(id).Y, x = h.X;
        int inset = WallInset(originalOutline);
        int radius = h.Radius - inset;
        // Leave the gallery underneath intact, including its torch anchors.
        for (int dx = -radius; dx <= radius; dx++)
        {
            int top = WallTop(id, dx, inset);
            Panel(x + dx, top, x + dx, h.Eave + 1, Slate);
            Panel(x + dx, h.Eave + 2, x + dx, floor - 1 - inset, id is 0 or 5 or 8 ? Timber : Limestone);
        }
        for (int level = 0; level < h.Floors; level++)
        {
            int sill = floor - level * 12;
            if (level < h.Floors - 1)
                Panel(x - radius, sill - 12, x + radius, sill - 11, Slate);
            for (int dx = -8 * ((h.Radius - 3) / 8); dx <= h.Radius - 3; dx += 8)
                if (dx != 0 || level != 0)
                    Window(x + dx, sill, WallID.BlueStainedGlass);
            if (level == 1 && id is 1 or 2 or 7 or 10 or 12)
                Balcony(x - h.Radius + 2, x + h.Radius - 2, sill);
        }
        Portico(Door(id), inset);
    }
}
