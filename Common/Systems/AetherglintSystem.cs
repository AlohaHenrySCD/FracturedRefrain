using System;
using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Common.Hardmode.Foundry;
using FracturedRefrain.Content.SkyOre;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

public sealed class AetherglintSystem : ModSystem
{
    private const string SeededKey = "AetherglintSeeded";
    private const string Arrival = "Mods.FracturedRefrain.SkyOre.Arrival";
    private const int Edge = 60, Top = 50, MinCenterY = 86;
    private const int ScanBudget = 4096, AttemptLimit = 512;
    private static int Target => Main.maxTilesX >= 8400 ? 240 : Main.maxTilesX >= 6400 ? 180 : 120;

    private readonly Point[] clouds = new Point[512];
    private bool seeded, checkedWorld, wasNight;
    private int scanX, scanY, bottom, cloudCount, oreCount, attempts, clustersLeft;

    public override void ClearWorld()
    {
        seeded = checkedWorld = wasNight = false;
        scanX = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // During single-player travel the destination may already be current when the source saves.
        if (seeded)
            tag[SeededKey] = true;
    }

    public override void LoadWorldData(TagCompound tag) => seeded = tag.GetBool(SeededKey);

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Main.hardMode || WorldGen.gen ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;

        bool dawn = wasNight && Main.dayTime;
        wasNight = !Main.dayTime;
        if (scanX == 0)
        {
            if (!dawn && (seeded || checkedWorld))
                return;
            checkedWorld = true;
            bottom = Math.Min((int)Main.worldSurface, Main.maxTilesY - Edge);
            if (bottom < MinCenterY + 7 || Main.maxTilesX <= 2 * Edge)
                return;
            scanX = Edge;
            scanY = Top;
            cloudCount = oreCount = attempts = 0;
            clustersLeft = seeded ? 3 : Target / 8;
        }

        ushort ore = (ushort)ModContent.TileType<AetherglintOreTile>();
        if (scanX < Main.maxTilesX - Edge)
        {
            Scan(ore);
            if (scanX == Main.maxTilesX - Edge &&
                (cloudCount == 0 || oreCount > Target - 8 || seeded && oreCount >= Target / 2))
                scanX = 0;
            return;
        }

        for (int i = 0; i < 8 && attempts < AttemptLimit; i++)
        {
            attempts++;
            if (!TryPlace(ore))
                continue;
            if (!seeded)
            {
                // Persist the first successful write even if a save interrupts the rest of the pass.
                seeded = true;
                Color glow = new(157, 232, 255);
                if (Main.netMode == NetmodeID.Server)
                    ChatHelper.BroadcastChatMessage(NetworkText.FromKey(Arrival), glow);
                else
                    Main.NewText(Language.GetTextValue(Arrival), glow);
            }
            clustersLeft--;
            break;
        }
        if (clustersLeft == 0 || attempts == AttemptLimit || oreCount > Target - 8)
            scanX = 0;
    }

    private static bool Cloud(Tile t) => t.HasUnactuatedTile && t.TileType is TileID.Cloud or TileID.RainCloud;

    private void Scan(ushort ore)
    {
        for (int i = 0; i < ScanBudget && scanX < Main.maxTilesX - Edge; i++)
        {
            Tile t = Main.tile[scanX, scanY];
            if (t.HasTile && t.TileType == ore)
                oreCount++;
            else if (Cloud(t) && (!Main.tile[scanX, scanY + 1].HasTile || !Main.tile[scanX, scanY - 1].HasTile))
            {
                // Reservoir sampling keeps both coasts represented even in heavily built worlds.
                int slot = cloudCount < clouds.Length ? cloudCount : Main.rand.Next(cloudCount + 1);
                if (slot < clouds.Length)
                    clouds[slot] = new Point(scanX, scanY);
                cloudCount++;
            }
            if (++scanY == bottom)
            {
                scanY = Top;
                scanX++;
            }
        }
    }

    private bool TryPlace(ushort ore)
    {
        Point anchor = clouds[Main.rand.Next(Math.Min(cloudCount, clouds.Length))];
        if (!Cloud(Main.tile[anchor.X, anchor.Y]))
            return false;
        bool above = !Main.tile[anchor.X, anchor.Y - 1].HasTile &&
            (Main.tile[anchor.X, anchor.Y + 1].HasTile || Main.rand.NextBool());
        int x = anchor.X + Main.rand.Next(-12, 13);
        int y = anchor.Y + (above ? -1 : 1) * Main.rand.Next(8, 25);
        // Stay below the Firmament return path even when the island is close to the ceiling.
        if (x < Edge + 2 || x >= Main.maxTilesX - Edge - 2 || y < MinCenterY || y > bottom - 7 ||
            !Vacant(new Rectangle(x - 6, y - 6, 13, 13)))
            return false;

        // Every prefix of length 8..14 is connected. Leave enough ore for a whole final cluster.
        ReadOnlySpan<Point> shape =
        [
            new(0, 0), new(-1, 0), new(1, 0), new(0, 1), new(0, -1), new(-1, 1), new(1, -1),
            new(-2, 0), new(-1, -1), new(1, 1), new(2, 0), new(0, 2), new(-2, 1), new(0, -2)
        ];
        int remaining = Target - oreCount;
        int count = remaining <= 15 ? Math.Min(remaining, 14) : Main.rand.Next(8, Math.Min(14, remaining - 8) + 1);
        // 15 is the only remainder above 7 that cannot be split into clusters of 8..14.
        if (remaining - count == 15)
            count += count == 14 ? -1 : 1;
        int dx = Main.rand.NextBool() ? 1 : -1;
        int dy = Main.rand.NextBool() ? 1 : -1;
        foreach (Point p in shape[..count])
            Main.tile[x + p.X * dx, y + p.Y * dy].ResetToType(ore);
        foreach (Point p in shape[..count])
            WorldGen.TileFrame(x + p.X * dx, y + p.Y * dy, true);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, x - 3, y - 3, 7, 7);
        oreCount += count;
        return true;
    }

    private static bool Vacant(Rectangle area)
    {
        if (area.Intersects(GrandLibraryWorldSystem.SurfaceBounds) ||
            area.Intersects(GrandLibraryWorldSystem.ShaftBounds) || area.Intersects(GrandLibraryWorldSystem.VaultBounds) ||
            area.Intersects(FoundryWorld.Bounds) || area.Intersects(new Rectangle(Expedition.SiteX - 12, Expedition.SiteY - 10, 25, 21)))
            return false;
        for (int x = area.Left; x < area.Right; x++)
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Tile t = Main.tile[x, y];
            if (t.HasTile || t.WallType != WallID.None || t.LiquidAmount != 0 || t.HasActuator || t.IsActuated ||
                t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || TileEntity.ByPosition.ContainsKey(new Point16(x, y)))
                return false;
        }
        Rectangle pixels = new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
        foreach (Player player in Main.ActivePlayers)
            if (player.WithinRange(pixels.Center.ToVector2(), 40 * 16)) return false;
        foreach (NPC npc in Main.ActiveNPCs)
            if (pixels.Intersects(npc.Hitbox)) return false;
        foreach (Item item in Main.ActiveItems)
            if (pixels.Intersects(item.Hitbox)) return false;
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (pixels.Intersects(projectile.Hitbox)) return false;
        foreach (Chest chest in Main.chest)
            if (chest != null && area.Intersects(new Rectangle(chest.x, chest.y, 2, 2))) return false;
        foreach (Sign sign in Main.sign)
            if (sign != null && area.Intersects(new Rectangle(sign.x, sign.y, 2, 2))) return false;
        return true;
    }
}
