using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

[Autoload(Side = ModSide.Client)]
public sealed class SeaCamera : ModSystem
{
    internal const float Wide = 126f, Close = 72f, Foot = 87f / 126f;
    private float height = Wide, target = Wide, focus = SeaVisit.Center * 16;
    internal static bool Active => SeaVisit.Inside && !Main.gameMenu;
    private float Scale => Math.Min(Main.screenHeight, Main.screenWidth * 9f / 16) / (height * 16);
    public override void Load()
    {
        On_Main.DoDraw_WallsTilesNPCs += DrawDirect;
        On_TileDrawing.GetScreenDrawArea += Extend;
    }
    public override void Unload()
    {
        On_Main.DoDraw_WallsTilesNPCs -= DrawDirect;
        On_TileDrawing.GetScreenDrawArea -= Extend;
    }
    public override void OnWorldLoad()
    {
        height = target = Wide;
        focus = SeaVisit.Center * 16;
    }
    public override void PostUpdateEverything()
    {
        if (!Active) return;
        if (!Main.drawingPlayerChat && !Main.editSign && !Main.editChest && !Main.blockInput)
        {
            int direction = (SeaVisit.Further.Current ? 1 : 0) - (SeaVisit.Closer.Current ? 1 : 0);
            target = Math.Clamp(target + direction * .83f, Close, Wide);
        }
        const float middle = SeaVisit.Center * 16;
        height = MathHelper.Lerp(height, target, .124f);
        float x = Main.LocalPlayer.Center.X;
        float span = Math.Max(0, 112 * 16 - Main.screenWidth * .5f / Scale);
        float desired = Math.Clamp(x, middle - span, middle + span);
        focus = Math.Clamp(MathHelper.Lerp(focus, desired, .115f), middle - span, middle + span);
    }

    public override void ModifyScreenPosition()
    {
        if (!Active) return;
        var center = new Vector2(focus, SeaVisit.Deck * 16 - (Foot - .5f) * height * 16);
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
        ModContent.GetInstance<SeaScape>().Draw();
        bool previous = Main.drawToScreen;
        try { Main.drawToScreen = true; orig(self); }
        finally { Main.drawToScreen = previous; }
    }

    private static void Extend(On_TileDrawing.orig_GetScreenDrawArea orig, TileDrawing self,
        Vector2 pos, Vector2 pad, out int x0, out int x1, out int y0, out int y1)
    {
        if (Active && Main.drawToScreen)
            pad = Vector2.Max(pad, -Main.GameViewMatrix.Translation + new Vector2(32));
        orig(self, pos, pad, out x0, out x1, out y0, out y1);
    }
}
