using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortShipwrightNPC : PortResident
{
    public override void AddShops() => new NPCShop(Type)
        .Add(Stock<PortDraftingTableItem>())
        .Add(Stock<PortLumberRackItem>())
        .Add(Stock<PortRopeCoilItem>())
        .Add(Stock<PortShipWheelItem>())
        .Add(Stock<PortSailWallItem>())
        .Add(Stock<PortHoistChainItem>())
        .Add(Stock<PortMooringBollardItem>())
        .Add(Stock<PortCrateItem>())
        .Add(Stock<PortChimneyItem>())
        .Add(Stock<PortTimberBeamBlockItem>())
        .Register();

    public override void SetChatButtons(ref string button, ref string button2)
    {
        base.SetChatButtons(ref button, ref button2);
        button2 = Text("ShipInspection");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        base.OnChatButtonClicked(firstButton, ref shop);
        if (firstButton)
            return;
        if (!FirmamentPort.HasShipyard)
        {
            Main.npcChatText = Text("LegacyDock");
            return;
        }
        Main.npcChatText = Text("ShipHint", PortView.ToggleCanvas());
        PortServices.Request(PortServices.Action.Certify);
    }
}
