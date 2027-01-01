using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

// A client-only curtain spanning both worlds. World unload is in the middle of
// the trip, so reset on arrival or cancellation, never in OnWorldUnload.
[Autoload(Side = ModSide.Client)]
public sealed class SeaPassage : ModSystem
{
    private enum Phase { Idle, Leaving, Covered, Loading, Arriving }
    private Phase phase;
    private long started;
    private bool toSea;

    public override void Load()
    {
        On_Main.DoDraw += Draw;
        On_Main.DrawInterface += DrawInterface;
    }

    public override void Unload()
    {
        On_Main.DoDraw -= Draw;
        On_Main.DrawInterface -= DrawInterface;
    }

    internal void Begin()
    {
        if (phase is not (Phase.Idle or Phase.Arriving)) return;
        toSea = !SeaVisit.Inside;
        Set(Phase.Leaving);
    }

    private void Set(Phase next)
    {
        phase = next;
        started = Environment.TickCount64;
    }

    public override void PostUpdateEverything()
    {
        // Begin loading only after the previous scene has actually faded away.
        if (phase != Phase.Covered || Main.gameMenu) return;
        if (toSea && (!SeaVisit.Journey.AtHome || !LucidSnapshotPlayer.HasLucidCaseEquipped(Main.LocalPlayer)
            || Visuals.SceneVisualArbitration.HasActiveBoss))
        {
            Set(Phase.Arriving);
            return;
        }
        Set(Phase.Loading);
        SeaVisit.Journey.Cross();
    }

    public override void PostUpdateInput()
    {
        if (!SeaCamera.Active) return;
        // This also runs while auto-pause would block world updates.
        // Do not let the invisible inventory or map intercept the return key.
        Main.playerInventory = false;
        Main.mapFullscreen = false;
    }

    private static void DrawInterface(On_Main.orig_DrawInterface orig, Main self, GameTime time)
    {
        if (!SeaCamera.Active)
            orig(self, time);
    }

    private void Draw(On_Main.orig_DoDraw orig, Main self, GameTime time)
    {
        bool hidden = Main.hideUI;
        try
        {
            if (SeaCamera.Active) Main.hideUI = true;
            orig(self, time);
        }
        finally
        {
            Main.hideUI = hidden;
        }

        if (phase == Phase.Idle) return;
        long elapsed = Environment.TickCount64 - started;
        // Never obscure a disconnect, error dialog, or an aborted trip.
        if ((Main.gameMenu && (Main.menuMode is 0 or 14 or 888 || phase != Phase.Loading)) ||
            (phase == Phase.Loading && (elapsed > 60000 || !Main.gameMenu && elapsed > 5000)))
        {
            Set(Phase.Idle);
            return;
        }

        float opacity = 1f;
        if (phase == Phase.Leaving)
        {
            opacity = MathHelper.SmoothStep(0, 1, elapsed / 450f);
            if (elapsed >= 450) Set(Phase.Covered);
        }
        else if (phase == Phase.Loading && !Main.gameMenu && SeaVisit.Inside == toSea && Main.LocalPlayer.active)
        {
            Set(Phase.Arriving);
        }
        else if (phase == Phase.Arriving)
        {
            opacity = MathHelper.SmoothStep(1, 0, elapsed / 850f);
            if (elapsed >= 850) Set(Phase.Idle);
        }
        Main.spriteBatch.Begin();
        DrawCurtain(opacity);
        Main.spriteBatch.End();
    }

    internal static void DrawCurtain(float opacity)
    {
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
            new Rectangle(0, 0, 1, 1), new Color(10, 17, 34) * opacity);
    }
}
