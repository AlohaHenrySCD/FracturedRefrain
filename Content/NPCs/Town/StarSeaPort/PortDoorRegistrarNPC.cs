using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortDoorRegistrarNPC : PortResident
{
    public override void AddShops() => new NPCShop(Type)
        .Add(Stock<PortPortalDoor>())
        .Add(Stock<PortDoorItem>())
        .Add(Stock<PortNoticeBoardItem>())
        .Add(Stock<PortBookcaseItem>())
        .Add(Stock<PortHarborLanternItem>())
        .Add(Stock<PortStreetLampItem>())
        .Register();

    public override void SetChatButtons(ref string button, ref string button2)
    {
        base.SetChatButtons(ref button, ref button2);
        button2 = Text("Registry");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        base.OnChatButtonClicked(firstButton, ref shop);
        if (!firstButton)
            PortServices.Request(PortServices.Action.Register);
    }
}
