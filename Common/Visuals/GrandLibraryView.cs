using System;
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
    private Asset<Texture2D> facade;
    private float reveal;
    private Point previous;
    private bool initialized;

    public override void Load()
    {
        facade = ModContent.Request<Texture2D>("FracturedRefrain/Common/Visuals/GrandLibraryView");
        On_ScreenDarkness.DrawFront += DrawBeforeDarkness;
    }

    public override void Unload() => On_ScreenDarkness.DrawFront -= DrawBeforeDarkness;

    public override void ClearWorld()
    {
        initialized = false;
        reveal = 0;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !HasLibrary || !Main.LocalPlayer.active)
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

    // Draw the small patch under the local avatar before players. This keeps the player
    // in front of the door during its fade, without exposing a hole in the facade.
    private static Rectangle PlayerPatch(Rectangle hall)
    {
        Rectangle player = Main.LocalPlayer.Hitbox;
        player.Offset(-(int)Main.screenPosition.X, -(int)Main.screenPosition.Y);
        player.Inflate(12, 8);
        return Rectangle.Intersect(hall, player);
    }

    public override void PostDrawTiles()
    {
        if (!Visible)
            return;
        Rectangle hall = Screen(SurfaceBounds);
        Rectangle screen = new(0, 0, Main.screenWidth, Main.screenHeight);
        if (!screen.Intersects(hall))
            return;
        Rectangle patch = PlayerPatch(hall);
        if (reveal == 0f && patch.IsEmpty)
            return;

        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            float cutaway = MathHelper.SmoothStep(0f, 1f, reveal);
            if (cutaway < 1f && facade.IsLoaded)
                DrawFacade(Main.spriteBatch, hall, patch, cutaway);
            if (cutaway > 0f)
            {
                Color shade = new Color(21, 19, 38) * (.62f * cutaway);
                ShadeOutside(hall, shade);
                // Follow the same four-tile roof steps as the builder.
                for (int row = 0; row < 8; row++)
                {
                    int width = (32 - (row + 1) * 4 + 1) * 16;
                    int y = hall.Top + row * 16;
                    Fill(new Rectangle(hall.Left, y, width, 16), shade);
                    Fill(new Rectangle(hall.Right - width, y, width, 16), shade);
                }
            }
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    // Main has finished drawing players, projectiles and drops. Its world batch is
    // still open here, before darkness, scene filters and UI.
    private void DrawBeforeDarkness(On_ScreenDarkness.orig_DrawFront orig, SpriteBatch batch)
    {
        if (Visible)
        {
            ModContent.GetInstance<GrandLibraryFog>().DrawForeground(batch);
            DrawForeground(batch);
        }
        orig(batch);
    }

    private void DrawForeground(SpriteBatch batch)
    {
        Rectangle screen = new(0, 0, Main.screenWidth, Main.screenHeight);
        Rectangle hall = Screen(SurfaceBounds);
        if (reveal >= 1f || !facade.IsLoaded || !screen.Intersects(hall))
            return;
        float cutaway = MathHelper.SmoothStep(0f, 1f, reveal);
        Rectangle patch = PlayerPatch(hall);
        if (patch.IsEmpty)
        {
            DrawFacade(batch, hall, hall, cutaway);
            return;
        }
        DrawFacade(batch, hall, new Rectangle(hall.Left, hall.Top, hall.Width, patch.Top - hall.Top), cutaway);
        DrawFacade(batch, hall, new Rectangle(hall.Left, patch.Bottom, hall.Width, hall.Bottom - patch.Bottom), cutaway);
        DrawFacade(batch, hall, new Rectangle(hall.Left, patch.Top, patch.Left - hall.Left, patch.Height), cutaway);
        DrawFacade(batch, hall, new Rectangle(patch.Right, patch.Top, hall.Right - patch.Right, patch.Height), cutaway);
    }

    private void DrawFacade(SpriteBatch batch, Rectangle hall, Rectangle area, float cutaway)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;
        Rectangle source = area;
        source.Offset(-hall.X, -hall.Y);
        Color ambient = Main.dayTime ? Color.White : new Color(155, 158, 184);
        batch.Draw(facade.Value, area, source, ambient * (1f - cutaway));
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
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, color);
    }
}
