using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Arcade;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.Map;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class HiddenArcadeView : ModSystem
{
    public override void Load()
    {
        On_WorldMap.UpdateLighting += UpdateLighting;
        On_WorldMap.UpdateType += UpdateType;
        On_ScreenDarkness.DrawFront += DrawFront;
    }

    public override void Unload()
    {
        On_ScreenDarkness.DrawFront -= DrawFront;
        On_WorldMap.UpdateType -= UpdateType;
        On_WorldMap.UpdateLighting -= UpdateLighting;
    }

    // Lighting workers can sample off-screen, even before the first player update.
    // Skip new samples and tile refreshes without clearing previously explored cells.
    private static bool HiddenRow(int y) => y < FirmamentTerrain.SkyTop && SkyAiWorldSystem.HiddenArcades;

    private static bool UpdateLighting(On_WorldMap.orig_UpdateLighting orig, WorldMap map, int x, int y, byte light) =>
        !HiddenRow(y) && orig(map, x, y, light);

    private static bool UpdateType(On_WorldMap.orig_UpdateType orig, WorldMap map, int x, int y) =>
        !HiddenRow(y) && orig(map, x, y);

    private static Rectangle RoomBounds(Point center)
    {
        Rectangle area = SkyAiLayout.Protection(center);
        return new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
    }

    private static Rectangle LocalRoom()
    {
        // A portal can move the client above the boundary before the server corrects it.
        // Position alone must not reveal a room while its entrance is closed.
        if (!SkyAiWorldSystem.ChallengesOpen)
            return Rectangle.Empty;
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead || player.ghost || player.Center.Y >= FirmamentTerrain.SkyTop * 16 ||
            !SkyAiArcadeSceneEffect.Nearby(player, out _, out Point center))
            return Rectangle.Empty;
        return RoomBounds(center);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.gameMenu || !SkyAiWorldSystem.HiddenArcades)
            return;

        Rectangle room = LocalRoom();
        Vector2 inset = Main.GameViewMatrix.Translation;
        if (room.IsEmpty)
        {
            Main.screenPosition.Y = Math.Max(Main.screenPosition.Y, MathF.Ceiling(FirmamentTerrain.SkyTop * 16 - inset.Y));
            return;
        }

        // Clamp the visible viewport, not the unzoomed render target.
        static float Fit(float position, float inset, int size, int start, int end)
        {
            float min = MathF.Ceiling(start - inset), max = MathF.Floor(end - size + inset);
            return min <= max ? Math.Clamp(position, min, max) : (start + end - size) / 2f;
        }
        Main.screenPosition.X = Fit(Main.screenPosition.X, inset.X, Main.screenWidth, room.Left, room.Right);
        Main.screenPosition.Y = Fit(Main.screenPosition.Y, inset.Y, Main.screenHeight, room.Top, room.Bottom);
    }

    // A viewport can exceed the room, or change zoom after the camera update.
    // Clip after players, items and particles, including when the HUD is hidden.
    private static void DrawFront(On_ScreenDarkness.orig_DrawFront orig, SpriteBatch batch)
    {
        if (!Main.gameMenu && SkyAiWorldSystem.HiddenArcades)
            ClipView(batch, LocalRoom());
        orig(batch);
    }

    private static void ClipView(SpriteBatch batch, Rectangle room)
    {
        int x = (int)Main.screenPosition.X, y = (int)Main.screenPosition.Y;
        int width = Main.screenWidth, height = Main.screenHeight;
        void Cover(Rectangle area)
        {
            if (area.Width <= 0 || area.Height <= 0)
                return;
            area = Rectangle.Intersect(area, new Rectangle(0, 0, width, height));
            if (!area.IsEmpty)
                batch.Draw(TextureAssets.MagicPixel.Value, area, new Rectangle(0, 0, 1, 1), Color.Black);
        }

        if (!room.IsEmpty)
        {
            room.Offset(-x, -y);
            Cover(new(0, 0, width, room.Top));
            Cover(new(0, room.Bottom, width, height - room.Bottom));
            Cover(new(0, room.Top, room.Left, room.Height));
            Cover(new(room.Right, room.Top, width - room.Right, room.Height));
            return;
        }

        // A zoom change may expose empty sky. Never paint a band across it.
        if (Main.Camera.ScaledPosition.Y >= FirmamentTerrain.SkyTop * 16)
            return;
        foreach (SkyAiKind kind in SkyAiLayout.Kinds)
            if (SkyAiWorldSystem.TryGetCenter(kind, out Point center))
            {
                Rectangle other = RoomBounds(center);
                other.Offset(-x, -y);
                Cover(other);
            }
    }
}
