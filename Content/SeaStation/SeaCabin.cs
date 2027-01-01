using FracturedRefrain.Common.SeaStation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;

namespace FracturedRefrain.Content.SeaStation;

public sealed class SeaCabin : SeaFixture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileID.Sets.CanBeSatOnForPlayers[Type] = true;
        Main.tileLighted[Type] = true;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server || SeaCamera.Opening <= 0 ||
            i != SeaRoom.Door + 4 || j != SeaRoom.Floor - 4) return;
        // Warm light over the table, with some blue from the window at dusk.
        float sky = 1 - SeaLight.Night(SeaLight.Weights(SeaVisit.Hour));
        r = .91f * SeaCamera.Opening;
        g = .74f * SeaCamera.Opening;
        b = (.57f + .18f * sky) * SeaCamera.Opening;
    }

    public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
    {
        int seat = SeaRoom.SeatAt(i, j);
        if (seat < 0) return;
        info.TargetDirection = seat == SeaRoom.LeftSeat ? 1 : -1;
        info.AnchorTilePosition = new Point(seat, SeaRoom.Floor - 1);
        info.DirectionOffset = 0;
        info.FinalOffset = new Vector2(-8, 0);
        info.VisualOffset = new Vector2(-2, 0);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings)
        => settings.player.GetModPlayer<SeaRoom>().CanUse(i, j);

    public override bool RightClick(int i, int j)
        => Main.netMode != NetmodeID.Server && SeaRoom.Local.Use(i, j);

    public override void MouseOver(int i, int j)
    {
        if (!SeaRoom.Local.CanUse(i, j)) return;
        Main.LocalPlayer.cursorItemIconEnabled = true;
        Main.LocalPlayer.cursorItemIconID = -1;
        Main.LocalPlayer.cursorItemIconText = SeaVisit.Text(SeaRoom.Local.Doorway(i, j)
            ? (SeaRoom.Local.Indoors ? "Leave" : "Enter") : "Sit");
    }

    public override bool PreDraw(int i, int j, SpriteBatch batch)
    {
        if (SeaScape.Atlas != null || !SeaCamera.Active || SeaCamera.Opening <= 0)
            return base.PreDraw(i, j, batch);
        // The portable renderer uses the same room art within the fixture.
        int x = i - SeaRoom.Door, y = j - (SeaVisit.Deck - 6);
        if ((uint)x >= 9 || (uint)y >= 5) return true;
        if (!Main.drawToScreen) return false;
        var art = SeaRoom.Art;
        var src = new Rectangle(x * art.Width / 9, y * art.Height / 5,
            (x + 1) * art.Width / 9 - x * art.Width / 9, (y + 1) * art.Height / 5 - y * art.Height / 5);
        var pos = new Vector2(i, j) * 16 - Main.screenPosition;
        batch.Draw(art, new Rectangle((int)pos.X, (int)pos.Y, 16, 16), src, Color.White);
        return false;
    }
}
