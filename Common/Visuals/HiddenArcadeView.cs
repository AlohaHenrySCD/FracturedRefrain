using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.ShamanGrove;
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
        On_Main.DrawMap += DrawMap;
        On_WorldMap.UpdateLighting += UpdateLighting;
        On_WorldMap.UpdateType += UpdateType;
        On_ScreenDarkness.DrawFront += DrawFront;
    }

    public override void Unload()
    {
        On_ScreenDarkness.DrawFront -= DrawFront;
        On_WorldMap.UpdateType -= UpdateType;
        On_WorldMap.UpdateLighting -= UpdateLighting;
        On_Main.DrawMap -= DrawMap;
    }

    // Lighting workers can sample off-screen, even before the first player update.
    // Skip new samples and tile refreshes without clearing previously explored cells.
    internal static bool Hidden(int x, int y) => y < FirmamentTerrain.SkyTop && SkyAiWorldSystem.HiddenArcades ||
        y < 500 && HarborMap.Active && (HarborRooms.RoomAt(x, y) >= 0 ||
            HarborArcade.Protected(new Point(x, y)) || HarborSystem.HasGrove && Grove.NeonRoom.Contains(x, y));

    private static bool InNeon => Grove.Active && Main.LocalPlayer.GetModPlayer<HarborPlayer>().InNeonArcade;

    public override void PostUpdateEverything()
    {
        if (!Main.gameMenu && Main.mapFullscreen && InNeon)
            Main.mapFullscreen = false;
    }

    private static void DrawMap(On_Main.orig_DrawMap orig, Main main, GameTime time)
    {
        // All three map styles share this entry point, including the fullscreen map.
        if (Main.gameMenu || !InNeon)
            orig(main, time);
    }

    private static bool UpdateLighting(On_WorldMap.orig_UpdateLighting orig, WorldMap map, int x, int y, byte light) =>
        !Hidden(x, y) && orig(map, x, y, light);

    private static bool UpdateType(On_WorldMap.orig_UpdateType orig, WorldMap map, int x, int y) =>
        !Hidden(x, y) && orig(map, x, y);

    private static Rectangle RoomBounds(Point center)
    {
        Rectangle area = SkyAiLayout.Protection(center);
        return new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
    }

    private static Rectangle LocalRoom(out int cutaway)
    {
        cutaway = -1;
        if (!HarborMap.Active)
            return Rectangle.Empty;
        HarborPlayer visit = Main.LocalPlayer.GetModPlayer<HarborPlayer>();
        if (visit.InArcade && HarborSystem.HasArcade)
            return RoomBounds(HarborArcade.Center);
        if (visit.InNeonArcade && HarborSystem.HasGrove)
            return RoomBounds(Grove.NeonCenter);
        int id = visit.Room;
        if (id < 0)
            return Rectangle.Empty;
        if (!HarborSystem.LegacyRooms)
            cutaway = id;
        Rectangle room = HarborRooms.Interior(id);
        return new(room.X * 16, room.Y * 16, room.Width * 16, room.Height * 16);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.gameMenu || !(SkyAiWorldSystem.HiddenArcades || HarborMap.Active))
            return;

        Rectangle room = LocalRoom(out int cutaway);
        Vector2 inset = Main.GameViewMatrix.Translation;
        if (room.IsEmpty)
        {
            if (!HarborMap.Active || HarborMap.InRegion(Main.LocalPlayer.Center))
                Main.screenPosition.Y = Math.Max(Main.screenPosition.Y, MathF.Ceiling((HarborMap.Active ? 500 : FirmamentTerrain.SkyTop) * 16 - inset.Y));
            return;
        }

        // A street and its cutaway share the same camera relative to the threshold.
        if (cutaway >= 0)
            return;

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
        if (!Main.gameMenu && (SkyAiWorldSystem.HiddenArcades || HarborMap.Active))
            ClipView(batch);
        orig(batch);
    }

    private static void ClipView(SpriteBatch batch)
    {
        Rectangle room = LocalRoom(out int cutaway);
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
            if (cutaway >= 0)
            {
                ModContent.GetInstance<HarborView>().DrawSurround(batch, cutaway);
                return;
            }
            room.Offset(-x, -y);
            Cover(new(0, 0, width, room.Top));
            Cover(new(0, room.Bottom, width, height - room.Bottom));
            Cover(new(0, room.Top, room.Left, room.Height));
            Cover(new(room.Right, room.Top, width - room.Right, room.Height));
            return;
        }

        if (HarborMap.Active)
        {
            if (HarborSystem.HasGrove)
            {
                Rectangle arcade = RoomBounds(Grove.NeonCenter);
                arcade.Offset(-x, -y);
                Cover(arcade);
            }
            if (Main.Camera.ScaledPosition.Y < 500 * 16)
            {
                if (HarborSystem.HasArcade)
                {
                    Rectangle arcade = RoomBounds(HarborArcade.Center);
                    arcade.Offset(-x, -y);
                    Cover(arcade);
                }
                for (int id = 0; id < HarborRooms.Count; id++)
                {
                    Rectangle r = HarborRooms.Interior(id);
                    Cover(new(r.X * 16 - x, r.Y * 16 - y, r.Width * 16, r.Height * 16));
                }
            }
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
