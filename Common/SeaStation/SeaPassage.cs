using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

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
    }

    public override void Unload()
    {
        On_Main.DoDraw -= Draw;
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
        // The cursor and an open container belong to the departing world.
        if (!Main.mouseItem.IsAir || Main.editChest || Main.editSign)
        {
            Set(Phase.Arriving);
            return;
        }
        if (Main.LocalPlayer.chest != -1)
            Main.LocalPlayer.chest = -1;
        Main.playerInventory = false;
        Set(Phase.Loading);
        SeaVisit.Journey.Cross();
    }

    public override void PostUpdateInput()
    {
        if (!SeaCamera.Active) return;
        Main.mapFullscreen = false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!SeaCamera.Active) return;
        // Keep Terraria's inventory input, crafting and chest handling together.
        // tML resets Active on each frame, including the first frame back home.
        foreach (GameInterfaceLayer layer in layers)
        {
            if (layer.Name is "Vanilla: Interface Logic 1" or "Vanilla: Interface Logic 2"
                or "Vanilla: Interface Logic 3" or "Vanilla: Interface Logic 4"
                or "Vanilla: Inventory" or "Vanilla: Hotbar" or "Vanilla: Radial Hotbars"
                or "Vanilla: Mouse Text" or "Vanilla: Cursor" or "Vanilla: Mouse Item / NPC Head"
                or "Vanilla: Mouse Over" or "Vanilla: Interact Item Icon")
                continue;
            if (layer.Name == "Vanilla: NPC / Sign Dialog" && (Main.editChest || Main.LocalPlayer.sign >= 0))
                continue;
            layer.Active = false;
        }
    }

    private void Draw(On_Main.orig_DoDraw orig, Main self, GameTime time)
    {
        orig(self, time);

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
