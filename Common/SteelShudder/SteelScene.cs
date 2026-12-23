using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.SteelShudder;

// All submissions are in world pixels, including the four opaque margins of a cutaway.
// The preview uses the same clipping, train position and day/night weights as the client.
internal abstract class SteelScene
{
    internal const int Scale = 8, Block = 64, Top = 132, SkyWidth = 768;
    internal enum Layer { Sky, Street, Room, Train, Bowl, Solid }
    internal enum Phase { Day, Night, Dusk }
    internal readonly record struct Image(Layer Layer, int Index = 0, Phase Phase = Phase.Day)
    {
        internal int Width => Layer switch
        {
            Layer.Sky => SkyWidth * 4, Layer.Street => Block * Scale,
            Layer.Room => SteelRooms.Hall(Index).Width * Scale,
            Layer.Train => 480, Layer.Bowl => 32, _ => 1
        };
        internal int Height => Layer switch
        {
            Layer.Sky => Top * 4, Layer.Street => Top * Scale, Layer.Room => SteelRooms.Height * Scale,
            Layer.Train => 52, Layer.Bowl => 18, _ => 1
        };
        internal Color[] Render() => new SteelFacade(this).Pixels;
    }

    protected abstract void Draw(Image image, Rectangle dest, Rectangle source, Color tint);

    private void Part(Image image, Rectangle area, Rectangle clip, Color tint)
    {
        Rectangle dst = Rectangle.Intersect(area, clip);
        if (dst.IsEmpty || tint.A == 0)
            return;
        Rectangle src = new((dst.X - area.X) * image.Width / area.Width,
            (dst.Y - area.Y) * image.Height / area.Height,
            Math.Max(1, dst.Width * image.Width / area.Width), Math.Max(1, dst.Height * image.Height / area.Height));
        Draw(image, dst, src, tint);
    }

    private void Fill(Rectangle area, Color color)
    {
        if (area.Width > 0 && area.Height > 0)
            Draw(new(Layer.Solid), area, new(0, 0, 1, 1), color);
    }

    private static float Night(int tick) => tick >= SteelClock.Cycle - 3600 ?
        MathHelper.SmoothStep(1, 0, (tick - SteelClock.Cycle + 3600) / 3600f) :
        MathHelper.SmoothStep(0, 1, (tick - SteelClock.Night + 5000) / 5000f);
    private static float Sunset(int tick) => tick >= SteelClock.Night ? 0 :
        MathHelper.SmoothStep(0, 1, (tick - 43500) / 5500f) * (1 - Night(tick));
    internal static Color Light(int tick) => Color.Lerp(Color.Lerp(new(255, 255, 249), new(255, 179, 131),
        Sunset(tick)), new(103, 127, 178), Night(tick));

    internal static Rectangle Bounds(int id, Point camera)
    {
        Point p = SteelRooms.Door(id);
        int w = SteelRooms.Hall(id).Width;
        return new((p.X - w / 2) * 16 - camera.X, (p.Y - SteelRooms.Height) * 16 - camera.Y,
            w * 16, SteelRooms.Height * 16);
    }

    internal void Background(Point camera, Rectangle view, int tick, float amount)
    {
        int floor = HarborMap.Ground * 16 - camera.Y;
        int top = floor - Top * 16;
        Color zenith = Color.Lerp(Color.Lerp(new(24, 133, 218), new(94, 81, 162), Sunset(tick)),
            new(10, 16, 51), Night(tick));
        Fill(new(view.X, view.Y, view.Width, Math.Min(top, view.Bottom) - view.Y), zenith * amount);
        int offset = -((camera.X - 1550 * 16) / 3 % (SkyWidth * 16));
        for (int x = offset - SkyWidth * 16; x < view.Right; x += SkyWidth * 16)
        {
            Rectangle sky = new(x, top, SkyWidth * 16, Top * 16);
            if (!view.Intersects(sky))
                continue;
            float night = Night(tick), dusk = Sunset(tick);
            if (night < 1)
                Part(new(Layer.Sky), sky, view, Color.White * amount);
            if (dusk > 0)
                Part(new(Layer.Sky, 0, Phase.Dusk), sky, view, Color.White * (dusk * amount));
            if (night > 0)
                Part(new(Layer.Sky, 0, Phase.Night), sky, view, Color.White * (night * amount));
        }
    }

    internal static int TrainX(int tick) => SteelMap.RailLeft * 16 - 960 + tick % 1800 * 5;
    internal static int Tremor(int tick, float tracks = 0)
    {
        float train = SteelLawSystem.Alert == 3 ? 0 : Math.Clamp(1 - Math.Abs(TrainX(tick) + 480 - SteelRooms.Door(26).X * 16) / 720f, 0, 1);
        return (int)Math.Round(3 * Math.Max(train, tracks) * Math.Sin(tick * .85));
    }

