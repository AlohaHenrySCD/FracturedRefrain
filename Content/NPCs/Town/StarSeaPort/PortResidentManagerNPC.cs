using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortResidentManagerNPC : PortResident
{
    public override void AddShops() => new NPCShop(Type)
        .Add(Stock<PortPlotSign>())
        .Add(Stock<PortNoticeBoardItem>())
        .Add(Stock<PortBedItem>())
        .Add(Stock<PortTableItem>())
        .Add(Stock<PortChairItem>())
        .Add(Stock<PortFlowerBoxItem>())
        .Add(Stock<PortHarborLanternItem>())
        .Add(Stock<PortDoorItem>())
        .Add(Stock<PortPlasterWallItem>())
        .Add(Stock<PortTimberBeamBlockItem>())
        .Register();

    public override void SetChatButtons(ref string button, ref string button2)
    {
        base.SetChatButtons(ref button, ref button2);
        button2 = Text("Residency");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        base.OnChatButtonClicked(firstButton, ref shop);
        if (!firstButton)
        {
            Main.npcChatText = Text("ReviewHint");
            PortServices.Request(PortServices.Action.Residents);
        }
    }
}
