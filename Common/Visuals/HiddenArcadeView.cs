using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems.SkyAi;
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
    internal static bool Hidden(int x, int y) => y < FirmamentTerrain.SkyTop && SkyAiWorldSystem.HiddenArcades;

    private static bool UpdateLighting(On_WorldMap.orig_UpdateLighting orig, WorldMap map, int x, int y, byte light) =>
        !Hidden(x, y) && orig(map, x, y, light);

    private static bool UpdateType(On_WorldMap.orig_UpdateType orig, WorldMap map, int x, int y) =>
        !Hidden(x, y) && orig(map, x, y);

    private static Rectangle RoomBounds(Point center)
    {
        Rectangle area = SkyAiLayout.Protection(center);
        return new(area.X * 16, area.Y * 16, area.Width * 16, area.Height * 16);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.gameMenu || !SkyAiWorldSystem.HiddenArcades || StarSeaPort.PortRegistry.InHall(Main.LocalPlayer))
            return;

        Vector2 inset = Main.GameViewMatrix.Translation;
        Main.screenPosition.Y = Math.Max(Main.screenPosition.Y, MathF.Ceiling(FirmamentTerrain.SkyTop * 16 - inset.Y));
    }

    // A viewport can exceed the room, or change zoom after the camera update.
    // Clip after players, items and particles, including when the HUD is hidden.
    private static void DrawFront(On_ScreenDarkness.orig_DrawFront orig, SpriteBatch batch)
    {
        if (!Main.gameMenu && SkyAiWorldSystem.HiddenArcades)
            ClipView(batch);
        orig(batch);
    }

    private static void ClipView(SpriteBatch batch)
    {
        // A zoom change may expose empty sky. Never paint a band across it.
        if (Main.Camera.ScaledPosition.Y >= FirmamentTerrain.SkyTop * 16)
            return;
        int x = (int)Main.screenPosition.X, y = (int)Main.screenPosition.Y;
        int width = Main.screenWidth, height = Main.screenHeight;
        foreach (SkyAiKind kind in SkyAiLayout.Kinds)
        {
            if (!SkyAiWorldSystem.TryGetCenter(kind, out Point center))
                continue;
            Rectangle other = RoomBounds(center);
            other.Offset(-x, -y);
            other = Rectangle.Intersect(other, new Rectangle(0, 0, width, height));
            if (!other.IsEmpty)
                batch.Draw(TextureAssets.MagicPixel.Value, other, new Rectangle(0, 0, 1, 1), Color.Black);
        }
    }
}
