using System;
using System.Collections.Generic;
using FracturedRefrain.Content.Items.Placeable;
using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Subworlds;

internal static class FirmamentTerrain
{
    internal const int LandingY = 1170;
    private static ushort Glass => (ushort)ModContent.TileType<FirmamentShardTile>();

    internal static bool TryBuildRemnants(out int riftX)
    {
        riftX = 0;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        // Reserve five disjoint bands. Keep the spawn shaft and both oceans clear.
        List<Rectangle> sites = new();
        for (int band = 1; band <= 5; band++)
        {
            int center = Main.maxTilesX * band / 6;
            for (int step = 0; step <= Main.maxTilesX / 12 - 45; step += 6)
            {
                int x = center + (step % 12 == 0 ? step : -step);
                if (Math.Abs(x - Main.maxTilesX / 2) < 96 || Math.Abs(x - Main.spawnTileX) < 96)
                    continue;
                int y = band == 3 ? 94 : 102 + (step + band * 7) % 14;
                Rectangle site = new(x - 40, y - 30, 81, 57);
                if (!Vacant(site))
                    continue;
                sites.Add(site);
                if (band == 3)
                    riftX = x;
                break;
            }
        }
        if (riftX == 0 || sites.Count < 4)
            return false;

        foreach (Rectangle site in sites)
        {
            int x = site.Center.X;
            int y = site.Top + 30;
            bool rift = x == riftX;
            Island(x, y, rift ? 35 : 21 + x % 10, 15, rift);
            if (rift)
                Arch(x, y, 14, 22);
            else
            {
                Spire(x - 9, y, 7 + x % 8);
                Spire(x + 8, y, 5);
            }
            Frame(site);
            if (Main.netMode == NetmodeID.Server)
                for (int i = site.Left; i < site.Right; i += 48)
                    for (int j = site.Top; j < site.Bottom; j += 48)
                        NetMessage.SendTileSquare(-1, i, j, Math.Min(48, site.Right - i), Math.Min(48, site.Bottom - j));
        }
        return true;
    }

