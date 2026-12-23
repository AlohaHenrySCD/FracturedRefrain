using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class GrandLibraryView : ModSystem
{
    private Asset<Texture2D> facade, interior;
    private float reveal;
    private Point previous;
    private bool initialized;

    public override void Load()
    {
        facade = ModContent.Request<Texture2D>("FracturedRefrain/Common/Visuals/GrandLibraryView");
        interior = ModContent.Request<Texture2D>("FracturedRefrain/Common/Visuals/GrandLibraryInterior");
        On_Main.DrawPlayers_BehindNPCs += DrawBehindPlayers;
        On_ScreenDarkness.DrawFront += DrawBeforeDarkness;
    }

    public override void Unload()
    {
        On_ScreenDarkness.DrawFront -= DrawBeforeDarkness;
        On_Main.DrawPlayers_BehindNPCs -= DrawBehindPlayers;
    }

    public override void ClearWorld()
    {
        initialized = false;
        reveal = 0;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !LibraryShellIntact || !Main.LocalPlayer.active)
        {
            ClearWorld();
            return;
        }

        Point p = Main.LocalPlayer.Center.ToTileCoordinates();
        Rectangle hall = SurfaceBounds;
        int floor = hall.Bottom - 1;
        int roof = hall.Top + Math.Abs(p.X - hall.Center.X) / 4;
        bool inside = p.X > hall.Left && p.X < hall.Right - 1 && p.Y > roof && p.Y < floor;
        bool NearOpenDoor(int x)
        {
            if (Math.Abs(p.X - x) > 6 || Math.Abs(p.Y - (floor - 2)) > 4 ||
                !WorldGen.InWorld(x, floor - 2, 1))
                return false;
            Tile tile = Main.tile[x, floor - 2];
            return !tile.HasUnactuatedTile || TileLoader.CloseDoorID(tile) >= 0;
        }

        // Closing either door never swaps an occupant back to the exterior view.
        float target = inside || NearOpenDoor(hall.Left) || NearOpenDoor(hall.Right - 1) ? 1f : 0f;
        if (!initialized || Math.Abs(p.X - previous.X) + Math.Abs(p.Y - previous.Y) > 12)
            reveal = target;
        else
            reveal += MathHelper.Clamp(target - reveal, -.055f, .085f);
        previous = p;
        initialized = true;
    }

    private static bool Visible => Main.netMode != NetmodeID.Server && !Main.gameMenu && HasLibrary &&
        !Main.mapFullscreen && Main.LocalPlayer.active;

    internal static Rectangle Screen(Rectangle tiles) => new(tiles.X * 16 - (int)Main.screenPosition.X,
        tiles.Y * 16 - (int)Main.screenPosition.Y, tiles.Width * 16, tiles.Height * 16);

    private float Cutaway => MathHelper.SmoothStep(0f, 1f, reveal);
    private static Color Ambient => Main.dayTime ? Color.White : new Color(155, 158, 184);

    // After the terrain, before seated players and town NPCs. The transparent room
    // openings leave the actual shelves, doors, platforms and shaft accessible.
    private void DrawBehindPlayers(On_Main.orig_DrawPlayers_BehindNPCs orig, Main main)
    {
        if (Visible && LibraryShellIntact && interior.IsLoaded && facade.IsLoaded)
        {
            Rectangle hall = Screen(SurfaceBounds);
            if (FacadeArea(hall).Intersects(new Rectangle(0, 0, Main.screenWidth, Main.screenHeight)))
                DrawRooms(hall);
        }
        orig(main);
    }

    private void DrawRooms(Rectangle hall)
    {
        float cutaway = Cutaway;
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (cutaway > 0f)
                ShadeOutside(hall, new Color(21, 19, 38) * (.35f * cutaway));

            // Keep the finished roof over the gray-brick steps even behind the translucent
            // facade. The original eaves extend two tiles beyond each side wall.
            const int roofHeight = 9 * 16;
            Color tint = Color.Lerp(Ambient, Color.White, cutaway);
            Texture2D texture = interior.Value;
            Main.spriteBatch.Draw(texture, new Rectangle(hall.X, hall.Y, hall.Width, roofHeight),
                new Rectangle(0, 0, hall.Width, roofHeight), tint);
            Rectangle beam = new(288, roofHeight - 16, 32, 16);
            Main.spriteBatch.Draw(texture, new Rectangle(hall.X - 32, hall.Y + beam.Y, 32, 16), beam, tint);
            Main.spriteBatch.Draw(texture, new Rectangle(hall.Right, hall.Y + beam.Y, 32, 16), beam, tint);

            if (cutaway > 0f)
            {
                Color indoor = Color.White * cutaway;
                DrawRoomBackdrop(texture, hall, roofHeight / 16, indoor);
                DrawWashstand(texture, indoor);
            }
            DrawFacade(Main.spriteBatch, hall, foreground: false);
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    // This pass runs after terrain. Keep moved furniture visible outside the
    // original cutouts by drawing only contiguous stretches of empty room or timber.
    private static void DrawRoomBackdrop(Texture2D texture, Rectangle hall, int firstRow, Color tint)
    {
        Rectangle tiles = SurfaceBounds;
        for (int row = firstRow; row < tiles.Height - 1; row++)
        {
            int start = 0;
            for (int col = 0; col <= tiles.Width; col++)
            {
                if (col < tiles.Width)
                {
                    Tile tile = Main.tile[tiles.X + col, tiles.Y + row];
                    bool shimmer = tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Shimmer;
                    if (!shimmer && (!tile.HasTile || tile.TileType == TileID.WoodBlock))
                        continue;
                }
                if (col > start)
                {
                    Rectangle source = new(start * 16, row * 16, (col - start) * 16, 16);
                    Main.spriteBatch.Draw(texture, new Vector2(hall.X + source.X, hall.Y + source.Y), source, tint);
                }
                start = col + 1;
            }
        }
    }

    private static void DrawWashstand(Texture2D texture, Color tint)
    {
        int x = SurfaceBounds.Center.X, y = SurfaceBounds.Bottom - 1;
        if (!LibraryWashbasin.HasCabinet(x, y))
            return;

        int left = x + LibraryWashbasin.Left, top = y + LibraryWashbasin.Top;
        Rectangle cabinet = Screen(new Rectangle(left, top, LibraryWashbasin.Width, LibraryWashbasin.Height));

        // Match the adjacent brass post caps and the drawers under the attic books.
        // Leave the entire 48px opening to Terraria's platforms and animated liquid.
        Rectangle cap = new(0, 274, 16, 16);
        Main.spriteBatch.Draw(texture, new Vector2(cabinet.X, cabinet.Y), cap, tint);
        Main.spriteBatch.Draw(texture, new Vector2(cabinet.Right - 16, cabinet.Y), cap, tint);

        // A pump may lower the water below the platform. Expose the lower row
        // instead of hiding the last of the liquid behind a false drawer front.
        for (int i = left + 1; i < left + LibraryWashbasin.Width - 1; i++)
            if (Main.tile[i, top].LiquidAmount < byte.MaxValue && Main.tile[i, top + 1].LiquidAmount > 0)
                return;

        Main.spriteBatch.Draw(texture, new Vector2(cabinet.X, cabinet.Y + 16),
            new Rectangle(160, 238, 80, 16), tint);
    }

    private Rectangle FacadeArea(Rectangle hall)
    {
        Texture2D texture = facade.Value;
        return new(hall.Center.X - texture.Width / 2, hall.Bottom - texture.Height, texture.Width, texture.Height);
    }

    private void DrawBeforeDarkness(On_ScreenDarkness.orig_DrawFront orig, SpriteBatch batch)
    {
        if (Visible)
        {
            ModContent.GetInstance<GrandLibraryFog>().DrawForeground(batch);
            Rectangle hall = Screen(SurfaceBounds);
            if (LibraryShellIntact && facade.IsLoaded && hall.Intersects(new Rectangle(0, 0, Main.screenWidth, Main.screenHeight)))
                DrawFacade(batch, hall, foreground: true);
        }
        orig(batch);
    }

    // The tower and eaves sit behind anyone flying over the actual roof. Only the
    // occupied volume goes in front of other players, NPCs, drops and torch sparks.
    private void DrawFacade(SpriteBatch batch, Rectangle hall, bool foreground)
    {
        if (reveal >= 1f)
            return;

        Rectangle face = FacadeArea(hall);
        Color tint = Ambient * (.9f * (1f - Cutaway));
        Rectangle player = Main.LocalPlayer.Hitbox;
        player.Offset(-(int)Main.screenPosition.X, -(int)Main.screenPosition.Y);
        player.Inflate(12, 8);

        void Paint(Rectangle area)
        {
            if (area.Width <= 0 || area.Height <= 0)
                return;
            Rectangle source = area;
            source.Offset(-face.X, -face.Y);
            batch.Draw(facade.Value, area, source, tint);
        }

        void Panel(Rectangle area)
        {
            // Draw the local player's patch exactly once, behind them during the fade.
            Rectangle patch = Rectangle.Intersect(area, player);
            if (!foreground)
            {
                Paint(patch);
                return;
            }
            if (patch.IsEmpty)
            {
                Paint(area);
                return;
            }
            Paint(new(area.X, area.Y, area.Width, patch.Top - area.Top));
            Paint(new(area.X, patch.Bottom, area.Width, area.Bottom - patch.Bottom));
            Paint(new(area.X, patch.Top, patch.Left - area.Left, patch.Height));
            Paint(new(patch.Right, patch.Top, area.Right - patch.Right, patch.Height));
        }

        void Row(int y, int height, int inset)
        {
            int left = hall.Left + inset, right = hall.Right - inset;
            if (!foreground)
            {
                Paint(new(face.Left, y, left - face.Left, height));
                Paint(new(right, y, face.Right - right, height));
            }
            Panel(new(left, y, right - left, height));
        }

        // Match Hall's four-tile steps. The outer wall columns are solid to the lintels.
        if (!foreground)
            Paint(new(face.X, face.Y, face.Width, hall.Top + 16 - face.Top));
        for (int row = 1; row < 8; row++)
            Row(hall.Top + row * 16, 16, (33 - row * 4) * 16);
        int doorTop = hall.Bottom - 4 * 16;
        Row(hall.Top + 8 * 16, doorTop - hall.Top - 8 * 16, 16);

        // The hinge and outward swing are transparent. Leave a second tile clear for
        // an inward swing, even if somebody else opened the door across the screen.
        int leftDoor = hall.Left + (OpenLeaf(SurfaceBounds.Left + 1) ? 32 : 16);
        int rightDoor = hall.Right - (OpenLeaf(SurfaceBounds.Right - 2) ? 32 : 16);
        Panel(new(leftDoor, doorTop, rightDoor - leftDoor, 48));
    }

    private static bool OpenLeaf(int x)
    {
        int y = SurfaceBounds.Bottom - 3;
        if (!WorldGen.InWorld(x, y, 1))
            return false;
        Tile leaf = Main.tile[x, y];
        return leaf.HasUnactuatedTile && TileLoader.CloseDoorID(leaf) >= 0;
    }

    private static void ShadeOutside(Rectangle r, Color color)
    {
        Fill(new Rectangle(0, 0, Main.screenWidth, r.Top), color);
        Fill(new Rectangle(0, r.Bottom, Main.screenWidth, Main.screenHeight - r.Bottom), color);
        Fill(new Rectangle(0, r.Top, r.Left, r.Height), color);
        Fill(new Rectangle(r.Right, r.Top, Main.screenWidth - r.Right, r.Height), color);
    }

    private static void Fill(Rectangle area, Color color)
    {
        if (area.Width > 0 && area.Height > 0)
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, new Rectangle(0, 0, 1, 1), color);
    }
}
