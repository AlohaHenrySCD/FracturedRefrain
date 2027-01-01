using FracturedRefrain.Common.SeaStation;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;

namespace FracturedRefrain.Content.SeaStation;

public sealed class SeaSteps : SeaFixture
{
    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings)
        => settings.player.GetModPlayer<SeaRoom>().Doorway(i, j);

    public override bool RightClick(int i, int j)
        => Main.netMode != NetmodeID.Server && SeaRoom.Local.Use(i, j);

    public override void MouseOver(int i, int j)
    {
        if (!SeaRoom.Local.Doorway(i, j)) return;
        Main.LocalPlayer.cursorItemIconEnabled = true;
        Main.LocalPlayer.cursorItemIconID = -1;
        Main.LocalPlayer.cursorItemIconText = SeaVisit.Text(SeaRoom.Local.Indoors ? "Leave" : "Enter");
    }
}
