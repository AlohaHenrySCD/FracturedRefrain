using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

[Autoload(Side = ModSide.Client)]
public sealed class SeaCamera : ModSystem
{
    internal const float Wide = 126f, Close = 40f, Foot = 87f / 126f;
    private const float CabinHeight = 44, CabinClose = 30;
    private float height = Wide, target = Wide, focus = SeaVisit.Center * 16, outside;
    private bool indoors;
    // Base this on the number of tiles in view, independent of screen DPI.
    internal static float Detail => MathHelper.SmoothStep(0, 1,
        (76f - ModContent.GetInstance<SeaCamera>().height) / 18f);
    internal static float Opening { get; private set; }
    internal static bool Active => SeaVisit.Inside && !Main.gameMenu;
    private float Scale => Math.Min(Main.screenHeight, Main.screenWidth * 9f / 16) / (height * 16);
    public override void Load()
    {
        On_Main.DoDraw_WallsTilesNPCs += DrawDirect;
        On_Main.DrawWalls += DrawWalls;
        On_TileDrawing.GetScreenDrawArea += Extend;
    }
    public override void Unload()
    {
        On_Main.DoDraw_WallsTilesNPCs -= DrawDirect;
        On_Main.DrawWalls -= DrawWalls;
        On_TileDrawing.GetScreenDrawArea -= Extend;
    }
    public override void OnWorldLoad()
    {
        height = target = outside = Wide;
        Opening = 0;
        indoors = false;
        focus = SeaVisit.Center * 16;
    }
    public override void PostUpdateEverything()
    {
        if (!Active) return;
        if (indoors != SeaRoom.Local.Indoors)
        {
            indoors = !indoors;
            if (indoors) outside = target;
            target = indoors ? CabinHeight : outside;
        }
        Opening = MathHelper.Clamp(Opening + (indoors ? .045f : -.065f), 0, 1);
        if (!Main.drawingPlayerChat && !Main.editSign && !Main.editChest && !Main.blockInput)
        {
            int direction = (SeaVisit.Further.Current ? 1 : 0) - (SeaVisit.Closer.Current ? 1 : 0);
            target = Math.Clamp(target + direction * (indoors ? .47f : .83f), indoors ? CabinClose : Close, Wide);
        }
        const float middle = SeaVisit.Center * 16;
        height = MathHelper.Lerp(height, target, .124f);
        float x = Main.LocalPlayer.Center.X;
        float span = Math.Max(0, 112 * 16 - Main.screenWidth * .5f / Scale);
        // Keep the roof at 13% of a 16:9 viewport and the room just right of centre.
        if (indoors) x = (SeaRoom.Door + 4.25f - .12f * height * 16 / 9) * 16;
        float desired = Math.Clamp(x, middle - span, middle + span);
        focus = Math.Clamp(MathHelper.Lerp(focus, desired, .115f), middle - span, middle + span);
    }

    public override void ModifyScreenPosition()
    {
        if (!Active) return;
        var center = new Vector2(focus, SeaVisit.Deck * 16 - (Foot - .5f) * height * 16);
        // At close zoom keep higher floors in view without moving the sea
        // in the default wide shot or showing the top edge of the sky.
        float half = height * 8;
        float highest = (SeaVisit.Deck - 87) * 16 + half;
        center.Y = Math.Max(highest, Math.Min(center.Y, Main.LocalPlayer.Center.Y + half * .45f));
        Main.screenPosition = (center - new Vector2(Main.screenWidth, Main.screenHeight) * .5f).Floor();
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Active) transform.Zoom = new Vector2(Scale);
    }

    // The stock tile render target only covers a normal-sized screen. Keep
    // the native tile passes, including their solid/non-solid draw order.
    private static void DrawDirect(On_Main.orig_DoDraw_WallsTilesNPCs orig, Main self)
    {
        if (!Active) { orig(self); return; }
        bool previous = Main.drawToScreen;
        try
        {
            ModContent.GetInstance<SeaScape>().Draw();
            Main.drawToScreen = true;
            orig(self);
        }
        finally
        {
            Main.drawToScreen = previous;
            ModContent.GetInstance<SeaBuildingReflections>().Restore();
        }
    }

    private static void DrawWalls(On_Main.orig_DrawWalls orig, Main self)
    {
        if (Active && Main.drawToScreen)
        {
            // The direct wall pass assumes identity zoom, unlike both tile passes.
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
            Main.tileBatch.End();
            Main.tileBatch.Begin(Main.Rasterizer, Main.Transform);
        }
        orig(self);
    }

    private static void Extend(On_TileDrawing.orig_GetScreenDrawArea orig, TileDrawing self,
        Vector2 pos, Vector2 pad, out int x0, out int x1, out int y0, out int y1)
    {
        if (Active && Main.drawToScreen)
            pad = Vector2.Max(pad, -Main.GameViewMatrix.Translation + new Vector2(32));
        orig(self, pos, pad, out x0, out x1, out y0, out y1);
    }
}