    private static bool Vacant(Rectangle site)
    {
        if (!WorldGen.InWorld(site.Left, site.Top, 45) || !WorldGen.InWorld(site.Right, site.Bottom, 45))
            return false;
        foreach (Player player in Main.ActivePlayers)
            if (player.Hitbox.Intersects(new Rectangle(site.X * 16, site.Y * 16, site.Width * 16, site.Height * 16)))
                return false;
        foreach (Chest chest in Main.chest)
            if (chest != null && site.Intersects(new Rectangle(chest.x, chest.y, 2, 2)))
                return false;
        foreach (Point16 position in TileEntity.ByPosition.Keys)
            if (site.Contains(position.X, position.Y))
                return false;
        for (int x = site.Left; x < site.Right; x++)
            for (int y = site.Top; y < site.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || tile.WallType != WallID.None || tile.LiquidAmount != 0 || tile.HasActuator ||
                    tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire)
                    return false;
            }
        return true;
    }

    internal static void BuildSky()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        int center = Main.maxTilesX / 2;
        Main.spawnTileX = center;
        Main.spawnTileY = LandingY;
        Island(center, LandingY, 56, 25, true);
        Arch(center, LandingY, 18, 26);

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 10; i++)
            {
                int x = center + side * (110 + i * 140);
                int y = 1080 + (i * 83 + side * 31 + 50) % 145;
                Island(x, y, 19 + i % 4 * 6, 13, false);
                Spire(x + side * 7, y, 6 + i % 8);
            }

            for (int i = 0; i < 9; i++)
            {
                int x = center + side * (102 + 162 * i);
                int y = 648 + (i * 107 + 79 + side * 69) % 254;
                int radius = 36 + (i * 13 + 7 * side + 12) % 31;
                Island(x, y, radius, 32, true);
                Arch(x, y, radius / 2, 28 + i % 4 * 5);
                if (i % 2 == 1)
                    HangingRuins(x, y, radius);
                Spire(x - radius + 8, y, 10);
                Spire(x + radius - 8, y, 16);
                if (i % 2 == 0)
                    Treasure(x - 1, y - 1, i / 2);
            }

            // Stagger short shelves beside the central flight path between tiers.
            for (int i = 0; i < 9; i++)
                Island(center + side * (34 + i % 3 * 9), 1080 - i * 79 + side * 18, 12, 8, false);
        }

        const int floor = 360;
        Island(center, floor, 216, 54, true);
        for (int side = -1; side <= 1; side += 2)
        {
            int tower = center + side * 174;
            Arch(tower, floor, 26, 80);
            Spire(tower + 26 * side, floor - 80, 38);
            Spire(tower - 26 * side, floor - 80, 22);
            for (int level = 0; level < 3; level++)
                Island(tower + side * (80 + level * 44), floor + 30 - level * 45, 20, 13, true);
        }
        // A detached, hollow crown over the open combat floor.
        for (int dx = -58; dx <= 58; dx++)
        {
            int y = 222 + Math.Abs(dx) / 2;
            for (int k = 0; k < 4; k++)
                Put(center + dx, y + k, k == 1 ? TileID.Sunplate : Glass);
        }
        Spire(center, 222, 17);
        Frame(new Rectangle(60, 190, Main.maxTilesX - 120, 1080));
    }

    private static void Put(int x, int y, ushort type) => Main.tile[x, y].ResetToType(type);

    private static void Island(int x, int y, int radius, int depth, bool paved)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            float t = 1f - Math.Abs(dx) / (float)radius;
            float fold = MathF.Abs(MathF.Sin((x + dx) * 0.32f));
            int bottom = 2 + (int)(depth * t * (0.65f + fold * 0.35f));
            for (int dy = 0; dy <= bottom; dy++)
            {
                ushort type = TileID.Cloud;
                if (paved && dy == 0)
                    type = TileID.Sunplate;
                else if ((paved && dy == 1) || dy > bottom - 3 && t > 0.3f)
                    type = Glass;
                else if (dy > bottom / 2)
                    type = TileID.RainCloud;
                Put(x + dx, y + dy, type);
            }
            if (Math.Abs(dx) % 11 == 3 && t > 0.25f)
                for (int k = 1; k <= 2 + (x + dx) % 6; k++)
                    Put(x + dx, y + bottom + k, Glass);
        }
    }

    private static void Spire(int x, int y, int height)
    {
        for (int h = 1; h <= height; h++)
        {
            int width = (height - h) * 4 / height;
            for (int dx = -width; dx <= width; dx++)
                Put(x + dx, y - h, dx == 0 && h < height / 2 ? TileID.Sunplate : Glass);
        }
    }

    private static void Arch(int x, int y, int radius, int height)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            for (int h = 1; h <= height; h++)
            {
                int width = h <= 3 || h >= height - 3 ? 4 : 2;
                for (int dx = -width; dx <= width; dx++)
                    Put(x + side * radius + dx, y - h, Math.Abs(dx) == 1 ? TileID.Sunplate : Glass);
            }
            // Leave a wide opening in the broken lintel for upward flight.
            for (int i = 0; i <= radius - 6; i++)
                for (int k = 0; k < 3; k++)
                    Put(x + side * (radius - i), y - height - i / 3 + k, k == 1 ? TileID.Sunplate : Glass);
        }
    }

    private static void HangingRuins(int x, int y, int radius)
    {
        // Suspended colonnade below the cloud, with a broken gallery on one side.
        int span = radius / 2;
        for (int side = -1; side <= 1; side += 2)
        {
            int column = x + span * side;
            int height = side == 1 ? 48 : 60;
            for (int h = 12; h <= height; h++)
                for (int dx = -2; dx <= 2; dx++)
                    Put(column + dx, y + h, Math.Abs(dx) == 1 ? TileID.Sunplate : Glass);
            for (int dx = -5; dx <= 5; dx++)
                for (int h = 0; h <= 7 - Math.Abs(dx); h++)
                    Put(column + dx, y + height + h, h == 0 ? TileID.Sunplate : Glass);
            for (int i = 0; i < span - 4; i++)
            {
                int ledge = column - side * i;
                Put(ledge, y + height - 3, TileID.Sunplate);
                Put(ledge, y + height - 2, Glass);
            }
        }
    }

    private static void Treasure(int x, int y, int index)
    {
        int id = WorldGen.PlaceChest(x, y, style: 13);
        if (id < 0)
            return;
        Item[] items = Main.chest[id].item;
        items[0].SetDefaults(index % 2 == 0 ? ItemID.Starfury : ItemID.ShinyRedBalloon);
        items[1].SetDefaults(ModContent.ItemType<FirmamentShardBlock>());
        items[1].stack = 40;
        items[2].SetDefaults(ItemID.GravitationPotion);
        items[2].stack = 3;
    }

    private static void Frame(Rectangle area)
    {
        for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
                if (Main.tile[x, y].HasTile && !Main.tileFrameImportant[Main.tile[x, y].TileType])
                    WorldGen.TileFrame(x, y, true);
    }
}
