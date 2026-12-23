using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Subworlds;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;

internal static class FinishTests
{
    internal static void Run(HarborSystem system, StarSeaSubworld sea)
    {
        var original = new TagCompound();
        system.SaveWorldData(original);
        if (!original.Remove("HarborFinishes"))
            throw new InvalidOperationException("New harbor lacks finish marker");

        // Reconstruct the old walls in the actual generated layout, including overlaps.
        var cells = new Dictionary<Point, ushort>();
        var kinds = new HashSet<ushort>();
        void Revert(Rectangle area)
        {
            for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
            {
                Tile t = Main.tile[x, y];
                if (!HarborFixtures.Finishes.TryGetValue(t.WallType, out var wall))
                    continue;
                cells.Add(new(x, y), t.WallType);
                kinds.Add(t.WallType);
                t.WallType = wall.Original;
                t.WallColor = wall.Original switch
                {
                    WallID.BlueDynasty => PaintID.DeepTealPaint,
                    WallID.Sail => PaintID.DeepRedPaint,
                    _ => PaintID.None
                };
            }
        }
        Revert(new Rectangle(2800, 750, 800, 294));
        for (int id = 0; id < HarborMap.Count; id++)
            Revert(HarborCity.Interior(id));
        if (kinds.Count != HarborFixtures.Finishes.Count)
            throw new InvalidOperationException("Missing harbor material");

        system.LoadWorldData(original);
        Main.netMode = NetmodeID.MultiplayerClient;
        HarborSystem.RefreshFinishes();
        if (Main.tile[3200, 814].WallType != WallID.DiamondGemspark)
            throw new InvalidOperationException("Client changed the harbor");
        Main.netMode = NetmodeID.SinglePlayer;
        sea.PostReadFile();
        foreach (var (p, expected) in cells)
            if (Main.tile[p.X, p.Y].WallType != expected || Main.tile[p.X, p.Y].WallColor != PaintID.None)
                throw new InvalidOperationException($"Wrong finish at {p}");

        // Player edits, a wall beyond the city and a tile above a replacement.
        Tile gap = Main.tile[3199, 814], paint = Main.tile[3201, 814], hidden = Main.tile[3200, 815];
        Tile unlit = Main.tile[3200, 813], outside = Main.tile[3200, 750], lamp = Main.tile[3200, 814];
        gap.WallType = WallID.None;
        paint.WallType = hidden.WallType = unlit.WallType = outside.WallType = lamp.WallType = WallID.DiamondGemspark;
        paint.WallColor = PaintID.RedPaint;
        hidden.IsWallInvisible = outside.IsWallFullbright = true;
        unlit.IsWallFullbright = false;
        system.LoadWorldData(original);
        sea.PostReadFile();
        if (gap.WallType != WallID.None || paint.WallType != WallID.DiamondGemspark || paint.WallColor != PaintID.RedPaint ||
            hidden.WallType != WallID.DiamondGemspark || !hidden.IsWallInvisible || unlit.WallType != WallID.DiamondGemspark ||
            outside.WallType != WallID.DiamondGemspark || !lamp.HasTile || lamp.TileType != TileID.Torches ||
            lamp.WallType != cells[new(3200, 814)])
            throw new InvalidOperationException("Finish refresh affected player edits or foreground");

        var saved = new TagCompound();
        system.SaveWorldData(saved);
        lamp.WallType = WallID.DiamondGemspark;
        system.LoadWorldData(saved);
        sea.PostReadFile();
        if (!saved.GetBool("HarborFinishes") || saved.GetInt("HarborVersion") != 6 || lamp.WallType != WallID.DiamondGemspark)
            throw new InvalidOperationException("Replaced a later player wall");
        gap.WallType = paint.WallType = hidden.WallType = unlit.WallType = lamp.WallType = cells[new(3200, 814)];
        paint.WallColor = PaintID.None;
        hidden.IsWallInvisible = outside.IsWallFullbright = false;
        outside.WallType = WallID.None;
        unlit.IsWallFullbright = true;
        Console.WriteLine($"PASS  {kinds.Count} harbor finishes, {cells.Count} wall cells, old save, player edits and reload");
    }
}
