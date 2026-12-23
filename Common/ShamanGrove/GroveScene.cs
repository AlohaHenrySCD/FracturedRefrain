using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.ShamanGrove;

// The client and the headless preview submit these same world-pixel rectangles.
// All clipping planes are tile boundaries, including along the roof stairs.
internal abstract class GroveScene
{
    internal enum Plate { Sky, Village, Soil, Outside, Rim, Leaves, Exterior }

    internal readonly record struct Image(Plate Plate, int Id = 0)
    {
        internal int Width => Plate == Plate.Exterior ? ExteriorHalf * 2 * GroveArt.Scale :
            Plate <= Plate.Soil ? GroveArt.Panel : GroveFacade.Width;
        internal int Height => Plate switch
        {
            Plate.Sky or Plate.Village => GroveArt.Height,
            Plate.Soil => GroveSoil.Height,
            Plate.Exterior => GroveArt.Top * GroveArt.Scale,
            _ => GroveFacade.Height
        };
        internal Color[] Render(Func<ushort, Color[]> wall) => Plate switch
        {
            Plate.Sky or Plate.Village => new GroveArt(Id, Plate == Plate.Sky).Pixels,
            Plate.Soil => new GroveSoil(Id).Pixels,
            Plate.Exterior => Exterior(wall),
            _ => new GroveFacade(Id, Plate).Pixels
        };
    }

    // The real street and the playable interior never use this plate. Sample
    // the same PNGs only for the distant neighbours and the door dissolve.
    private const int ExteriorHalf = 170;
    private static Color[] Exterior(Func<ushort, Color[]> wall)
    {
        const int scale = GroveArt.Scale, width = ExteriorHalf * 2 * scale;
        var pixels = new Color[width * GroveArt.Top * scale];
        var sheets = new Dictionary<ushort, Color[]>();
        foreach (var (p, type) in Grove.Structure.Value)
        {
            if (!sheets.TryGetValue(type, out var sheet))
                sheets.Add(type, sheet = wall(type));
            int x = (p.X + ExteriorHalf) * scale;
            int y = (p.Y - HarborMap.Ground + GroveArt.Top) * scale;
            int u = 8 + (1 + GroveWall.Variant(p.X + Grove.Center, p.Y)) * 36;
            for (int j = 0; j < scale; j++)
            for (int i = 0; i < scale; i++)
                pixels[(y + j) * width + x + i] = sheet[(44 + j * 16 / scale) * 468 + u + i * 16 / scale];
        }
        return pixels;
    }

    private void Distant(Point camera, Rectangle clip, Color tint) =>
        Part(new(Plate.Exterior), new((Grove.Center - ExteriorHalf) * 16 - camera.X,
            (HarborMap.Ground - GroveArt.Top) * 16 - camera.Y, ExteriorHalf * 32, GroveArt.Top * 16), clip, tint);

    protected abstract void Draw(Image image, Rectangle dest, Rectangle source, Color tint);

    internal static Rectangle Landscape(Point camera) => new(
        (Grove.Center - GroveArt.Half) * 16 - camera.X, (HarborMap.Ground - GroveArt.Top) * 16 - camera.Y,
        GroveArt.Half * 32, (GroveArt.Top + GroveArt.Depth) * 16);

    private void Part(Image image, Rectangle bounds, Rectangle clip, Color tint)
    {
        Rectangle dest = Rectangle.Intersect(bounds, clip);
        if (dest.IsEmpty || tint.A == 0)
            return;
        Rectangle src = new((dest.X - bounds.X) * image.Width / bounds.Width,
            (dest.Y - bounds.Y) * image.Height / bounds.Height,
            dest.Width * image.Width / bounds.Width, dest.Height * image.Height / bounds.Height);
        Draw(image, dest, src, tint);
    }

    private void Panorama(Plate layer, Rectangle area, Rectangle clip, Color tint, Rectangle? view = null)
    {
        if (layer == Plate.Soil)
        {
            area.Y += (GroveArt.Top - GroveSoil.Lip) * 16;
            area.Height = (GroveArt.Depth + GroveSoil.Lip) * 16;
        }
        area.Width = GroveArt.PanelTiles * 16;
        for (int panel = 0; panel < GroveArt.Panels; panel++, area.X += area.Width)
        {
            // Only the centre panel has suspension ropes and the secret latch.
            if (layer == Plate.Village && panel != GroveArt.Panels / 2)
                continue;
            if (area.Intersects(clip) && (!view.HasValue || area.Intersects(view.Value)))
                Part(new(layer, panel), area, clip, tint);
        }
    }

