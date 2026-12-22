using System;
using System.Collections.Generic;
using FracturedRefrain.Content.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed partial class GrandLibraryWorldSystem
{
    public static bool LibraryShellIntact { get; private set; }
    private static bool shellDirty;
    private static bool[,] shellVisited;
    private static readonly Queue<Point> shellExterior = new();

    // Include the two-block eaves, the foundation and one cell outside each edge.
    private static Rectangle ShellArea => new(SurfaceBounds.Left - 3, SurfaceBounds.Top - 1,
        SurfaceBounds.Width + 6, VaultBounds.Top - SurfaceBounds.Top + 2);

    internal static void MarkShellChanged(int x, int y, int size = 1)
    {
        if (LibraryShellIntact && !shellDirty && Main.netMode != NetmodeID.MultiplayerClient &&
            ShellArea.Intersects(new Rectangle(x, y, size, size)))
            shellDirty = true;
    }

    public override void PostWorldLoad() => CheckShell();
    public override void PreSaveAndQuit() => CheckShell();

    public override void PostUpdateEverything()
    {
        // Wait for multi-tile edits and server packets to finish. Also catch direct tile writes.
        if (shellDirty || Main.GameUpdateCount % 120 == 0)
            CheckShell(announce: true);
    }

    private static void CheckShell(bool announce = false)
    {
        shellDirty = false;
        if (!LibraryShellIntact || Main.netMode == NetmodeID.MultiplayerClient || ShellClosed())
            return;

        LibraryShellIntact = false;
        if (!announce)
            return;
        const string key = TextKey + "ShellBreached";
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.WorldData);
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), Color.Wheat);
        }
        else
            Main.NewText(Language.GetTextValue(key), Color.Wheat);
    }

    private static bool ShellClosed()
    {
        Rectangle hall = SurfaceBounds, area = ShellArea, shaft = ShaftBounds;
        if (hall.Width != 65 || hall.Height != 37 || VaultBounds.Top != hall.Bottom + 13 ||
            !WorldGen.InWorld(area.Left, area.Top, 1) || !WorldGen.InWorld(area.Right - 1, area.Bottom - 1, 1))
            return false;

        // Search only exterior-connected space. Every storey and the roof cavity count,
        // even when interior partitions isolate them from the main reading room.
        shellVisited ??= new bool[area.Width, area.Height];
        Array.Clear(shellVisited);
        shellExterior.Clear();
        void Visit(int x, int y)
        {
            if (!area.Contains(x, y) || shellVisited[x - area.Left, y - area.Top])
                return;
            shellVisited[x - area.Left, y - area.Top] = true;
            if (!SealedTile(x, y))
                shellExterior.Enqueue(new Point(x, y));
        }

        for (int x = area.Left; x < area.Right; x++)
        {
            Visit(x, area.Top);
            if (!shaft.Contains(x, area.Bottom - 1))
                Visit(x, area.Bottom - 1);
        }
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Visit(area.Left, y);
            Visit(area.Right - 1, y);
        }
        while (shellExterior.TryDequeue(out Point p))
        {
            int roof = hall.Top + Math.Abs(p.X - hall.Center.X) / 4;
            if (p.X > hall.Left && p.X < hall.Right - 1 && p.Y >= roof + 2 && p.Y < hall.Bottom - 1)
                return false;
            Visit(p.X - 1, p.Y);
            Visit(p.X + 1, p.Y);
            Visit(p.X, p.Y - 1);
            Visit(p.X, p.Y + 1);
        }
        return true;
    }

    private static bool SealedTile(int x, int y)
    {
        Tile t = Main.tile[x, y];
        if (!t.HasTile)
            return false;
        if (y == BookshelfOrigin.Y + 4 && x >= BookshelfOrigin.X && x < BookshelfOrigin.X + 4 &&
            t.TileType == ModContent.TileType<SlidingBookshelfTile>())
            return true;
        if (!t.HasUnactuatedTile)
            return false;
        if ((x == SurfaceBounds.Left || x == SurfaceBounds.Right - 1) &&
            y >= SurfaceBounds.Bottom - 4 && y < SurfaceBounds.Bottom - 1 &&
            (TileLoader.IsClosedDoor(t) || TileLoader.CloseDoorID(t) >= 0))
            return true;
        return Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }
}