    private void Layers(Layer layer, int index, Rectangle area, Rectangle clip, int tick, Color tint)
    {
        float night = Night(tick);
        if (night < 1)
            Part(new(layer, index), area, clip, tint.MultiplyRGBA(Color.Lerp(Color.White, new(255, 192, 164), Sunset(tick))));
        if (night > 0)
            Part(new(layer, index, Phase.Night), area, clip, tint * night);
    }

    internal void Street(Point camera, Rectangle clip, int tick, Color tint)
    {
        int floor = HarborMap.Ground * 16 - camera.Y;
        for (int x = SteelMap.Coast; x < SteelMap.PierEnd; x += Block)
        {
            Rectangle area = new(x * 16 - camera.X, floor - Top * 16, Block * 16, Top * 16);
            if (area.Intersects(clip))
                Layers(Layer.Street, x, area, clip, tick, tint);
        }
        Rectangle rail = new(SteelMap.RailLeft * 16 - camera.X, SteelMap.Rail * 16 - camera.Y - 104,
            (SteelMap.RailRight - SteelMap.RailLeft) * 16, 104);
        Rectangle train = new(TrainX(tick) - camera.X, rail.Y, 960, 104);
        if (SteelLawSystem.Alert < 3 && train.Intersects(rail) && train.Intersects(clip))
            Layers(Layer.Train, 0, train, Rectangle.Intersect(clip, rail), tick, tint);
        // Signal heads share the city's alert. Train and shutters never alter tile collision.
        for (int x = SteelMap.Coast + 68; x < SteelMap.Quay; x += 144)
        {
            int px = x * 16 - camera.X;
            Fill(Rectangle.Intersect(clip, new(px, floor - 116, 6, 116)), new Color(35, 55, 73).MultiplyRGBA(tint));
            Fill(Rectangle.Intersect(clip, new(px - 7, floor - 150, 20, 44)), new Color(22, 37, 48).MultiplyRGBA(tint));
            bool stop = SteelLawSystem.Alert > 0 || (tick / 600 + x) % 3 == 0;
            Fill(Rectangle.Intersect(clip, new(px - 3, floor - (stop ? 146 : 122), 12, 12)),
                (stop ? Color.OrangeRed : Color.Aquamarine).MultiplyRGBA(tint));
        }
        if (SteelLawSystem.Alert == 0) return;
        int height = Math.Min(100, SteelLawSystem.AlertAge * 3);
        for (int id = 21; id <= 27; id++)
        {
            if (id == 25 && SteelLawSystem.Alert < 3) continue;
            Point door = SteelRooms.Door(id);
            int x = door.X * 16 + 8 - camera.X, y = door.Y * 16 - camera.Y - 100;
            Fill(Rectangle.Intersect(clip, new(x - 49, y, 98, height)), new Color(46, 63, 79).MultiplyRGBA(tint));
            for (int n = 0; n < height; n += 8)
                Fill(Rectangle.Intersect(clip, new(x - 48, y + n, 96, 4)), new Color(103, 126, 142).MultiplyRGBA(tint));
            Fill(Rectangle.Intersect(clip, new(x - 48, y + height, 96, 4)), Color.OrangeRed.MultiplyRGBA(tint));
        }
    }

    internal void Wall(int id, Point camera, int tick, float tracks = 0)
    {
        Rectangle hall = Bounds(id, camera);
        Layers(Layer.Room, id, hall, hall, tick, Color.White);
        if (id == 26)
        {
            int shake = Tremor(tick, tracks);
            Rectangle bowl = new(hall.Center.X + 120 + shake, hall.Bottom - 68 - Math.Abs(shake), 64, 36);
            Part(new(Layer.Bowl), bowl, hall, Color.White);
        }
    }

    internal void Opening(int id, Point camera, int tick, float reveal)
    {
        if (reveal >= 1)
            return;
        Rectangle room = Bounds(id, camera);
        // Open bays between the piers still show the sky until the facade dissolves.
        Background(camera, room, tick, (1 - reveal) * (1 - reveal));
        Street(camera, room, tick, Color.White * (1 - reveal));
    }

    internal void Surround(int id, Point camera, Rectangle view, int tick, float reveal)
    {
        Rectangle room = Bounds(id, camera);
        void Margin(Rectangle area)
        {
            if (area.Width <= 0 || area.Height <= 0)
                return;
            Rectangle clip = Rectangle.Intersect(area, view);
            if (clip.IsEmpty)
                return;
            Fill(clip, new(25, 36, 55));
            Background(camera, clip, tick, 1);
            Street(camera, clip, tick, Color.White);
            Fill(clip, new Color(6, 11, 29) * (.69f * reveal));
        }
        Margin(new(view.X, view.Y, view.Width, room.Top - view.Y));
        Margin(new(view.X, room.Bottom, view.Width, view.Bottom - room.Bottom));
        Margin(new(view.X, room.Y, room.Left - view.X, room.Height));
        Margin(new(room.Right, room.Y, view.Right - room.Right, room.Height));
    }
}