    internal void Sky(Point camera, Rectangle view, float opacity) =>
        Panorama(Plate.Sky, Landscape(camera), Landscape(camera), Color.White * opacity, view);

    internal void Ground(Point camera) =>
        Panorama(Plate.Soil, Landscape(camera), Landscape(camera), Color.White);

    private void Facade(int id, Point camera, Rectangle clip, float reveal, Color tint)
    {
        Rectangle bounds = GroveFacade.Bounds(id, camera);
        if (!bounds.Intersects(clip) || reveal >= 1)
            return;
        tint *= 1 - reveal;
        Part(new(Plate.Outside, id), bounds, clip, tint);
        for (int s = -1; s <= 1; s += 2)
        {
            Rectangle leaf = GroveFacade.Leaf(s, reveal);
            leaf.Offset(bounds.Center.X, bounds.Top + GroveFacade.Top * 16);
            if (leaf.Width == 0 || !leaf.Intersects(clip))
                continue;
            // Only a closed neighbour can cross a margin.
            Image doors = new(Plate.Leaves, HarborMap.Count);
            if (reveal == 0)
                Part(doors, bounds, Rectangle.Intersect(leaf, clip), tint);
            else
            {
                Rectangle source = GroveFacade.Leaf(s, 0);
                source.Offset(bounds.Center.X - bounds.Left, GroveFacade.Top * 16);
                Draw(doors, leaf, new(source.X / 2, source.Y / 2, source.Width / 2, source.Height / 2), tint);
            }
        }
    }

    internal void Street(Point camera, Rectangle view)
    {
        Rectangle area = Landscape(camera);
        if (!area.Intersects(view))
            return;
        Panorama(Plate.Village, area, area, Color.White, view);
        for (int id = HarborMap.Count; id < Grove.Secret; id++)
            if (GroveFacade.Bounds(id, camera).Intersects(view))
                Facade(id, camera, area, 0, Color.White);
    }

    internal void Opening(int id, Point camera, float reveal)
    {
        Rectangle bounds = GroveFacade.Bounds(id, camera);
        Distant(camera, bounds, Color.White * (1 - reveal));
        Facade(id, camera, bounds, reveal, Color.White);
    }

    internal void Surround(int id, Point camera, Rectangle view, float reveal)
    {
        Grove.House h = Grove.Building(id);
        int left = (h.Door.X - h.Span / 2) * 16 - camera.X;
        int right = left + h.Span * 16, floor = h.Floor * 16 - camera.Y;
        Rectangle area = Landscape(camera), bounds = GroveFacade.Bounds(id, camera);
        Color tint = GroveFacade.SurroundTint(reveal);
        void Margin(Rectangle clip)
        {
            if (!clip.Intersects(view))
                return;
            Panorama(Plate.Sky, area, clip, tint, view);
            Distant(camera, clip, tint);
            Panorama(Plate.Soil, area, clip, tint, view);
            for (int other = HarborMap.Count; other < Grove.Secret; other++)
                if (other != id)
                    Facade(other, camera, clip, 0, tint);
            Part(new(Plate.Rim, id), bounds, clip, Color.White * reveal);
            Facade(id, camera, clip, reveal, Color.White);
        }

        Margin(new(area.Left, area.Top, left - area.Left, area.Height));
        Margin(new(right, area.Top, area.Right - right, area.Height));
        Margin(new(left, floor, right - left, area.Bottom - floor));
        int ridge = floor - h.Ridge * 16;
        Margin(new(left, area.Top, right - left, ridge - area.Top));
        for (int col = 0; col < h.Span;)
        {
            int start = col, ceiling = h.Ceiling(col - h.Span / 2);
            while (++col < h.Span && h.Ceiling(col - h.Span / 2) == ceiling) { }
            if (ceiling < h.Ridge)
                Margin(new(left + start * 16, ridge, (col - start) * 16, (h.Ridge - ceiling) * 16));
        }
    }
}
